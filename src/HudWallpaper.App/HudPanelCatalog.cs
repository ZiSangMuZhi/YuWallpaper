namespace HudWallpaper.App;

internal sealed record HudPanelDefinition(
    string Id,
    string Label,
    string ChineseLabel,
    string Group,
    bool DefaultEnabled = true,
    bool IsCustomizable = false)
{
    public string DisplayLabel(string language) => language == "zh" ? ChineseLabel : Label;
}

internal sealed record HudPanelCategoryDefinition(
    string Id,
    string Label,
    string ChineseLabel,
    string Description,
    string ChineseDescription)
{
    public string DisplayLabel(string language) => language == "zh" ? ChineseLabel : Label;

    public string DisplayDescription(string language) => language == "zh" ? ChineseDescription : Description;
}

internal static class HudPanelCatalog
{
    public const string CategoryAll = "all";
    public const string CategoryTelemetry = "telemetry";
    public const string CategoryCustom = "custom";
    public const string CategoryDecorative = "decorative";
    public const string CategoryOnline = "online";

    public static IReadOnlyList<HudPanelCategoryDefinition> Categories { get; } =
    [
        new(CategoryAll, "All modules", "\u6240\u6709\u677f\u5757", "FULL CATALOG", "\u5b8c\u6574\u5217\u8868"),
        new(CategoryTelemetry, "System telemetry", "\u7cfb\u7edf\u9065\u6d4b", "LOCAL DATA", "\u672c\u673a\u6570\u636e"),
        new(CategoryCustom, "User custom", "\u7528\u6237\u81ea\u5b9a\u4e49", "EDITABLE", "\u53ef\u7f16\u8f91"),
        new(CategoryDecorative, "Decorative", "\u88c5\u9970\u6027\u677f\u5757", "VISUAL ONLY", "\u89c6\u89c9\u88c5\u9970"),
        new(CategoryOnline, "Online required", "\u9700\u8054\u7f51\u7684\u677f\u5757", "NETWORK DATA", "\u8054\u7f51\u6570\u636e")
    ];

    public static IReadOnlyList<HudPanelDefinition> Panels { get; } =
    [
        new("time", "Local system time", "\u672c\u5730\u7cfb\u7edf\u65f6\u95f4", CategoryTelemetry, true, true),
        new("media", "Now playing", "\u6b63\u5728\u64ad\u653e", CategoryTelemetry),
        new("cpu-summary", "CPU package", "CPU \u5c01\u88c5", CategoryTelemetry),
        new("cpu-cores", "Logical processors", "\u903b\u8f91\u5904\u7406\u5668", CategoryTelemetry),
        new("memory", "Memory", "\u5185\u5b58", CategoryTelemetry),
        new("gpu", "Graphics", "\u56fe\u5f62\u5904\u7406\u5668", CategoryTelemetry),
        new("network", "Network adapters", "\u7f51\u7edc\u9002\u914d\u5668", CategoryTelemetry),
        new("storage-array", "Storage array", "\u5b58\u50a8\u9635\u5217", CategoryTelemetry, false),
        new("thermal-bus", "Thermal bus", "\u6e29\u63a7\u603b\u7ebf", CategoryTelemetry, false),
        new("process-watch", "Process watch", "\u8fdb\u7a0b\u5360\u7528\u699c", CategoryTelemetry, false),
        new("terminal", "Process queue", "\u8fdb\u7a0b\u961f\u5217", CategoryDecorative, true, true),
        new("status", "Data link", "\u6570\u636e\u94fe\u8def", CategoryDecorative),
        new("signal-log", "Signal log", "\u4fe1\u53f7\u65e5\u5fd7", CategoryDecorative, false),
        new("particle-model", "Particle model", "\u7c92\u5b50\u6a21\u578b", CategoryDecorative, false, true),
        new("particle-icon", "Particle icon", "\u4e8c\u7ef4\u7c92\u5b50\u56fe\u6807", CategoryDecorative, false, true),
        new("note", "Note", "\u4fbf\u7b7e", CategoryCustom, false, true),
        new("countdown", "Countdown", "\u5012\u8ba1\u65f6", CategoryCustom, false, true),
        new("weather", "Weather", "\u5929\u6c14", CategoryOnline, false),
        new("sunset", "Sunset time", "\u65e5\u843d\u65f6\u95f4", CategoryOnline, false),
        new("solar-cycle", "Solar cycle", "\u663c\u591c\u5468\u671f", CategoryOnline, false),
        new("moon-phase", "Moon phase", "\u6708\u76f8", CategoryOnline, false),
        new("air-quality", "Air quality", "\u7a7a\u6c14\u8d28\u91cf", CategoryOnline, false)
    ];

    public static bool IsPanelEnabled(AppSettings settings, string id)
    {
        return settings.EnabledPanels.TryGetValue(id, out var enabled)
            ? enabled
            : Panels.FirstOrDefault(panel => panel.Id == id)?.DefaultEnabled != false;
    }

    public static void EnsurePanelDefaults(AppSettings settings)
    {
        foreach (var panel in Panels)
        {
            settings.EnabledPanels.TryAdd(panel.Id, panel.DefaultEnabled);
        }
    }
}
