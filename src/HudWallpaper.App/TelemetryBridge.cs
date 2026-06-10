using System;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Web.WebView2.Wpf;

namespace HudWallpaper.App;

internal sealed class TelemetryBridge : IDisposable
{
    private readonly WebView2 _webView;
    private readonly SettingsService _settings;
    private readonly IntPtr _appWindowHandle;
    private readonly SystemTelemetryCollector _collector = new();
    private readonly OnlineTelemetryCollector _onlineCollector = new();
    private readonly CancellationTokenSource _cts = new();
    private readonly SemaphoreSlim _onlineWakeSignal = new(0, 1);
    private readonly object _runtimeStateLock = new();
    private readonly object _onlineTelemetryLock = new();
    private Task? _systemLoopTask;
    private Task? _audioLoopTask;
    private Task? _onlineLoopTask;
    private bool _samplingPaused;
    private string[] _onlineTelemetryKinds = Array.Empty<string>();
    private DateTimeOffset _lastRuntimeStateFrame = DateTimeOffset.MinValue;
    private bool _disposed;

    public TelemetryBridge(WebView2 webView, SettingsService settings, IntPtr appWindowHandle)
    {
        _webView = webView;
        _settings = settings;
        _appWindowHandle = appWindowHandle;
        _settings.SettingsChanged += OnSettingsChanged;
        _settings.CommandRequested += OnCommandRequested;
    }

    public void Start()
    {
        if (_systemLoopTask is not null)
        {
            PublishSettings();
            return;
        }

        PublishSettings();
        try
        {
            _collector.SetAudioAnalyzerEnabled(_settings.Current.AudioVisualizerEnabled);
            SetOnlineTelemetryKinds(GetOnlineTelemetryKinds(_settings.Current), signal: false);
            _collector.Start();
        }
        catch (Exception ex)
        {
            AppLog.Error("Telemetry collector start failed", ex);
        }

        _systemLoopTask = Task.Run(() => RunSystemLoopAsync(_cts.Token));
        _audioLoopTask = Task.Run(() => RunAudioLoopAsync(_cts.Token));
        _onlineLoopTask = Task.Run(() => RunOnlineLoopAsync(_cts.Token));
        PublishSettings();
    }

    public void SetOnlineTelemetryRequired(bool required)
    {
        SetOnlineTelemetryKinds(required ? GetOnlineTelemetryKinds(_settings.Current) : Array.Empty<string>());
    }

    public void SetOnlineTelemetryKinds(IEnumerable<string>? kindIds)
    {
        SetOnlineTelemetryKinds(kindIds, signal: true);
    }

    private void SetOnlineTelemetryKinds(IEnumerable<string>? kindIds, bool signal)
    {
        var nextKinds = NormalizeOnlineTelemetryKinds(kindIds);
        var changed = false;

        lock (_onlineTelemetryLock)
        {
            if (!_onlineTelemetryKinds.SequenceEqual(nextKinds, StringComparer.OrdinalIgnoreCase))
            {
                _onlineTelemetryKinds = nextKinds;
                changed = true;
            }
        }

        if (changed && signal)
        {
            SignalOnlineLoop();
        }
    }

