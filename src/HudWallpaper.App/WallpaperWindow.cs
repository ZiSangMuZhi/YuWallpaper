using System;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.ComponentModel;
using System.Windows.Interop;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;

namespace HudWallpaper.App;

internal sealed class WallpaperWindow : Window
{
    private const string AppWebHostName = "yu-wallpaper.app";

    private readonly WebView2 _webView = new();
    private readonly SettingsService _settings;
    private TelemetryBridge? _telemetryBridge;
    private IntPtr _windowHandle;
    private string _appliedDesktopMode = "";
    private string[]? _onlineTelemetryKindsFromWeb;
    private bool _editModeInteractiveOverride;

    public WallpaperWindow(SettingsService settings)
    {
        _settings = settings;
        Title = "Yu Wallpaper";
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        ShowInTaskbar = false;
        Topmost = false;
        AllowsTransparency = false;
        Background = System.Windows.Media.Brushes.Black;
        Content = _webView;

        Loaded += OnLoaded;
        SourceInitialized += OnSourceInitialized;
        _settings.SettingsChanged += OnSettingsChanged;
        _settings.CommandRequested += OnCommandRequested;
        Closing += OnClosing;
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        Left = SystemParameters.VirtualScreenLeft;
        Top = SystemParameters.VirtualScreenTop;
        Width = SystemParameters.VirtualScreenWidth;
        Height = SystemParameters.VirtualScreenHeight;

        var userData = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "YuWallpaper",
            "WebView2");

        var environment = await CoreWebView2Environment.CreateAsync(userDataFolder: userData);
        await _webView.EnsureCoreWebView2Async(environment);

        _webView.CoreWebView2.Settings.AreDefaultContextMenusEnabled = false;
        _webView.CoreWebView2.Settings.AreDevToolsEnabled = true;
        _webView.CoreWebView2.Settings.IsStatusBarEnabled = false;
        _webView.CoreWebView2.WebMessageReceived += OnWebMessageReceived;
        _webView.CoreWebView2.SetVirtualHostNameToFolderMapping(
            SettingsService.WebHostName,
            _settings.SettingsDirectory,
            CoreWebView2HostResourceAccessKind.Allow);
        var webRoot = Path.Combine(AppContext.BaseDirectory, "WebRoot");
        _webView.CoreWebView2.SetVirtualHostNameToFolderMapping(
            AppWebHostName,
            webRoot,
            CoreWebView2HostResourceAccessKind.Allow);
        _webView.CoreWebView2.NavigationCompleted += (_, _) =>
        {
            EnsureTelemetryBridgeStarted();
            if (_onlineTelemetryKindsFromWeb is not null)
            {
                _telemetryBridge?.SetOnlineTelemetryKinds(_onlineTelemetryKindsFromWeb);
            }
        };

