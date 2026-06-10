namespace HudWallpaper.App;

internal sealed class AppSettings
{
    public int SamplingIntervalMs { get; set; } = 1000;
    public int AudioSamplingIntervalMs { get; set; } = 250;
    public int FrameRateLimitFps { get; set; } = 30;
    public string RenderQualityMode { get; set; } = "balanced";
    public string? BackgroundImagePath { get; set; }
    public string DesktopMode { get; set; } = "standard";
    public string BackgroundToneMode { get; set; } = "dark";
    public bool PixelStripesEnabled { get; set; } = true;
    public bool HudGlowEnabled { get; set; } = true;
    public bool ChartGlowEnabled { get; set; } = true;
    public bool OverlayMotionEnabled { get; set; } = true;
    public bool AlbumArtEnabled { get; set; } = true;
    public bool AudioVisualizerEnabled { get; set; } = true;
    public bool BackgroundEffectsEnabled { get; set; } = true;
    public int HudBrightnessPercent { get; set; } = 100;
    public int BackgroundHueDegrees { get; set; }
    public int BackgroundSaturationPercent { get; set; } = 28;
    public int BackgroundBrightnessPercent { get; set; } = 50;
    public string SettingsLanguage { get; set; } = "en";
    public Dictionary<string, bool> EnabledPanels { get; set; } = [];
    public Dictionary<string, PanelPosition> PanelPositions { get; set; } = [];
    public List<PanelInstanceSettings> PanelInstances { get; set; } = [];
    public List<TimeZonePanelRow> TimeZoneRows { get; set; } =
    [
        new() { Label = "UTC-4", OffsetHours = -4 },
        new() { Label = "UTC+8", OffsetHours = 8 }
    ];
    public int TerminalLineCount { get; set; } = 7;
    public NotePanelSettings NotePanel { get; set; } = new();
    public CountdownPanelSettings CountdownPanel { get; set; } = new();
    public bool StartWithWindows { get; set; }
    public bool HighPriority { get; set; }
    public bool CheckForUpdatesOnStartup { get; set; } = true;
}

internal sealed class PanelPosition
{
    public double LeftPercent { get; set; }
    public double TopPercent { get; set; }
}

internal sealed class PanelInstanceSettings
{
    public string InstanceId { get; set; } = "";
    public string KindId { get; set; } = "";
    public bool Enabled { get; set; } = true;
    public PanelPosition? Position { get; set; }
    public List<TimeZonePanelRow>? TimeZoneRows { get; set; }
    public int? TerminalLineCount { get; set; }
    public NotePanelSettings? NotePanel { get; set; }
    public CountdownPanelSettings? CountdownPanel { get; set; }
    public ParticleModelPanelSettings? ParticleModelPanel { get; set; }
    public ParticleIconPanelSettings? ParticleIconPanel { get; set; }
}

internal sealed class TimeZonePanelRow
{
    public string Label { get; set; } = "UTC";
    public double OffsetHours { get; set; }
}

internal sealed class NotePanelSettings
{
    public string Title { get; set; } = "NOTE";
    public string Body { get; set; } = "DOUBLE CLICK EDIT MODE TO CUSTOMIZE THIS NOTE.";
    public int WidthPx { get; set; } = 320;
    public int HeightPx { get; set; } = 170;
}

internal sealed class CountdownPanelSettings
{
    public string Title { get; set; } = "TARGET DATE TIME COUNTDOWN";
    public DateTimeOffset StartAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset TargetAt { get; set; } = DateTimeOffset.UtcNow.AddDays(1);
}

internal sealed class ParticleModelPanelSettings
{
    public string ModelSource { get; set; } = "models/spaceship.bin";
    public string ModelName { get; set; } = "SPACESHIP.BIN";
    public int WidthPx { get; set; } = 420;
    public string AspectRatio { get; set; } = "16:9";
    public int RotationSpeed { get; set; } = 36;
    public int AnimationIntervalSeconds { get; set; } = 10;
    public int PointDensity { get; set; } = 3600;
    public int ModelScale { get; set; } = 270;
    public int BackgroundOpacityPercent { get; set; } = 18;
    public bool HideText { get; set; }
}

internal sealed class ParticleIconPanelSettings
{
    public string ImageSource { get; set; } = "assets/hud/patterns/samples/particle-icon-sample-data-monolith.png";
    public string ImageName { get; set; } = "DATA MONOLITH";
    public List<ParticleIconImageSettings> Images { get; set; } =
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
    public int WidthPx { get; set; } = 280;
    public int HeightPx { get; set; } = 280;
    public int PointCount { get; set; } = 900;
    public double PointSize { get; set; } = 2.4;
    public int InteractionRadius { get; set; } = 72;
    public int InteractionStrength { get; set; } = 42;
    public int ReturnSpeed { get; set; } = 18;
    public int CycleIntervalSeconds { get; set; } = 10;
    public int BackgroundOpacityPercent { get; set; } = 14;
    public bool HideText { get; set; }
}

internal sealed class ParticleIconImageSettings
{
    public string Source { get; set; } = "assets/hud/patterns/samples/particle-icon-sample-data-monolith.png";
    public string Name { get; set; } = "DATA MONOLITH";
}