    public void PublishSettings()
    {
        PostFrame(new
        {
            settings = new
            {
                backgroundImagePath = _settings.Current.BackgroundImagePath,
                backgroundImageUri = _settings.GetBackgroundImageUri(),
                frameRateLimitFps = _settings.Current.FrameRateLimitFps,
                renderQualityMode = _settings.Current.RenderQualityMode,
                desktopMode = _settings.Current.DesktopMode,
                backgroundToneMode = _settings.Current.BackgroundToneMode,
                pixelStripesEnabled = _settings.Current.PixelStripesEnabled,
                hudGlowEnabled = _settings.Current.HudGlowEnabled,
                chartGlowEnabled = _settings.Current.ChartGlowEnabled,
                overlayMotionEnabled = _settings.Current.OverlayMotionEnabled,
                albumArtEnabled = _settings.Current.AlbumArtEnabled,
                audioVisualizerEnabled = _settings.Current.AudioVisualizerEnabled,
                backgroundEffectsEnabled = _settings.Current.BackgroundEffectsEnabled,
                hudBrightnessPercent = _settings.Current.HudBrightnessPercent,
                backgroundHueDegrees = _settings.Current.BackgroundHueDegrees,
                backgroundSaturationPercent = _settings.Current.BackgroundSaturationPercent,
                backgroundBrightnessPercent = _settings.Current.BackgroundBrightnessPercent,
                settingsLanguage = _settings.Current.SettingsLanguage,
                timeZoneRows = _settings.Current.TimeZoneRows.Select(row => new
                {
                    label = row.Label,
                    offsetHours = row.OffsetHours
                }).ToArray(),
                terminalLineCount = _settings.Current.TerminalLineCount,
                notePanel = new
                {
                    title = _settings.Current.NotePanel.Title,
                    body = _settings.Current.NotePanel.Body,
                    widthPx = _settings.Current.NotePanel.WidthPx,
                    heightPx = _settings.Current.NotePanel.HeightPx
                },
                countdownPanel = new
                {
                    title = _settings.Current.CountdownPanel.Title,
                    startAt = _settings.Current.CountdownPanel.StartAt,
                    targetAt = _settings.Current.CountdownPanel.TargetAt
                },
                panelDefinitions = HudPanelCatalog.Panels.Select(panel => new
                {
                    id = panel.Id,
                    label = panel.Label,
                    labelZh = panel.ChineseLabel,
                    group = panel.Group,
                    defaultEnabled = panel.DefaultEnabled,
                    customizable = panel.IsCustomizable
                }).ToArray(),
                panelInstances = _settings.Current.PanelInstances.Select(instance => new
                {
                    instanceId = instance.InstanceId,
                    kindId = instance.KindId,
                    enabled = instance.Enabled,
                    position = instance.Position is null
                        ? null
                        : new
                        {
                            leftPercent = instance.Position.LeftPercent,
                            topPercent = instance.Position.TopPercent
                        },
                    timeZoneRows = instance.TimeZoneRows?.Select(row => new
                    {
                        label = row.Label,
                        offsetHours = row.OffsetHours
                    }).ToArray(),
                    terminalLineCount = instance.TerminalLineCount,
                    notePanel = instance.NotePanel is null
                        ? null
                        : new
                        {
                            title = instance.NotePanel.Title,
                            body = instance.NotePanel.Body,
                            widthPx = instance.NotePanel.WidthPx,
                            heightPx = instance.NotePanel.HeightPx
                        },
                    countdownPanel = instance.CountdownPanel is null
                        ? null
                        : new
                        {
                            title = instance.CountdownPanel.Title,
                            startAt = instance.CountdownPanel.StartAt,
                            targetAt = instance.CountdownPanel.TargetAt
                        },
                    particleModelPanel = instance.ParticleModelPanel is null
                        ? null
                        : new
                        {
                            modelSource = instance.ParticleModelPanel.ModelSource,
                            modelName = instance.ParticleModelPanel.ModelName,
                            widthPx = instance.ParticleModelPanel.WidthPx,
                            aspectRatio = instance.ParticleModelPanel.AspectRatio,
                            rotationSpeed = instance.ParticleModelPanel.RotationSpeed,
                            animationIntervalSeconds = instance.ParticleModelPanel.AnimationIntervalSeconds,
                            pointDensity = instance.ParticleModelPanel.PointDensity,
                            modelScale = instance.ParticleModelPanel.ModelScale,
                            backgroundOpacityPercent = instance.ParticleModelPanel.BackgroundOpacityPercent,
                            hideText = instance.ParticleModelPanel.HideText
                        },
                    particleIconPanel = instance.ParticleIconPanel is null
                        ? null
                        : new
                        {
                            imageSource = instance.ParticleIconPanel.ImageSource,
                            imageName = instance.ParticleIconPanel.ImageName,
                            images = instance.ParticleIconPanel.Images.Select(image => new
                            {
                                source = image.Source,
                                name = image.Name
                            }).ToArray(),
                            widthPx = instance.ParticleIconPanel.WidthPx,
                            heightPx = instance.ParticleIconPanel.HeightPx,
                            pointCount = instance.ParticleIconPanel.PointCount,
                            pointSize = instance.ParticleIconPanel.PointSize,
                            interactionRadius = instance.ParticleIconPanel.InteractionRadius,
                            interactionStrength = instance.ParticleIconPanel.InteractionStrength,
                            returnSpeed = instance.ParticleIconPanel.ReturnSpeed,
                            cycleIntervalSeconds = instance.ParticleIconPanel.CycleIntervalSeconds,
                            backgroundOpacityPercent = instance.ParticleIconPanel.BackgroundOpacityPercent,
                            hideText = instance.ParticleIconPanel.HideText
                        }
                }).ToArray(),
                panels = HudPanelCatalog.Panels.Select(panel => new
                {
                    id = panel.Id,
                    label = panel.Label,
                    labelZh = panel.ChineseLabel,
                    group = panel.Group,
                    customizable = panel.IsCustomizable,
                    enabled = HudPanelCatalog.IsPanelEnabled(_settings.Current, panel.Id),
                    position = _settings.Current.PanelPositions.TryGetValue(panel.Id, out var position)
                        ? new
                        {
                            leftPercent = position.LeftPercent,
                            topPercent = position.TopPercent
                        }
                        : null
                }).ToArray()
            }
        });
    }