        var indexVersion = File.Exists(Path.Combine(webRoot, "index.html"))
            ? File.GetLastWriteTimeUtc(Path.Combine(webRoot, "index.html")).Ticks
            : DateTimeOffset.UtcNow.Ticks;
        _webView.Source = new Uri($"https://{AppWebHostName}/index.html?v={indexVersion}");
    }

    private void OnWebMessageReceived(object? sender, CoreWebView2WebMessageReceivedEventArgs e)
    {
        try
        {
            using var document = JsonDocument.Parse(e.WebMessageAsJson);
            var root = document.RootElement;
            if (!root.TryGetProperty("type", out var typeProperty))
            {
                return;
            }

            var type = typeProperty.GetString();
            if (type == "savePanelPositions" &&
                root.TryGetProperty("positions", out var positionsElement))
            {
                _settings.SavePanelPositions(ParsePanelPositions(positionsElement));
            }
            else if (type == "saveLayout")
            {
                var next = CopySettings(_settings.Current);

                if (root.TryGetProperty("positions", out var layoutPositions))
                {
                    next.PanelPositions = ParsePanelPositions(layoutPositions);
                }

                if (root.TryGetProperty("panelInstances", out var panelInstances) &&
                    panelInstances.ValueKind == JsonValueKind.Array)
                {
                    next.PanelInstances = ParsePanelInstances(panelInstances);
                }

                if (root.TryGetProperty("enabledPanels", out var enabledPanels) &&
                    enabledPanels.ValueKind == JsonValueKind.Object)
                {
                    next.EnabledPanels = ParseEnabledPanels(enabledPanels);
                }

                if (root.TryGetProperty("timeZoneRows", out var timeZoneRows))
                {
                    next.TimeZoneRows = ParseTimeZoneRows(timeZoneRows);
                }

                if (root.TryGetProperty("terminalLineCount", out var terminalLineCount) &&
                    terminalLineCount.TryGetInt32(out var lineCount))
                {
                    next.TerminalLineCount = lineCount;
                }

                if (root.TryGetProperty("notePanel", out var notePanel) &&
                    notePanel.ValueKind == JsonValueKind.Object)
                {
                    ApplyNotePanel(next.NotePanel, notePanel);
                }

                if (root.TryGetProperty("countdownPanel", out var countdownPanel) &&
                    countdownPanel.ValueKind == JsonValueKind.Object)
                {
                    ApplyCountdownPanel(next.CountdownPanel, countdownPanel);
                }

                _settings.Save(next);
                SetEditModeInteractiveOverride(false);
                _settings.RequestCommand("editModeExited");
            }
            else if (type == "editModeExited")
            {
                SetEditModeInteractiveOverride(false);
                _settings.RequestCommand("editModeExited");
            }
            else if (type == "setOnlineTelemetryRequired" &&
                root.TryGetProperty("required", out var requiredProperty) &&
                requiredProperty.ValueKind is JsonValueKind.True or JsonValueKind.False)
            {
                _onlineTelemetryKindsFromWeb = ReadOnlineTelemetryKinds(root, requiredProperty.GetBoolean());
                _telemetryBridge?.SetOnlineTelemetryKinds(_onlineTelemetryKindsFromWeb);
            }
            else if (type == "clientReady")
            {
                EnsureTelemetryBridgeStarted();
            }
        }
        catch (Exception ex)
        {
            AppLog.Error("Web message handling failed", ex);
        }
    }

    private static string[] ReadOnlineTelemetryKinds(JsonElement root, bool required)
    {
        if (!required)
        {
            return Array.Empty<string>();
        }

        if (!root.TryGetProperty("kinds", out var kinds) || kinds.ValueKind != JsonValueKind.Array)
        {
            return new[] { "weather", "sunset", "solar-cycle", "moon-phase", "air-quality" };
        }

        return kinds.EnumerateArray()
            .Where(item => item.ValueKind == JsonValueKind.String)
            .Select(item => item.GetString() ?? "")
            .Where(kind =>
                string.Equals(kind, "weather", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(kind, "sunset", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(kind, "solar-cycle", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(kind, "moon-phase", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(kind, "air-quality", StringComparison.OrdinalIgnoreCase))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }

    private static AppSettings CopySettings(AppSettings source)
    {
        return new AppSettings
        {
            SamplingIntervalMs = source.SamplingIntervalMs,
            AudioSamplingIntervalMs = source.AudioSamplingIntervalMs,
            FrameRateLimitFps = source.FrameRateLimitFps,
            RenderQualityMode = source.RenderQualityMode,
            BackgroundImagePath = source.BackgroundImagePath,
            DesktopMode = source.DesktopMode,
            BackgroundToneMode = source.BackgroundToneMode,
            PixelStripesEnabled = source.PixelStripesEnabled,
            HudGlowEnabled = source.HudGlowEnabled,
            ChartGlowEnabled = source.ChartGlowEnabled,
            OverlayMotionEnabled = source.OverlayMotionEnabled,
            AlbumArtEnabled = source.AlbumArtEnabled,
            AudioVisualizerEnabled = source.AudioVisualizerEnabled,
            BackgroundEffectsEnabled = source.BackgroundEffectsEnabled,
            HudBrightnessPercent = source.HudBrightnessPercent,
            BackgroundHueDegrees = source.BackgroundHueDegrees,
            BackgroundSaturationPercent = source.BackgroundSaturationPercent,
            BackgroundBrightnessPercent = source.BackgroundBrightnessPercent,
            SettingsLanguage = source.SettingsLanguage,
            EnabledPanels = new Dictionary<string, bool>(source.EnabledPanels, StringComparer.OrdinalIgnoreCase),
            PanelPositions = new Dictionary<string, PanelPosition>(source.PanelPositions, StringComparer.OrdinalIgnoreCase),
            PanelInstances = source.PanelInstances.Select(instance => new PanelInstanceSettings
            {
                InstanceId = instance.InstanceId,
                KindId = instance.KindId,
                Enabled = instance.Enabled,
                Position = instance.Position is null
                    ? null
                    : new PanelPosition
                    {
                        LeftPercent = instance.Position.LeftPercent,
                        TopPercent = instance.Position.TopPercent
                    },
                TimeZoneRows = instance.TimeZoneRows?.Select(row => new TimeZonePanelRow
                {
                    Label = row.Label,
                    OffsetHours = row.OffsetHours
                }).ToList(),
                TerminalLineCount = instance.TerminalLineCount,
                NotePanel = instance.NotePanel is null
                    ? null
                    : new NotePanelSettings
                    {
                        Title = instance.NotePanel.Title,
                        Body = instance.NotePanel.Body,
                        WidthPx = instance.NotePanel.WidthPx,
                        HeightPx = instance.NotePanel.HeightPx
                    },
                CountdownPanel = instance.CountdownPanel is null
                    ? null
                    : new CountdownPanelSettings
                    {
                        Title = instance.CountdownPanel.Title,
                        StartAt = instance.CountdownPanel.StartAt,
                        TargetAt = instance.CountdownPanel.TargetAt
                    },
                ParticleModelPanel = instance.ParticleModelPanel is null
                    ? null
                    : new ParticleModelPanelSettings
                    {
                        ModelSource = instance.ParticleModelPanel.ModelSource,
                        ModelName = instance.ParticleModelPanel.ModelName,
                        WidthPx = instance.ParticleModelPanel.WidthPx,
                        AspectRatio = instance.ParticleModelPanel.AspectRatio,
                        RotationSpeed = instance.ParticleModelPanel.RotationSpeed,
                        AnimationIntervalSeconds = instance.ParticleModelPanel.AnimationIntervalSeconds,
                        PointDensity = instance.ParticleModelPanel.PointDensity,
                        ModelScale = instance.ParticleModelPanel.ModelScale,
                        BackgroundOpacityPercent = instance.ParticleModelPanel.BackgroundOpacityPercent,
                        HideText = instance.ParticleModelPanel.HideText
                    },
                ParticleIconPanel = instance.ParticleIconPanel is null
                    ? null
                    : new ParticleIconPanelSettings
                    {
                        ImageSource = instance.ParticleIconPanel.ImageSource,
                        ImageName = instance.ParticleIconPanel.ImageName,
                        Images = instance.ParticleIconPanel.Images.Select(image => new ParticleIconImageSettings
                        {
                            Source = image.Source,
                            Name = image.Name
                        }).ToList(),
                        WidthPx = instance.ParticleIconPanel.WidthPx,
                        HeightPx = instance.ParticleIconPanel.HeightPx,
                        PointCount = instance.ParticleIconPanel.PointCount,
                        PointSize = instance.ParticleIconPanel.PointSize,
                        InteractionRadius = instance.ParticleIconPanel.InteractionRadius,
                        InteractionStrength = instance.ParticleIconPanel.InteractionStrength,
                        ReturnSpeed = instance.ParticleIconPanel.ReturnSpeed,
                        CycleIntervalSeconds = instance.ParticleIconPanel.CycleIntervalSeconds,
                        BackgroundOpacityPercent = instance.ParticleIconPanel.BackgroundOpacityPercent,
                        HideText = instance.ParticleIconPanel.HideText
                    }
            }).ToList(),
            TimeZoneRows = source.TimeZoneRows.Select(row => new TimeZonePanelRow
            {
                Label = row.Label,
                OffsetHours = row.OffsetHours
            }).ToList(),
            TerminalLineCount = source.TerminalLineCount,
            NotePanel = new NotePanelSettings
            {
                Title = source.NotePanel.Title,
                Body = source.NotePanel.Body,
                WidthPx = source.NotePanel.WidthPx,
                HeightPx = source.NotePanel.HeightPx
            },
            CountdownPanel = new CountdownPanelSettings
            {
                Title = source.CountdownPanel.Title,
                StartAt = source.CountdownPanel.StartAt,
                TargetAt = source.CountdownPanel.TargetAt
            },
            StartWithWindows = source.StartWithWindows,
            HighPriority = source.HighPriority,
            CheckForUpdatesOnStartup = source.CheckForUpdatesOnStartup
        };
    }

    private static Dictionary<string, PanelPosition> ParsePanelPositions(JsonElement positionsElement)
    {
        var positions = new Dictionary<string, PanelPosition>(StringComparer.OrdinalIgnoreCase);
        if (positionsElement.ValueKind != JsonValueKind.Object)
        {
            return positions;
        }

        foreach (var item in positionsElement.EnumerateObject())
        {
            if (item.Value.ValueKind != JsonValueKind.Object)
            {
                continue;
            }

            var left = item.Value.TryGetProperty("leftPercent", out var leftProperty) ? leftProperty.GetDouble() : 0;
            var top = item.Value.TryGetProperty("topPercent", out var topProperty) ? topProperty.GetDouble() : 0;
            positions[item.Name] = new PanelPosition
            {
                LeftPercent = Math.Clamp(left, 0, 100),
                TopPercent = Math.Clamp(top, 0, 100)
            };
        }

        return positions;
    }

    private static Dictionary<string, bool> ParseEnabledPanels(JsonElement enabledPanels)
    {
        var panels = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
        foreach (var item in enabledPanels.EnumerateObject())
        {
            if (item.Value.ValueKind is JsonValueKind.True or JsonValueKind.False)
            {
                panels[item.Name] = item.Value.GetBoolean();
            }
        }

        return panels;
    }

    private static List<PanelInstanceSettings> ParsePanelInstances(JsonElement instancesElement)
    {
        var instances = new List<PanelInstanceSettings>();
        foreach (var item in instancesElement.EnumerateArray())
        {
            if (item.ValueKind != JsonValueKind.Object)
            {
                continue;
            }

            var instanceId = item.TryGetProperty("instanceId", out var instanceIdProperty)
                ? instanceIdProperty.GetString()
                : null;
            var kindId = item.TryGetProperty("kindId", out var kindIdProperty)
                ? kindIdProperty.GetString()
                : null;
            if (string.IsNullOrWhiteSpace(instanceId) || string.IsNullOrWhiteSpace(kindId))
            {
                continue;
            }

            var instance = new PanelInstanceSettings
            {
                InstanceId = instanceId,
                KindId = kindId,
                Enabled = !item.TryGetProperty("enabled", out var enabledProperty) ||
                    enabledProperty.ValueKind is not JsonValueKind.False
            };

            if (item.TryGetProperty("position", out var position) && position.ValueKind == JsonValueKind.Object)
            {
                var left = position.TryGetProperty("leftPercent", out var leftProperty) ? leftProperty.GetDouble() : 0;
                var top = position.TryGetProperty("topPercent", out var topProperty) ? topProperty.GetDouble() : 0;
                instance.Position = new PanelPosition
                {
                    LeftPercent = Math.Clamp(left, 0, 100),
                    TopPercent = Math.Clamp(top, 0, 100)
                };
            }

            if (item.TryGetProperty("timeZoneRows", out var timeZoneRows))
            {
                instance.TimeZoneRows = ParseTimeZoneRows(timeZoneRows);
            }

            if (item.TryGetProperty("terminalLineCount", out var terminalLineCount) &&
                terminalLineCount.TryGetInt32(out var lineCount))
            {
                instance.TerminalLineCount = lineCount;
            }

            if (item.TryGetProperty("notePanel", out var notePanel) && notePanel.ValueKind == JsonValueKind.Object)
            {
                instance.NotePanel = new NotePanelSettings();
                ApplyNotePanel(instance.NotePanel, notePanel);
            }

            if (item.TryGetProperty("countdownPanel", out var countdownPanel) && countdownPanel.ValueKind == JsonValueKind.Object)
            {
                instance.CountdownPanel = new CountdownPanelSettings();
                ApplyCountdownPanel(instance.CountdownPanel, countdownPanel);
            }

            if (item.TryGetProperty("particleModelPanel", out var particleModelPanel) && particleModelPanel.ValueKind == JsonValueKind.Object)
            {
                instance.ParticleModelPanel = new ParticleModelPanelSettings();
                ApplyParticleModelPanel(instance.ParticleModelPanel, particleModelPanel);
            }

            if (item.TryGetProperty("particleIconPanel", out var particleIconPanel) && particleIconPanel.ValueKind == JsonValueKind.Object)
            {
                instance.ParticleIconPanel = new ParticleIconPanelSettings();
                ApplyParticleIconPanel(instance.ParticleIconPanel, particleIconPanel);
            }

            instances.Add(instance);
        }

        return instances;
    }

    private static List<TimeZonePanelRow> ParseTimeZoneRows(JsonElement rowsElement)
    {
        var rows = new List<TimeZonePanelRow>();
        if (rowsElement.ValueKind != JsonValueKind.Array)
        {
            return rows;
        }

        foreach (var item in rowsElement.EnumerateArray())
        {
            if (item.ValueKind != JsonValueKind.Object)
            {
                continue;
            }

            var label = item.TryGetProperty("label", out var labelProperty)
                ? labelProperty.GetString()
                : "UTC";
            var offset = item.TryGetProperty("offsetHours", out var offsetProperty) &&
                offsetProperty.TryGetDouble(out var offsetHours)
                    ? offsetHours
                    : 0;
            rows.Add(new TimeZonePanelRow
            {
                Label = label ?? "UTC",
                OffsetHours = offset
            });
        }

        return rows;
    }

    private static void ApplyNotePanel(NotePanelSettings target, JsonElement source)
    {
        if (source.TryGetProperty("title", out var title))
        {
            target.Title = title.GetString() ?? target.Title;
        }

        if (source.TryGetProperty("body", out var body))
        {
            target.Body = body.GetString() ?? target.Body;
        }

        if (source.TryGetProperty("widthPx", out var width) && width.TryGetInt32(out var widthPx))
        {
            target.WidthPx = widthPx;
        }

        if (source.TryGetProperty("heightPx", out var height) && height.TryGetInt32(out var heightPx))
        {
            target.HeightPx = heightPx;
        }
    }

    private static void ApplyCountdownPanel(CountdownPanelSettings target, JsonElement source)
    {
        if (source.TryGetProperty("title", out var title))
        {
            target.Title = title.GetString() ?? target.Title;
        }

        if (source.TryGetProperty("startAt", out var startAt) &&
            TryGetDateTimeOffset(startAt, out var parsedStart))
        {
            target.StartAt = parsedStart;
        }

        if (source.TryGetProperty("targetAt", out var targetAt) &&
            TryGetDateTimeOffset(targetAt, out var parsedTarget))
        {
            target.TargetAt = parsedTarget;
        }
    }

    private static void ApplyParticleModelPanel(ParticleModelPanelSettings target, JsonElement source)
    {
        if (source.TryGetProperty("modelSource", out var modelSource))
        {
            target.ModelSource = modelSource.GetString() ?? target.ModelSource;
        }

        if (source.TryGetProperty("modelName", out var modelName))
        {
            target.ModelName = modelName.GetString() ?? target.ModelName;
        }

        if (source.TryGetProperty("widthPx", out var width) && width.TryGetInt32(out var widthPx))
        {
            target.WidthPx = widthPx;
        }

        if (source.TryGetProperty("aspectRatio", out var aspectRatio))
        {
            target.AspectRatio = aspectRatio.GetString() ?? target.AspectRatio;
        }

        if (source.TryGetProperty("rotationSpeed", out var rotationSpeed) &&
            rotationSpeed.TryGetInt32(out var rotationSpeedValue))
        {
            target.RotationSpeed = rotationSpeedValue;
        }

        if (source.TryGetProperty("animationIntervalSeconds", out var interval) &&
            interval.TryGetInt32(out var intervalValue))
        {
            target.AnimationIntervalSeconds = intervalValue;
        }

        if (source.TryGetProperty("pointDensity", out var density) && density.TryGetInt32(out var densityValue))
        {
            target.PointDensity = densityValue;
        }

        if (source.TryGetProperty("modelScale", out var modelScale) && modelScale.TryGetInt32(out var modelScaleValue))
        {
            target.ModelScale = modelScaleValue;
        }

        if (source.TryGetProperty("backgroundOpacityPercent", out var backgroundOpacity) &&
            backgroundOpacity.TryGetInt32(out var backgroundOpacityValue))
        {
            target.BackgroundOpacityPercent = backgroundOpacityValue;
        }

        if (source.TryGetProperty("hideText", out var hideText) &&
            hideText.ValueKind is JsonValueKind.True or JsonValueKind.False)
        {
            target.HideText = hideText.GetBoolean();
        }
    }

    private static void ApplyParticleIconPanel(ParticleIconPanelSettings target, JsonElement source)
    {
        if (source.TryGetProperty("imageSource", out var imageSource))
        {
            target.ImageSource = imageSource.GetString() ?? target.ImageSource;
        }

        if (source.TryGetProperty("imageName", out var imageName))
        {
            target.ImageName = imageName.GetString() ?? target.ImageName;
        }

        if (source.TryGetProperty("imageSource", out _) || source.TryGetProperty("imageName", out _))
        {
            target.Images =
            [
                new ParticleIconImageSettings
                {
                    Source = target.ImageSource,
                    Name = target.ImageName
                }
            ];
        }

        if (source.TryGetProperty("images", out var images) && images.ValueKind == JsonValueKind.Array)
        {
            target.Images = ParseParticleIconImages(images);
        }

        if (source.TryGetProperty("widthPx", out var width) && width.TryGetInt32(out var widthPx))
        {
            target.WidthPx = widthPx;
        }

        if (source.TryGetProperty("heightPx", out var height) && height.TryGetInt32(out var heightPx))
        {
            target.HeightPx = heightPx;
        }

        if (source.TryGetProperty("pointCount", out var pointCount) && pointCount.TryGetInt32(out var pointCountValue))
        {
            target.PointCount = pointCountValue;
        }

        if (source.TryGetProperty("pointSize", out var pointSize) && pointSize.TryGetDouble(out var pointSizeValue))
        {
            target.PointSize = pointSizeValue;
        }

        if (source.TryGetProperty("interactionRadius", out var radius) && radius.TryGetInt32(out var radiusValue))
        {
            target.InteractionRadius = radiusValue;
        }

        if (source.TryGetProperty("interactionStrength", out var strength) && strength.TryGetInt32(out var strengthValue))
        {
            target.InteractionStrength = strengthValue;
        }

        if (source.TryGetProperty("returnSpeed", out var returnSpeed) && returnSpeed.TryGetInt32(out var returnSpeedValue))
        {
            target.ReturnSpeed = returnSpeedValue;
        }

        if (source.TryGetProperty("cycleIntervalSeconds", out var cycleInterval) &&
            cycleInterval.TryGetInt32(out var cycleIntervalValue))
        {
            target.CycleIntervalSeconds = cycleIntervalValue;
        }

        if (source.TryGetProperty("backgroundOpacityPercent", out var backgroundOpacity) &&
            backgroundOpacity.TryGetInt32(out var backgroundOpacityValue))
        {
            target.BackgroundOpacityPercent = backgroundOpacityValue;
        }

        if (source.TryGetProperty("hideText", out var hideText) &&
            hideText.ValueKind is JsonValueKind.True or JsonValueKind.False)
        {
            target.HideText = hideText.GetBoolean();
        }
    }

    private static List<ParticleIconImageSettings> ParseParticleIconImages(JsonElement imagesElement)
    {
        var images = new List<ParticleIconImageSettings>();
        foreach (var image in imagesElement.EnumerateArray())
        {
            if (image.ValueKind != JsonValueKind.Object)
            {
                continue;
            }

            var source = image.TryGetProperty("source", out var sourceProperty)
                ? sourceProperty.GetString()
                : image.TryGetProperty("imageSource", out var imageSourceProperty)
                    ? imageSourceProperty.GetString()
                    : null;
            if (string.IsNullOrWhiteSpace(source))
            {
                continue;
            }

            var name = image.TryGetProperty("name", out var nameProperty)
                ? nameProperty.GetString()
                : image.TryGetProperty("imageName", out var imageNameProperty)
                    ? imageNameProperty.GetString()
                    : "PATTERN";
            images.Add(new ParticleIconImageSettings
            {
                Source = source,
                Name = name ?? "PATTERN"
            });
        }

        return images;
    }

    private static bool TryGetDateTimeOffset(JsonElement element, out DateTimeOffset value)
    {
        if (element.ValueKind == JsonValueKind.String)
        {
            var text = element.GetString();
            if (DateTimeOffset.TryParse(text, out value))
            {
                return true;
            }
        }

        value = default;
        return false;
    }

    private void OnSourceInitialized(object? sender, EventArgs e)
    {
        if (Environment.GetEnvironmentVariable("HUD_WALLPAPER_NO_WORKERW") == "1")
        {
            ShowInTaskbar = true;
            return;
        }

        _windowHandle = new WindowInteropHelper(this).Handle;
        ApplyDesktopMode();
    }

    public void ReloadWallpaper()
    {
        _webView.Reload();
    }

    private void EnsureTelemetryBridgeStarted()
    {
        try
        {
            _telemetryBridge ??= new TelemetryBridge(_webView, _settings, new WindowInteropHelper(this).Handle);
            _telemetryBridge.Start();
            if (_onlineTelemetryKindsFromWeb is not null)
            {
                _telemetryBridge.SetOnlineTelemetryKinds(_onlineTelemetryKindsFromWeb);
            }
        }
        catch (Exception ex)
        {
            AppLog.Error("Telemetry bridge start failed", ex);
        }
    }

    private void OnSettingsChanged(object? sender, EventArgs e)
    {
        Dispatcher.BeginInvoke(() => ApplyDesktopMode());
    }

    private void OnCommandRequested(string command)
    {
        if (command == "enterEditMode")
        {
            Dispatcher.BeginInvoke(() => SetEditModeInteractiveOverride(true));
        }
        else if (command == "editModeExited")
        {
            Dispatcher.BeginInvoke(() => SetEditModeInteractiveOverride(false));
        }
    }

    private void SetEditModeInteractiveOverride(bool enabled)
    {
        if (_editModeInteractiveOverride == enabled)
        {
            return;
        }

        _editModeInteractiveOverride = enabled;
        ApplyDesktopMode(force: true);
    }

    private void ApplyDesktopMode(bool force = false)
    {
        if (_windowHandle == IntPtr.Zero ||
            Environment.GetEnvironmentVariable("HUD_WALLPAPER_NO_WORKERW") == "1")
        {
            return;
        }

        var settingsMode = _settings.Current.DesktopMode == "standard" ? "standard" : "clean";
        var mode = _editModeInteractiveOverride ? "clean" : settingsMode;
        if (!force && mode == _appliedDesktopMode)
        {
            return;
        }

        try
        {
            DesktopWorker.AttachToDesktop(_windowHandle, mode);
            _appliedDesktopMode = mode;
        }
        catch (Exception ex)
        {
            AppLog.Error($"Desktop mode apply failed: {mode}", ex);
        }
    }

    private void OnClosing(object? sender, CancelEventArgs e)
    {
        _settings.SettingsChanged -= OnSettingsChanged;
        _settings.CommandRequested -= OnCommandRequested;
        DesktopWorker.DetachFromDesktop(_windowHandle);
        if (_webView.CoreWebView2 is not null)
        {
            _webView.CoreWebView2.WebMessageReceived -= OnWebMessageReceived;
        }

        _telemetryBridge?.Dispose();
    }
}
