using System;
using System.IO;
using System.Text.Json;

namespace HudWallpaper.App;

internal sealed class SettingsService
{
    public const string WebHostName = "hudwallpaper.local";

    private readonly string _settingsDir;
    private readonly string _settingsPath;

    public SettingsService()
    {
        var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        _settingsDir = Path.Combine(localAppData, "YuWallpaper");
        Directory.CreateDirectory(_settingsDir);
        _settingsPath = Path.Combine(_settingsDir, "settings.json");
        var legacySettingsPath = Path.Combine(localAppData, "HudWallpaper", "settings.json");
        if (!File.Exists(_settingsPath) && File.Exists(legacySettingsPath))
        {
            File.Copy(legacySettingsPath, _settingsPath, false);
        }
    }

    public AppSettings Current { get; private set; } = new();
    public string SettingsDirectory => _settingsDir;

    public event EventHandler? SettingsChanged;
    public event Action<string>? CommandRequested;

    public void Load()
    {
        if (!File.Exists(_settingsPath))
        {
            NormalizeCurrent();
            return;
        }

        try
        {
            var json = File.ReadAllText(_settingsPath);
            Current = JsonSerializer.Deserialize<AppSettings>(json) ?? new AppSettings();
            NormalizeCurrent();
        }
        catch
        {
            Current = new AppSettings();
            NormalizeCurrent();
        }
    }

    public void Save(AppSettings settings)
    {
        Current = settings;
        NormalizeCurrent();
        WriteCurrent();
        SettingsChanged?.Invoke(this, EventArgs.Empty);
    }

    public void SavePanelPositions(Dictionary<string, PanelPosition> positions)
    {
        Current.PanelPositions = positions;
        NormalizeCurrent();
        WriteCurrent();
        SettingsChanged?.Invoke(this, EventArgs.Empty);
    }

    public void RequestCommand(string command)
    {
        CommandRequested?.Invoke(command);
    }

    private void WriteCurrent()
    {
        var json = JsonSerializer.Serialize(Current, new JsonSerializerOptions { WriteIndented = true });
        File.WriteAllText(_settingsPath, json);
    }

    private void NormalizeCurrent()
    {
        Current.EnabledPanels ??= [];
        Current.PanelPositions ??= [];
        Current.PanelInstances ??= [];
        Current.TimeZoneRows ??=
        [
            new() { Label = "UTC-4", OffsetHours = -4 },
            new() { Label = "UTC+8", OffsetHours = 8 }
        ];
        Current.NotePanel ??= new NotePanelSettings();
        Current.CountdownPanel ??= new CountdownPanelSettings();

        HudPanelCatalog.EnsurePanelDefaults(Current);
        if (Current.PanelInstances.Count == 0)
        {
            MigrateLegacyPanelInstances();
        }

        NormalizePanelInstances();
        Current.SamplingIntervalMs = Math.Clamp(Current.SamplingIntervalMs, 250, 5000);
        Current.AudioSamplingIntervalMs = Math.Clamp(Current.AudioSamplingIntervalMs, 50, 2000);
        Current.FrameRateLimitFps = Math.Clamp(Current.FrameRateLimitFps, 15, 60);
        Current.RenderQualityMode = NormalizeRenderQualityMode(Current.RenderQualityMode);
        Current.DesktopMode = string.Equals(Current.DesktopMode, "standard", StringComparison.OrdinalIgnoreCase)
            ? "standard"
            : "clean";
        Current.BackgroundToneMode = string.Equals(Current.BackgroundToneMode, "original", StringComparison.OrdinalIgnoreCase)
            ? "original"
            : "dark";
        Current.SettingsLanguage = string.Equals(Current.SettingsLanguage, "zh", StringComparison.OrdinalIgnoreCase)
            ? "zh"
            : "en";
        Current.HudBrightnessPercent = Math.Clamp(Current.HudBrightnessPercent, 50, 160);
        Current.BackgroundHueDegrees = Math.Clamp(Current.BackgroundHueDegrees, 0, 360);
        Current.BackgroundSaturationPercent = Math.Clamp(Current.BackgroundSaturationPercent, 0, 200);
        Current.BackgroundBrightnessPercent = Math.Clamp(Current.BackgroundBrightnessPercent, 10, 140);
        Current.TerminalLineCount = Math.Clamp(Current.TerminalLineCount, 3, 12);
        Current.NotePanel.Title = ClampText(Current.NotePanel.Title, "NOTE", 80);
        Current.NotePanel.Body = ClampText(Current.NotePanel.Body, "", 600);
        Current.NotePanel.WidthPx = Math.Clamp(Current.NotePanel.WidthPx, 180, 640);
        Current.NotePanel.HeightPx = Math.Clamp(Current.NotePanel.HeightPx, 100, 420);

        if (Current.TimeZoneRows.Count == 0)
        {
            Current.TimeZoneRows.Add(new TimeZonePanelRow { Label = "UTC+0", OffsetHours = 0 });
        }

        Current.TimeZoneRows = Current.TimeZoneRows
            .Take(8)
            .Select(row => new TimeZonePanelRow
            {
                Label = ClampText(row.Label, "UTC", 24),
                OffsetHours = Math.Clamp(row.OffsetHours, -14, 14)
            })
            .ToList();

        Current.CountdownPanel.Title = ClampText(Current.CountdownPanel.Title, "TARGET DATE TIME COUNTDOWN", 80);
        if (Current.CountdownPanel.TargetAt == default)
        {
            Current.CountdownPanel.TargetAt = DateTimeOffset.UtcNow.AddDays(1);
        }
    }