    private async Task RunSystemLoopAsync(CancellationToken token)
    {
        while (!token.IsCancellationRequested)
        {
            try
            {
                if (!UpdateSamplingPauseState())
                {
                    PostFrame(await _collector.CollectSystemAsync());
                }
            }
            catch (Exception ex)
            {
                AppLog.Error("System telemetry frame failed", ex);
            }

            var delay = _samplingPaused ? 1000 : Math.Clamp(_settings.Current.SamplingIntervalMs, 250, 5000);
            await DelayAsync(delay, token);
        }
    }

    private async Task RunAudioLoopAsync(CancellationToken token)
    {
        while (!token.IsCancellationRequested)
        {
            try
            {
                if (!UpdateSamplingPauseState())
                {
                    PostFrame(await _collector.CollectAudioAsync(
                        _settings.Current.AudioVisualizerEnabled,
                        _settings.Current.AlbumArtEnabled));
                }
            }
            catch (Exception ex)
            {
                AppLog.Error("Audio telemetry frame failed", ex);
            }

            var delay = _samplingPaused ? 1000 : Math.Clamp(_settings.Current.AudioSamplingIntervalMs, 50, 2000);
            await DelayAsync(delay, token);
        }
    }

    private async Task RunOnlineLoopAsync(CancellationToken token)
    {
        while (!token.IsCancellationRequested)
        {
            var onlineKinds = GetCurrentOnlineTelemetryKinds();
            if (onlineKinds.Length == 0)
            {
                await DelayOnlineAsync(TimeSpan.FromSeconds(2), token);
                continue;
            }

            try
            {
                if (!UpdateSamplingPauseState())
                {
                    PostFrame(await _onlineCollector.CollectAsync(onlineKinds, token));
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                AppLog.Error("Online telemetry frame failed", ex);
            }

            var delay = _samplingPaused ? TimeSpan.FromMinutes(1) : TimeSpan.FromMinutes(15);
            await DelayOnlineAsync(delay, token);
        }
    }

    private static string[] GetOnlineTelemetryKinds(AppSettings settings)
    {
        return NormalizeOnlineTelemetryKinds(settings.PanelInstances
            .Where(instance => instance.Enabled)
            .Select(instance => instance.KindId));
    }

    private static string[] NormalizeOnlineTelemetryKinds(IEnumerable<string>? kindIds)
    {
        if (kindIds is null)
        {
            return Array.Empty<string>();
        }

        return kindIds
            .Where(IsOnlineTelemetryPanel)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(kind => kind, StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }

    private string[] GetCurrentOnlineTelemetryKinds()
    {
        lock (_onlineTelemetryLock)
        {
            return _onlineTelemetryKinds.ToArray();
        }
    }

    private static bool IsOnlineTelemetryPanel(string? kindId)
    {
        return string.Equals(kindId, "weather", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(kindId, "sunset", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(kindId, "solar-cycle", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(kindId, "moon-phase", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(kindId, "air-quality", StringComparison.OrdinalIgnoreCase);
    }

    private bool UpdateSamplingPauseState()
    {
        var paused = ForegroundWindowPauseDetector.ShouldPauseForForegroundWindow(_appWindowHandle);
        var now = DateTimeOffset.UtcNow;
        var shouldPost = false;

        lock (_runtimeStateLock)
        {
            if (paused != _samplingPaused ||
                paused && now - _lastRuntimeStateFrame > TimeSpan.FromSeconds(5))
            {
                _samplingPaused = paused;
                _lastRuntimeStateFrame = now;
                shouldPost = true;
            }
        }

        if (shouldPost)
        {
            PostFrame(new
            {
                runtime = new
                {
                    samplingPaused = paused
                }
            });
        }

        return paused;
    }

    private static async Task DelayAsync(int milliseconds, CancellationToken token)
    {
        try
        {
            await Task.Delay(milliseconds, token);
        }
        catch (TaskCanceledException)
        {
        }
    }

    private async Task DelayOnlineAsync(TimeSpan delay, CancellationToken token)
    {
        try
        {
            await _onlineWakeSignal.WaitAsync(delay, token);
        }
        catch (OperationCanceledException)
        {
        }
    }

    private void SignalOnlineLoop()
    {
        try
        {
            if (_onlineWakeSignal.CurrentCount == 0)
            {
                _onlineWakeSignal.Release();
            }
        }
        catch (ObjectDisposedException)
        {
        }
        catch (SemaphoreFullException)
        {
        }
    }

    private void PostFrame(object frame)
    {
        var json = JsonSerializer.Serialize(frame);
        _webView.Dispatcher.BeginInvoke(() =>
        {
            if (!_disposed && _webView.CoreWebView2 is not null)
            {
                _webView.CoreWebView2.PostWebMessageAsJson(json);
            }
        });
    }

    private void OnSettingsChanged(object? sender, EventArgs e)
    {
        _collector.SetAudioAnalyzerEnabled(_settings.Current.AudioVisualizerEnabled);
        SetOnlineTelemetryKinds(GetOnlineTelemetryKinds(_settings.Current));
        PublishSettings();
    }

    private void OnCommandRequested(string command)
    {
        object commandFrame = command.StartsWith("addPanel:", StringComparison.OrdinalIgnoreCase)
            ? new
            {
                type = "addPanel",
                kindId = command["addPanel:".Length..]
            }
            : command.StartsWith("setEditLanguage:", StringComparison.OrdinalIgnoreCase)
                ? new
                {
                    type = "setEditLanguage",
                    language = command["setEditLanguage:".Length..]
                }
                : new
                {
                    type = command
                };

        PostFrame(new
        {
            command = commandFrame
        });
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _cts.Cancel();
        _settings.SettingsChanged -= OnSettingsChanged;
        _settings.CommandRequested -= OnCommandRequested;
        _collector.Dispose();
        _onlineCollector.Dispose();
        _onlineWakeSignal.Dispose();
        _cts.Dispose();
    }
}