    private void MigrateLegacyPanelInstances()
    {
        foreach (var panel in HudPanelCatalog.Panels)
        {
            Current.PanelInstances.Add(new PanelInstanceSettings
            {
                InstanceId = panel.Id,
                KindId = panel.Id,
                Enabled = HudPanelCatalog.IsPanelEnabled(Current, panel.Id),
                Position = Current.PanelPositions.TryGetValue(panel.Id, out var position)
                    ? new PanelPosition { LeftPercent = position.LeftPercent, TopPercent = position.TopPercent }
                    : null,
                TimeZoneRows = panel.Id == "time" ? CloneTimeZones(Current.TimeZoneRows) : null,
                TerminalLineCount = panel.Id == "terminal" ? Current.TerminalLineCount : null,
                NotePanel = panel.Id == "note" ? CloneNote(Current.NotePanel) : null,
                CountdownPanel = panel.Id == "countdown" ? CloneCountdown(Current.CountdownPanel) : null,
                ParticleModelPanel = panel.Id == "particle-model" ? new ParticleModelPanelSettings() : null,
                ParticleIconPanel = panel.Id == "particle-icon" ? new ParticleIconPanelSettings() : null
            });
        }
    }

    private void NormalizePanelInstances()
    {
        var knownKinds = HudPanelCatalog.Panels.Select(panel => panel.Id).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var seenIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var normalized = new List<PanelInstanceSettings>();

        foreach (var instance in Current.PanelInstances)
        {
            if (instance is null || string.IsNullOrWhiteSpace(instance.KindId) || !knownKinds.Contains(instance.KindId))
            {
                continue;
            }

            var kindId = instance.KindId.Trim();
            var instanceId = string.IsNullOrWhiteSpace(instance.InstanceId)
                ? kindId
                : instance.InstanceId.Trim();
            if (!seenIds.Add(instanceId))
            {
                instanceId = $"{kindId}-{Guid.NewGuid():N}"[..(kindId.Length + 9)];
                seenIds.Add(instanceId);
            }

            normalized.Add(new PanelInstanceSettings
            {
                InstanceId = instanceId,
                KindId = kindId,
                Enabled = instance.Enabled,
                Position = instance.Position is null
                    ? null
                    : new PanelPosition
                    {
                        LeftPercent = Math.Clamp(instance.Position.LeftPercent, 0, 100),
                        TopPercent = Math.Clamp(instance.Position.TopPercent, 0, 100)
                    },
                TimeZoneRows = instance.TimeZoneRows is null ? null : NormalizeTimeZoneRows(instance.TimeZoneRows),
                TerminalLineCount = instance.TerminalLineCount.HasValue ? Math.Clamp(instance.TerminalLineCount.Value, 3, 12) : null,
                NotePanel = instance.NotePanel is null ? null : NormalizeNote(instance.NotePanel),
                CountdownPanel = instance.CountdownPanel is null ? null : NormalizeCountdown(instance.CountdownPanel),
                ParticleModelPanel = instance.ParticleModelPanel is null ? null : NormalizeParticleModel(instance.ParticleModelPanel),
                ParticleIconPanel = instance.ParticleIconPanel is null ? null : NormalizeParticleIcon(instance.ParticleIconPanel)
            });
        }

        foreach (var panel in HudPanelCatalog.Panels)
        {
            if (seenIds.Contains(panel.Id))
            {
                continue;
            }

            normalized.Add(new PanelInstanceSettings
            {
                InstanceId = panel.Id,
                KindId = panel.Id,
                Enabled = panel.DefaultEnabled,
                TimeZoneRows = panel.Id == "time" ? CloneTimeZones(Current.TimeZoneRows) : null,
                TerminalLineCount = panel.Id == "terminal" ? Current.TerminalLineCount : null,
                NotePanel = panel.Id == "note" ? CloneNote(Current.NotePanel) : null,
                CountdownPanel = panel.Id == "countdown" ? CloneCountdown(Current.CountdownPanel) : null,
                ParticleModelPanel = panel.Id == "particle-model" ? new ParticleModelPanelSettings() : null,
                ParticleIconPanel = panel.Id == "particle-icon" ? new ParticleIconPanelSettings() : null
            });
        }

        Current.PanelInstances = normalized;
        Current.EnabledPanels = normalized
            .GroupBy(instance => instance.KindId, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(group => group.Key, group => group.Any(instance => instance.Enabled), StringComparer.OrdinalIgnoreCase);
        Current.PanelPositions = normalized
            .Where(instance => instance.Position is not null)
            .ToDictionary(
                instance => instance.InstanceId,
                instance => new PanelPosition
                {
                    LeftPercent = instance.Position!.LeftPercent,
                    TopPercent = instance.Position.TopPercent
                },
                StringComparer.OrdinalIgnoreCase);
    }

    private static List<TimeZonePanelRow> NormalizeTimeZoneRows(IEnumerable<TimeZonePanelRow> rows)
    {
        var normalized = rows
            .Take(8)
            .Select(row => new TimeZonePanelRow
            {
                Label = ClampText(row.Label, "UTC", 24),
                OffsetHours = Math.Clamp(row.OffsetHours, -14, 14)
            })
            .ToList();

        if (normalized.Count == 0)
        {
            normalized.Add(new TimeZonePanelRow { Label = "UTC+0", OffsetHours = 0 });
        }

        return normalized;
    }

    private static List<TimeZonePanelRow> CloneTimeZones(IEnumerable<TimeZonePanelRow> rows)
    {
        return rows.Select(row => new TimeZonePanelRow
        {
            Label = row.Label,
            OffsetHours = row.OffsetHours
        }).ToList();
    }

    private static NotePanelSettings CloneNote(NotePanelSettings source)
    {
        return new NotePanelSettings
        {
            Title = source.Title,
            Body = source.Body,
            WidthPx = source.WidthPx,
            HeightPx = source.HeightPx
        };
    }

    private static CountdownPanelSettings CloneCountdown(CountdownPanelSettings source)
    {
        return new CountdownPanelSettings
        {
            Title = source.Title,
            StartAt = source.StartAt,
            TargetAt = source.TargetAt
        };
    }

    private static NotePanelSettings NormalizeNote(NotePanelSettings source)
    {
        return new NotePanelSettings
        {
            Title = ClampText(source.Title, "NOTE", 80),
            Body = ClampText(source.Body, "", 600),
            WidthPx = Math.Clamp(source.WidthPx, 180, 640),
            HeightPx = Math.Clamp(source.HeightPx, 100, 420)
        };
    }

    private static CountdownPanelSettings NormalizeCountdown(CountdownPanelSettings source)
    {
        return new CountdownPanelSettings
        {
            Title = ClampText(source.Title, "TARGET DATE TIME COUNTDOWN", 80),
            StartAt = source.StartAt == default ? DateTimeOffset.UtcNow : source.StartAt,
            TargetAt = source.TargetAt == default ? DateTimeOffset.UtcNow.AddDays(1) : source.TargetAt
        };
    }

    private static ParticleModelPanelSettings NormalizeParticleModel(ParticleModelPanelSettings source)
    {
        var aspectRatio = string.Equals(source.AspectRatio, "4:3", StringComparison.OrdinalIgnoreCase)
            ? "4:3"
            : "16:9";
        return new ParticleModelPanelSettings
        {
            ModelSource = string.IsNullOrWhiteSpace(source.ModelSource) ? "models/spaceship.bin" : source.ModelSource,
            ModelName = ClampText(source.ModelName, "SPACESHIP.BIN", 120),
            WidthPx = Math.Clamp(source.WidthPx, 260, 820),
            AspectRatio = aspectRatio,
            RotationSpeed = Math.Clamp(source.RotationSpeed, 0, 120),
            AnimationIntervalSeconds = Math.Clamp(source.AnimationIntervalSeconds, 4, 60),
            PointDensity = Math.Clamp(source.PointDensity, 600, 12000),
            ModelScale = Math.Clamp(source.ModelScale, 20, 500),
            BackgroundOpacityPercent = Math.Clamp(source.BackgroundOpacityPercent, 0, 60),
            HideText = source.HideText
        };
    }

    private static ParticleIconPanelSettings NormalizeParticleIcon(ParticleIconPanelSettings source)
    {
        var images = NormalizeParticleIconImages(source.Images, source);
        return new ParticleIconPanelSettings
        {
            ImageSource = images[0].Source,
            ImageName = images[0].Name,
            Images = images,
            WidthPx = Math.Clamp(source.WidthPx, 160, 640),
            HeightPx = Math.Clamp(source.HeightPx, 160, 640),
            PointCount = Math.Clamp(source.PointCount, 180, 2400),
            PointSize = Math.Clamp(source.PointSize, 1, 5),
            InteractionRadius = Math.Clamp(source.InteractionRadius, 24, 180),
            InteractionStrength = Math.Clamp(source.InteractionStrength, 0, 120),
            ReturnSpeed = Math.Clamp(source.ReturnSpeed, 4, 60),
            CycleIntervalSeconds = Math.Clamp(source.CycleIntervalSeconds, 4, 90),
            BackgroundOpacityPercent = Math.Clamp(source.BackgroundOpacityPercent, 0, 60),
            HideText = source.HideText
        };
    }

    private static List<ParticleIconImageSettings> NormalizeParticleIconImages(
        IEnumerable<ParticleIconImageSettings>? images,
        ParticleIconPanelSettings source)
    {
        var normalized = (images ?? [])
            .Where(image => image is not null && !string.IsNullOrWhiteSpace(image.Source))
            .Select(image => new ParticleIconImageSettings
            {
                Source = image.Source.Trim(),
                Name = ClampText(image.Name, "PATTERN", 120)
            })
            .ToList();
        normalized = ReplaceLegacyParticleIconImages(normalized);

        var legacySource = string.IsNullOrWhiteSpace(source.ImageSource)
            ? DefaultParticleIconImages()[0].Source
            : source.ImageSource.Trim();
        var legacyName = ClampText(source.ImageName, "DATA MONOLITH", 120);

        if (normalized.Count == 0)
        {
            if (IsLegacyParticleIconSource(legacySource))
            {
                normalized.AddRange(DefaultParticleIconImages());
            }
            else
            {
                normalized.Add(new ParticleIconImageSettings
                {
                    Source = legacySource,
                    Name = legacyName
                });
            }
        }

        return normalized
            .GroupBy(image => image.Source, StringComparer.OrdinalIgnoreCase)
            .Select(group => group.First())
            .Take(12)
            .ToList();
    }

    private static List<ParticleIconImageSettings> ReplaceLegacyParticleIconImages(List<ParticleIconImageSettings> images)
    {
        var output = new List<ParticleIconImageSettings>();
        var defaultsInserted = false;
        foreach (var image in images)
        {
            if (IsLegacyParticleIconSource(image.Source))
            {
                if (!defaultsInserted)
                {
                    output.AddRange(DefaultParticleIconImages());
                    defaultsInserted = true;
                }
                continue;
            }

            output.Add(image);
        }

        return output;
    }

    private static bool IsLegacyParticleIconSource(string? source)
    {
        var normalized = (source ?? string.Empty).Trim().Replace('\\', '/');
        return string.Equals(normalized, "assets/hud/patterns/yu-particle-mark.svg", StringComparison.OrdinalIgnoreCase);
    }

    private static List<ParticleIconImageSettings> DefaultParticleIconImages()
    {
        return
        [
            new()
            {
                Source = "assets/hud/patterns/samples/particle-icon-sample-data-monolith.png",
                Name = "DATA MONOLITH"
            },
            new()
            {
                Source = "assets/hud/patterns/samples/particle-icon-sample-orbit-slice.png",
                Name = "ORBIT SLICE"
            }
        ];
    }

    private static string ClampText(string? value, string fallback, int maxLength)
    {
        var text = string.IsNullOrWhiteSpace(value) ? fallback : value.Trim();
        return text.Length <= maxLength ? text : text[..maxLength];
    }

    private static string NormalizeRenderQualityMode(string? value)
    {
        return value?.Trim().ToLowerInvariant() switch
        {
            "high" => "high",
            "performance" => "performance",
            "minimal" => "minimal",
            _ => "balanced"
        };
    }

    public string? GetBackgroundImageUri()
    {
        var sourcePath = Current.BackgroundImagePath;
        if (string.IsNullOrWhiteSpace(sourcePath) || !File.Exists(sourcePath))
        {
            return null;
        }

        try
        {
            var extension = Path.GetExtension(sourcePath);
            if (string.IsNullOrWhiteSpace(extension))
            {
                extension = ".img";
            }

            var backgroundDir = Path.Combine(_settingsDir, "Background");
            Directory.CreateDirectory(backgroundDir);
            var targetPath = Path.Combine(backgroundDir, $"current{extension.ToLowerInvariant()}");

            foreach (var oldFile in Directory.EnumerateFiles(backgroundDir, "current.*"))
            {
                if (!oldFile.Equals(targetPath, StringComparison.OrdinalIgnoreCase))
                {
                    File.Delete(oldFile);
                }
            }

            File.Copy(sourcePath, targetPath, true);
            var version = File.GetLastWriteTimeUtc(targetPath).Ticks;
            return $"https://{WebHostName}/Background/{Uri.EscapeDataString(Path.GetFileName(targetPath))}?v={version}";
        }
        catch (Exception ex)
        {
            AppLog.Error("Background image cache failed", ex);
            return null;
        }
    }
}
