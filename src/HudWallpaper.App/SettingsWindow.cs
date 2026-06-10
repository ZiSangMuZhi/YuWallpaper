using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using MediaBrush = System.Windows.Media.Brush;
using MediaBrushes = System.Windows.Media.Brushes;
using Wpf = System.Windows.Controls;

namespace HudWallpaper.App;

internal sealed class SettingsWindow : Window
{
    private const string ToneDark = "dark";
    private const string ToneOriginal = "original";
    private const string DesktopModeClean = "clean";
    private const string DesktopModeStandard = "standard";
    private const string QualityHigh = "high";
    private const string QualityBalanced = "balanced";
    private const string QualityPerformance = "performance";
    private const string QualityMinimal = "minimal";

    private enum LayoutPreset
    {
        All,
        Left,
        Right
    }

    private static readonly MediaBrush BackgroundBrush = MakeBrush("#070807");
    private static readonly MediaBrush SurfaceBrush = MakeBrush("#10110f");
    private static readonly MediaBrush SurfaceSoftBrush = MakeBrush("#171915");
    private static readonly MediaBrush StrokeBrush = MakeBrush("#303229");
    private static readonly MediaBrush TextBrush = MakeBrush("#eee4d6");
    private static readonly MediaBrush MutedBrush = MakeBrush("#aaa498");
    private static readonly MediaBrush AccentBrush = MakeBrush("#ffc300");

    private readonly SettingsService _settings;
    private readonly Dictionary<string, bool> _panelEnabledDraft = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, Wpf.Button> _moduleButtons = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, Wpf.Button> _moduleCategoryButtons = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, int> _moduleClickStage = new(StringComparer.OrdinalIgnoreCase);

    private Wpf.TextBox _backgroundPath = null!;
    private Wpf.Slider _samplingSlider = null!;
    private Wpf.Slider _audioSamplingSlider = null!;
    private Wpf.Slider _frameRateSlider = null!;
    private Wpf.TextBlock _samplingValue = null!;
    private Wpf.TextBlock _audioSamplingValue = null!;
    private Wpf.TextBlock _frameRateValue = null!;
    private Wpf.TextBlock _applyStatus = null!;
    private Wpf.CheckBox _startup = null!;
    private Wpf.CheckBox _highPriority = null!;
    private Wpf.CheckBox _checkUpdatesOnStartup = null!;
    private Wpf.CheckBox _pixelStripes = null!;
    private Wpf.CheckBox _hudGlow = null!;
    private Wpf.CheckBox _chartGlow = null!;
    private Wpf.CheckBox _overlayMotion = null!;
    private Wpf.CheckBox _albumArt = null!;
    private Wpf.CheckBox _audioVisualizer = null!;
    private Wpf.CheckBox _backgroundEffects = null!;
    private Wpf.Slider _hudBrightnessSlider = null!;
    private Wpf.TextBlock _hudBrightnessValue = null!;
    private Wpf.Slider _backgroundHueSlider = null!;
    private Wpf.TextBlock _backgroundHueValue = null!;
    private Wpf.Slider _backgroundSaturationSlider = null!;
    private Wpf.TextBlock _backgroundSaturationValue = null!;
    private Wpf.Slider _backgroundBrightnessSlider = null!;
    private Wpf.TextBlock _backgroundBrightnessValue = null!;
    private Wpf.Button _cleanModeButton = null!;
    private Wpf.Button _standardModeButton = null!;
    private Wpf.Button _darkToneButton = null!;
    private Wpf.Button _originalToneButton = null!;
    private Wpf.Button _qualityHighButton = null!;
    private Wpf.Button _qualityBalancedButton = null!;
    private Wpf.Button _qualityPerformanceButton = null!;
    private Wpf.Button _qualityMinimalButton = null!;
    private Wpf.Button? _editModeButton;
    private Wpf.TextBlock? _moduleEmptyState;

    private string _language = "en";
    private string _backgroundToneMode = ToneDark;
    private string _desktopMode = DesktopModeStandard;
    private string _renderQualityMode = QualityBalanced;
    private string _selectedModuleCategory = HudPanelCatalog.CategoryAll;
    private bool _modulesUnlocked;
    private bool _loadingControls;

    public SettingsWindow(SettingsService settings)
    {
        _settings = settings;
        Title = "Yu Wallpaper Settings";
        Width = 900;
        Height = 800;
        MinWidth = 760;
        MinHeight = 660;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        ResizeMode = ResizeMode.CanResize;
        Background = BackgroundBrush;
        Foreground = TextBrush;
        FontFamily = new System.Windows.Media.FontFamily("Segoe UI");
        SourceInitialized += (_, _) => ApplyDarkTitleBar();
        Closed += (_, _) =>
        {
            _settings.SettingsChanged -= OnSettingsChanged;
            _settings.CommandRequested -= OnCommandRequested;
        };
        _settings.SettingsChanged += OnSettingsChanged;
        _settings.CommandRequested += OnCommandRequested;

        LoadDraftFromSettings();
        RebuildContent();
    }

    private void RebuildContent()
    {
        Title = _language == "zh" ? "宇 壁纸设置" : "Yu Wallpaper Settings";
        _moduleButtons.Clear();
        _moduleCategoryButtons.Clear();
        _loadingControls = true;
        Content = BuildContent();
        LoadControlsFromDraft();
        _loadingControls = false;
        RefreshToneButtons();
        RefreshDesktopModeButtons();
        RefreshQualityButtons();
        RefreshModuleButtons();
        UpdateValueText();
    }

    private UIElement BuildContent()
    {
        var root = new Wpf.Grid { Background = BackgroundBrush };
        root.Resources.Add(typeof(Wpf.CheckBox), CreateCheckBoxStyle());
        root.Resources.Add(typeof(Wpf.Slider), CreateSliderStyle());
        root.Resources.Add(typeof(System.Windows.Controls.Primitives.ScrollBar), CreateScrollBarStyle());
        root.RowDefinitions.Add(new Wpf.RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new Wpf.RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        root.RowDefinitions.Add(new Wpf.RowDefinition { Height = GridLength.Auto });

        var header = BuildHeader();
        Wpf.Grid.SetRow(header, 0);
        root.Children.Add(header);

        var scroll = new Wpf.ScrollViewer
        {
            VerticalScrollBarVisibility = Wpf.ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = Wpf.ScrollBarVisibility.Disabled,
            Padding = new Thickness(22, 0, 22, 0)
        };
        var body = new Wpf.StackPanel { Orientation = Wpf.Orientation.Vertical };
        scroll.Content = body;
        Wpf.Grid.SetRow(scroll, 1);
        root.Children.Add(scroll);

        body.Children.Add(BuildBackgroundSection());
        body.Children.Add(BuildVisualSection());
        body.Children.Add(BuildSamplingSection());
        body.Children.Add(BuildUpdateSection());
        body.Children.Add(BuildPresetLayoutSection());
        body.Children.Add(BuildModuleSection());
        body.Children.Add(BuildSystemSection());
        body.Children.Add(BuildLegalSection());

        var footer = BuildFooter();
        Wpf.Grid.SetRow(footer, 2);
        root.Children.Add(footer);
        return root;
    }

    private UIElement BuildHeader()
    {
        var header = new Wpf.Grid
        {
            Margin = new Thickness(22, 18, 22, 16)
        };
        header.ColumnDefinitions.Add(new Wpf.ColumnDefinition { Width = GridLength.Auto });
        header.ColumnDefinitions.Add(new Wpf.ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var language = CreateButton(_language == "zh" ? "EN" : "中文", true);
        language.MinWidth = 72;
        language.Margin = new Thickness(0, 0, 16, 0);
        language.Click += (_, _) => ToggleLanguage();
        header.Children.Add(language);

        var titleStack = new Wpf.StackPanel();
        titleStack.Children.Add(new Wpf.TextBlock
        {
            Text = T("YU WALLPAPER CONTROL", "宇 壁纸控制台"),
            FontSize = 22,
            FontWeight = FontWeights.SemiBold,
            Foreground = TextBrush
        });
        titleStack.Children.Add(new Wpf.TextBlock
        {
            Text = T("DISPLAY / TELEMETRY / LAYOUT", "显示 / 遥测 / 布局"),
            Margin = new Thickness(0, 4, 0, 0),
            FontSize = 12,
            Foreground = MutedBrush
        });
        Wpf.Grid.SetColumn(titleStack, 1);
        header.Children.Add(titleStack);

        return header;
    }

    private UIElement BuildBackgroundSection()
    {
        var panel = CreateSection(
            T("BACKGROUND SOURCE", "背景源"),
            T("Choose an image and tune its rendered color before it reaches the HUD layer.", "选择底图，并在进入 HUD 层前调整色相、饱和度与明度。"));
        panel.Children.Add(CreatePathRow());
        panel.Children.Add(CreateToneRow());
        panel.Children.Add(CreateSliderRow(T("Hue", "色相"), _backgroundHueSlider = new Wpf.Slider(), _backgroundHueValue = new Wpf.TextBlock(), 0, 360, 5, "DEG"));
        panel.Children.Add(CreateSliderRow(T("Saturation", "饱和度"), _backgroundSaturationSlider = new Wpf.Slider(), _backgroundSaturationValue = new Wpf.TextBlock(), 0, 200, 5, "%"));
        panel.Children.Add(CreateSliderRow(T("Value", "明度"), _backgroundBrightnessSlider = new Wpf.Slider(), _backgroundBrightnessValue = new Wpf.TextBlock(), 10, 140, 5, "%"));
        return WrapSection(panel);
    }

    private UIElement BuildVisualSection()
    {
        var panel = CreateSection(
            T("DISPLAY TREATMENT", "显示质感"),
            T("Control CRT texture, HUD intensity, and expensive visual effects.", "控制像素纹理、HUD 亮度和高开销视觉效果。"));
        panel.Children.Add(CreateQualityPresetRow());
        panel.Children.Add(CreateDesktopModeRow());
        _pixelStripes = new Wpf.CheckBox
        {
            Content = T("Pixel stripe overlay", "像素条纹覆盖层"),
            Foreground = TextBrush,
            Margin = new Thickness(0, 4, 0, 14)
        };
        _pixelStripes.Checked += (_, _) => SaveWallpaperSettings();
        _pixelStripes.Unchecked += (_, _) => SaveWallpaperSettings();
        panel.Children.Add(_pixelStripes);
        panel.Children.Add(CreateVisualOptionGrid());
        panel.Children.Add(CreateSliderRow(T("HUD brightness", "HUD 亮度"), _hudBrightnessSlider = new Wpf.Slider(), _hudBrightnessValue = new Wpf.TextBlock(), 50, 160, 5, "%"));
        return WrapSection(panel);
    }

    private UIElement CreateQualityPresetRow()
    {
        var row = new Wpf.StackPanel
        {
            Orientation = Wpf.Orientation.Horizontal,
            Margin = new Thickness(0, 0, 0, 14)
        };
        row.Children.Add(new Wpf.TextBlock
        {
            Text = T("Quality preset", "画质预设"),
            Width = 150,
            VerticalAlignment = VerticalAlignment.Center,
            Foreground = TextBrush
        });

        _qualityHighButton = CreateQualityButton(T("High", "高质量"), QualityHigh);
        _qualityBalancedButton = CreateQualityButton(T("Balanced", "平衡"), QualityBalanced);
        _qualityPerformanceButton = CreateQualityButton(T("Performance", "性能"), QualityPerformance);
        _qualityMinimalButton = CreateQualityButton(T("Ultra low", "极低"), QualityMinimal);
        row.Children.Add(_qualityHighButton);
        row.Children.Add(_qualityBalancedButton);
        row.Children.Add(_qualityPerformanceButton);
        row.Children.Add(_qualityMinimalButton);
        return row;
    }

    private Wpf.Button CreateQualityButton(string text, string mode)
    {
        var button = CreateButton(text);
        button.MinWidth = 86;
        button.Margin = new Thickness(mode == QualityHigh ? 0 : 10, 0, 0, 0);
        button.Click += (_, _) => ApplyQualityPreset(mode);
        return button;
    }

    private UIElement CreateVisualOptionGrid()
    {
        var grid = new Wpf.Grid
        {
            Margin = new Thickness(0, 0, 0, 14)
        };
        grid.ColumnDefinitions.Add(new Wpf.ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new Wpf.ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var left = new Wpf.StackPanel { Orientation = Wpf.Orientation.Vertical };
        var right = new Wpf.StackPanel { Orientation = Wpf.Orientation.Vertical };
        Wpf.Grid.SetColumn(right, 1);
        grid.Children.Add(left);
        grid.Children.Add(right);

        _hudGlow = CreateVisualCheckBox(T("HUD glow", "HUD 泛光"));
        _chartGlow = CreateVisualCheckBox(T("Chart and analyzer glow", "图表与分析器泛光"));
        _overlayMotion = CreateVisualCheckBox("");
        _backgroundEffects = CreateVisualCheckBox(T("Background image filters", "背景图片滤镜"));
        _albumArt = CreateVisualCheckBox(T("Album cover renderer", "专辑封面渲染"));
        _audioVisualizer = CreateVisualCheckBox(T("Audio analyzer renderer", "音频分析器渲染"));

        left.Children.Add(_hudGlow);
        left.Children.Add(_chartGlow);
        right.Children.Add(_backgroundEffects);
        right.Children.Add(_albumArt);
        right.Children.Add(_audioVisualizer);
        return grid;
    }

    private Wpf.CheckBox CreateVisualCheckBox(string text)
    {
        var box = new Wpf.CheckBox
        {
            Content = text,
            Foreground = TextBrush,
            Margin = new Thickness(0, 0, 18, 8)
        };
        box.Checked += (_, _) => SaveWallpaperSettings();
        box.Unchecked += (_, _) => SaveWallpaperSettings();
        return box;
    }

    private UIElement BuildSamplingSection()
    {
        var panel = CreateSection(
            T("SAMPLING", "采样"),
            T("Adjust data collection cadence.", "调整数据采集频率。"));
        panel.Children.Add(CreateSliderRow(T("System telemetry", "系统遥测"), _samplingSlider = new Wpf.Slider(), _samplingValue = new Wpf.TextBlock(), 250, 5000, 250, "MS"));
        panel.Children.Add(CreateSliderRow(T("Audio analyzer", "音频分析器"), _audioSamplingSlider = new Wpf.Slider(), _audioSamplingValue = new Wpf.TextBlock(), 50, 2000, 50, "MS"));
        panel.Children.Add(CreateSliderRow(T("Frame rate limit", "帧率限制"), _frameRateSlider = new Wpf.Slider(), _frameRateValue = new Wpf.TextBlock(), 15, 60, 5, "FPS"));
        return WrapSection(panel);
    }

    private UIElement BuildUpdateSection()
    {
        var panel = CreateSection(
            T("UPDATES", "更新"),
            T("Check GitHub Releases for Velopack packages.", "从 GitHub Releases 检查 Velopack 更新包。"));

        _checkUpdatesOnStartup = new Wpf.CheckBox
        {
            Content = T("Check for updates on startup", "每次启动时检查更新"),
            Foreground = TextBrush,
            Margin = new Thickness(0, 4, 0, 14)
        };
        _checkUpdatesOnStartup.Checked += (_, _) => SaveWallpaperSettings(statusPrefix: T("UPDATE POLICY SYNCED", "更新策略已同步"));
        _checkUpdatesOnStartup.Unchecked += (_, _) => SaveWallpaperSettings(statusPrefix: T("UPDATE POLICY SYNCED", "更新策略已同步"));
        panel.Children.Add(_checkUpdatesOnStartup);

        var row = new Wpf.Grid();
        row.ColumnDefinitions.Add(new Wpf.ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        row.ColumnDefinitions.Add(new Wpf.ColumnDefinition { Width = GridLength.Auto });

        row.Children.Add(new Wpf.TextBlock
        {
            Text = T(
                "Manual checks are silent when no update is available, and ask before downloading.",
                "手动检查在没有更新时只给出结果；发现更新后会先询问再下载。"),
            Foreground = MutedBrush,
            TextWrapping = TextWrapping.Wrap,
            VerticalAlignment = VerticalAlignment.Center
        });

        var checkNow = CreateButton(T("Check for updates", "检查更新"), true);
        checkNow.Margin = new Thickness(14, 0, 0, 0);
        checkNow.Click += async (_, _) =>
        {
            checkNow.IsEnabled = false;
            _applyStatus.Text = T("CHECKING UPDATES", "正在检查更新");
            try
            {
                await UpdateService.CheckForUpdatesAsync(_settings, userInitiated: true, owner: this);
                _applyStatus.Text = T("UPDATE CHECK FINISHED", "更新检查已完成");
            }
            finally
            {
                checkNow.IsEnabled = true;
            }
        };
        Wpf.Grid.SetColumn(checkNow, 1);
        row.Children.Add(checkNow);

        panel.Children.Add(row);
        return WrapSection(panel);
    }

    private UIElement CreateDesktopModeRow()
    {
        var row = new Wpf.StackPanel
        {
            Orientation = Wpf.Orientation.Horizontal,
            Margin = new Thickness(0, 0, 0, 14)
        };
        row.Children.Add(new Wpf.TextBlock
        {
            Text = T("Desktop mode", "桌面模式"),
            Width = 150,
            VerticalAlignment = VerticalAlignment.Center,
            Foreground = TextBrush
        });

        _cleanModeButton = CreateButton(T("Clean mode", "纯净模式"));
        _cleanModeButton.MinWidth = 100;
        _cleanModeButton.Click += (_, _) =>
        {
            _desktopMode = DesktopModeClean;
            RefreshDesktopModeButtons();
            SaveWallpaperSettings();
        };
        row.Children.Add(_cleanModeButton);

        _standardModeButton = CreateButton(T("Standard mode", "标准模式"));
        _standardModeButton.MinWidth = 108;
        _standardModeButton.Margin = new Thickness(10, 0, 0, 0);
        _standardModeButton.Click += (_, _) =>
        {
            _desktopMode = DesktopModeStandard;
            RefreshDesktopModeButtons();
            SaveWallpaperSettings();
        };
        row.Children.Add(_standardModeButton);
        return row;
    }

    private UIElement BuildPresetLayoutSection()
    {
        var panel = CreateSection(
            T("LAYOUT PRESETS", "预制布局"),
            T("Apply a default module arrangement immediately.", "单击即可应用默认模块布局。"));

        var grid = new Wpf.WrapPanel
        {
            Margin = new Thickness(0, 2, 0, 0)
        };

        grid.Children.Add(CreatePresetLayoutButton(
            LayoutPreset.All,
            T("Show all", "全部显示"),
            T("DEFAULT", "默认布局")));
        grid.Children.Add(CreatePresetLayoutButton(
            LayoutPreset.Left,
            T("Show left side", "显示左侧"),
            T("LEFT DEFAULTS", "左侧默认")));
        grid.Children.Add(CreatePresetLayoutButton(
            LayoutPreset.Right,
            T("Show right side", "显示右侧"),
            T("RIGHT DEFAULTS", "右侧默认")));

        panel.Children.Add(grid);
        return WrapSection(panel);
    }

    private UIElement BuildModuleSection()
    {
        var panel = CreateSection(
            T("MODULES", "模块"),
            T("Unlock edit mode, then add modules from this launcher or edit them on the wallpaper.", "解锁编辑模式后，可从这里添加模块，也可在壁纸上编辑模块。"));

        var actions = new Wpf.StackPanel
        {
            Orientation = Wpf.Orientation.Horizontal,
            Margin = new Thickness(0, 0, 0, 14)
        };
        _editModeButton = CreateButton(_modulesUnlocked ? T("Edit mode active", "编辑模式已启用") : T("Enter edit mode", "进入编辑模式"), true);
        _editModeButton.Click += (_, _) => EnterEditMode();
        actions.Children.Add(_editModeButton);

        var reset = CreateButton(T("Restore default positions", "恢复默认位置"));
        reset.Margin = new Thickness(10, 0, 0, 0);
        reset.Click += (_, _) => RestoreDefaultPositions();
        actions.Children.Add(reset);
        panel.Children.Add(actions);

        var categories = new Wpf.WrapPanel
        {
            Margin = new Thickness(0)
        };
        foreach (var category in HudPanelCatalog.Categories)
        {
            var button = CreateModuleCategoryButton(category);
            _moduleCategoryButtons[category.Id] = button;
            categories.Children.Add(button);
        }

        panel.Children.Add(new Wpf.Border
        {
            Margin = new Thickness(0, 0, 0, 14),
            Padding = new Thickness(4),
            Background = MakeBrush("#0b0c0b"),
            BorderBrush = StrokeBrush,
            BorderThickness = new Thickness(1),
            Child = categories
        });

        var grid = new Wpf.WrapPanel
        {
            Margin = new Thickness(0, 2, 0, 0)
        };

        foreach (var definition in HudPanelCatalog.Panels)
        {
            var button = CreateModuleButton(definition);
            _moduleButtons[definition.Id] = button;
            grid.Children.Add(button);
        }

        panel.Children.Add(grid);
        _moduleEmptyState = new Wpf.TextBlock
        {
            Margin = new Thickness(2, 4, 0, 0),
            Foreground = MutedBrush,
            FontSize = 12,
            TextWrapping = TextWrapping.Wrap
        };
        panel.Children.Add(_moduleEmptyState);
        return WrapSection(panel);
    }

    private UIElement BuildSystemSection()
    {
        var panel = CreateSection(
            T("SYSTEM", "系统"),
            T("Startup and process priority.", "开机启动与进程优先级。"));
        _startup = new Wpf.CheckBox
        {
            Content = T("Start with Windows", "开机自启"),
            Foreground = TextBrush,
            Margin = new Thickness(0, 4, 0, 10)
        };
        panel.Children.Add(_startup);

        _highPriority = new Wpf.CheckBox
        {
            Content = T("Run process at high priority", "以高优先级运行"),
            Foreground = TextBrush
        };
        panel.Children.Add(_highPriority);

        var confirm = CreateButton(T("Confirm startup settings", "确认启动设置"), true);
        confirm.Margin = new Thickness(0, 14, 0, 0);
        confirm.Click += (_, _) => ConfirmSystemSettings();
        panel.Children.Add(confirm);
        return WrapSection(panel);
    }

    private UIElement BuildLegalSection()
    {
        var panel = CreateSection(
            T("TERMS OF USE", "使用条款"),
            T("Review the non-commercial use restriction and warranty terms.", "查看非商业使用限制与无担保条款。"));

        var row = new Wpf.Grid();
        row.ColumnDefinitions.Add(new Wpf.ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        row.ColumnDefinitions.Add(new Wpf.ColumnDefinition { Width = GridLength.Auto });

        row.Children.Add(new Wpf.TextBlock
        {
            Text = T("Commercial profit use is prohibited unless prior written permission is granted.", "未经事先书面许可，禁止将本应用用于商业盈利。"),
            Foreground = TextBrush,
            TextWrapping = TextWrapping.Wrap,
            VerticalAlignment = VerticalAlignment.Center
        });

        var open = CreateButton(T("View terms", "查看条款"), true);
        open.Margin = new Thickness(14, 0, 0, 0);
        open.Click += (_, _) => ShowTermsWindow();
        Wpf.Grid.SetColumn(open, 1);
        row.Children.Add(open);

        panel.Children.Add(row);
        return WrapSection(panel);
    }

    private UIElement BuildFooter()
    {
        var footer = new Wpf.Grid
        {
            Margin = new Thickness(22, 16, 22, 20)
        };
        footer.ColumnDefinitions.Add(new Wpf.ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        footer.ColumnDefinitions.Add(new Wpf.ColumnDefinition { Width = GridLength.Auto });

        _applyStatus = new Wpf.TextBlock
        {
            VerticalAlignment = VerticalAlignment.Center,
            Foreground = MutedBrush
        };
        footer.Children.Add(_applyStatus);

        var buttons = new Wpf.StackPanel
        {
            Orientation = Wpf.Orientation.Horizontal,
            HorizontalAlignment = System.Windows.HorizontalAlignment.Right
        };
        Wpf.Grid.SetColumn(buttons, 1);
        footer.Children.Add(buttons);

        var clearBackground = CreateButton(T("Clear background", "清除背景"));
        clearBackground.Click += (_, _) =>
        {
            _backgroundPath.Text = "";
            SaveWallpaperSettings();
        };
        buttons.Children.Add(clearBackground);
        return footer;
    }

    private UIElement CreatePathRow()
    {
        var row = new Wpf.Grid { Margin = new Thickness(0, 0, 0, 14) };
        row.ColumnDefinitions.Add(new Wpf.ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        row.ColumnDefinitions.Add(new Wpf.ColumnDefinition { Width = GridLength.Auto });

        _backgroundPath = new Wpf.TextBox
        {
            Background = SurfaceSoftBrush,
            Foreground = TextBrush,
            BorderBrush = StrokeBrush,
            Padding = new Thickness(8, 5, 8, 5)
        };
        _backgroundPath.LostFocus += (_, _) => SaveWallpaperSettings();
        row.Children.Add(_backgroundPath);

        var browse = CreateButton(T("Browse...", "浏览..."));
        browse.Margin = new Thickness(10, 0, 0, 0);
        browse.Click += (_, _) => BrowseBackground();
        Wpf.Grid.SetColumn(browse, 1);
        row.Children.Add(browse);
        return row;
    }

    private UIElement CreateToneRow()
    {
        var row = new Wpf.StackPanel
        {
            Orientation = Wpf.Orientation.Horizontal,
            Margin = new Thickness(0, 0, 0, 14)
        };
        row.Children.Add(new Wpf.TextBlock
        {
            Text = T("Image tone", "图片风格"),
            Width = 150,
            VerticalAlignment = VerticalAlignment.Center,
            Foreground = TextBrush
        });

        _darkToneButton = CreateButton(T("Dark tone", "暗调"));
        _darkToneButton.MinWidth = 92;
        _darkToneButton.Click += (_, _) =>
        {
            _backgroundToneMode = ToneDark;
            RefreshToneButtons();
            SaveWallpaperSettings();
        };
        row.Children.Add(_darkToneButton);

        _originalToneButton = CreateButton(T("Original", "原图"));
        _originalToneButton.MinWidth = 92;
        _originalToneButton.Margin = new Thickness(10, 0, 0, 0);
        _originalToneButton.Click += (_, _) =>
        {
            if (_backgroundToneMode != ToneOriginal &&
                Math.Abs(_backgroundSaturationSlider.Value - 28) < 0.01 &&
                Math.Abs(_backgroundBrightnessSlider.Value - 50) < 0.01)
            {
                _backgroundSaturationSlider.Value = 100;
                _backgroundBrightnessSlider.Value = 100;
            }

            _backgroundToneMode = ToneOriginal;
            RefreshToneButtons();
            SaveWallpaperSettings();
        };
        row.Children.Add(_originalToneButton);
        return row;
    }

    private Wpf.Button CreateModuleButton(HudPanelDefinition definition)
    {
        var button = new Wpf.Button
        {
            Tag = definition.Id,
            Width = 198,
            Height = 112,
            Padding = new Thickness(10),
            Margin = new Thickness(0, 0, 12, 12),
            Background = SurfaceSoftBrush,
            BorderBrush = StrokeBrush,
            BorderThickness = new Thickness(1),
            Foreground = TextBrush,
            HorizontalContentAlignment = System.Windows.HorizontalAlignment.Stretch,
            VerticalContentAlignment = VerticalAlignment.Stretch
        };
        button.Click += (_, _) => ActivateModuleButton(definition.Id);
        return button;
    }

    private Wpf.Button CreateModuleCategoryButton(HudPanelCategoryDefinition category)
    {
        var button = new Wpf.Button
        {
            Tag = category.Id,
            Width = 148,
            Height = 42,
            Padding = new Thickness(7, 5, 7, 5),
            Margin = new Thickness(0, 0, 4, 0),
            Background = SurfaceSoftBrush,
            BorderBrush = StrokeBrush,
            BorderThickness = new Thickness(1),
            Foreground = TextBrush,
            HorizontalContentAlignment = System.Windows.HorizontalAlignment.Stretch,
            VerticalContentAlignment = VerticalAlignment.Stretch
        };
        button.Click += (_, _) =>
        {
            _selectedModuleCategory = category.Id;
            _moduleClickStage.Clear();
            RefreshModuleButtons();
        };
        return button;
    }

    private Wpf.Button CreatePresetLayoutButton(LayoutPreset preset, string label, string status)
    {
        var button = new Wpf.Button
        {
            Tag = preset,
            Width = 198,
            Height = 112,
            Padding = new Thickness(10),
            Margin = new Thickness(0, 0, 12, 12),
            Background = SurfaceSoftBrush,
            BorderBrush = StrokeBrush,
            BorderThickness = new Thickness(1),
            Foreground = TextBrush,
            HorizontalContentAlignment = System.Windows.HorizontalAlignment.Stretch,
            VerticalContentAlignment = VerticalAlignment.Stretch
        };

        var stack = new Wpf.StackPanel();
        stack.Children.Add(CreatePresetLayoutThumbnail(preset));
        stack.Children.Add(new Wpf.TextBlock
        {
            Text = _language == "zh" ? label : label.ToUpperInvariant(),
            Margin = new Thickness(0, 9, 0, 0),
            Foreground = TextBrush,
            FontWeight = FontWeights.SemiBold,
            TextTrimming = TextTrimming.CharacterEllipsis
        });
        stack.Children.Add(new Wpf.TextBlock
        {
            Text = _language == "zh" ? status : status.ToUpperInvariant(),
            Margin = new Thickness(0, 3, 0, 0),
            Foreground = MutedBrush,
            FontSize = 11
        });
        button.Content = stack;
        button.Click += (_, _) => ApplyLayoutPreset(preset);
        return button;
    }

    private UIElement CreatePresetLayoutThumbnail(LayoutPreset preset)
    {
        var border = new Wpf.Border
        {
            Height = 50,
            Background = MakeBrush("#0b0c0b"),
            BorderBrush = MakeBrush("#2c2e28"),
            BorderThickness = new Thickness(1)
        };
        var canvas = new Wpf.Canvas
        {
            Width = 176,
            Height = 50,
            ClipToBounds = true
        };
        border.Child = canvas;

        void AddRect(double left, double top, double width, double height, MediaBrush brush, double opacity = 0.72)
        {
            var rect = new System.Windows.Shapes.Rectangle
            {
                Width = width,
                Height = height,
                Fill = brush,
                Opacity = opacity
            };
            Wpf.Canvas.SetLeft(rect, left);
            Wpf.Canvas.SetTop(rect, top);
            canvas.Children.Add(rect);
        }

        AddRect(8, 7, 160, 36, MakeBrush("#171915"), 1);
        AddRect(84, 8, 1, 34, MakeBrush("#303229"), 0.9);

        var leftOpacity = preset is LayoutPreset.All or LayoutPreset.Left ? 0.9 : 0.22;
        var rightOpacity = preset is LayoutPreset.All or LayoutPreset.Right ? 0.9 : 0.22;
        var leftBrush = preset == LayoutPreset.Left ? AccentBrush : TextBrush;
        var rightBrush = preset == LayoutPreset.Right ? AccentBrush : TextBrush;

        AddRect(18, 13, 34, 5, leftBrush, leftOpacity);
        AddRect(18, 22, 44, 5, leftBrush, leftOpacity);
        AddRect(18, 31, 52, 5, leftBrush, leftOpacity);
        AddRect(98, 12, 46, 5, rightBrush, rightOpacity);
        AddRect(108, 21, 42, 5, rightBrush, rightOpacity);
        AddRect(94, 30, 56, 5, rightBrush, rightOpacity);

        if (preset == LayoutPreset.All)
        {
            AddRect(78, 22, 20, 5, AccentBrush, 0.82);
        }

        return border;
    }

    private void RefreshModuleCategoryButtons()
    {
        foreach (var category in HudPanelCatalog.Categories)
        {
            if (!_moduleCategoryButtons.TryGetValue(category.Id, out var button))
            {
                continue;
            }

            var active = string.Equals(_selectedModuleCategory, category.Id, StringComparison.OrdinalIgnoreCase);
            var count = category.Id == HudPanelCatalog.CategoryAll
                ? HudPanelCatalog.Panels.Count
                : HudPanelCatalog.Panels.Count(panel => string.Equals(panel.Group, category.Id, StringComparison.OrdinalIgnoreCase));

            button.Background = active ? AccentBrush : MakeBrush("#10110f");
            button.BorderBrush = active ? AccentBrush : MakeBrush("#272920");
            button.Foreground = active ? MediaBrushes.Black : TextBrush;

            var label = category.DisplayLabel(_language);
            if (_language != "zh")
            {
                label = label.ToUpperInvariant();
            }

            var status = category.Id == HudPanelCatalog.CategoryAll
                ? T("ALL", "全部")
                : category.DisplayDescription(_language);
            if (_language != "zh")
            {
                status = status.ToUpperInvariant();
            }

            var content = new Wpf.Grid();
            content.ColumnDefinitions.Add(new Wpf.ColumnDefinition { Width = new GridLength(28) });
            content.ColumnDefinitions.Add(new Wpf.ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            var icon = CreateModuleCategoryGlyph(category.Id, active);
            if (icon is FrameworkElement iconElement)
            {
                iconElement.VerticalAlignment = VerticalAlignment.Center;
            }
            content.Children.Add(icon);

            var copy = new Wpf.StackPanel
            {
                Orientation = Wpf.Orientation.Vertical,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(2, 0, 0, 0)
            };
            Wpf.Grid.SetColumn(copy, 1);
            content.Children.Add(copy);

            copy.Children.Add(new Wpf.TextBlock
            {
                Text = label,
                Foreground = active ? MediaBrushes.Black : TextBrush,
                FontSize = 11.5,
                FontWeight = FontWeights.SemiBold,
                TextTrimming = TextTrimming.CharacterEllipsis,
                LineHeight = 13
            });
            copy.Children.Add(new Wpf.TextBlock
            {
                Text = $"{status} / {count}",
                Foreground = active ? MediaBrushes.Black : MutedBrush,
                FontSize = 9.5,
                TextTrimming = TextTrimming.CharacterEllipsis,
                LineHeight = 11
            });
            button.Content = content;
        }
    }

    private void RefreshModuleButtons()
    {
        RefreshModuleCategoryButtons();
        var visibleCount = 0;

        foreach (var definition in HudPanelCatalog.Panels)
        {
            if (!_moduleButtons.TryGetValue(definition.Id, out var button))
            {
                continue;
            }

            var visible = IsModuleInSelectedCategory(definition);
            button.Visibility = visible ? Visibility.Visible : Visibility.Collapsed;
            if (visible)
            {
                visibleCount++;
            }

            var staged = _moduleClickStage.TryGetValue(definition.Id, out var stage) && stage > 0;

            button.IsEnabled = true;
            button.Background = staged ? AccentBrush : _modulesUnlocked ? SurfaceSoftBrush : MakeBrush("#20211e");
            button.BorderBrush = staged ? AccentBrush : _modulesUnlocked ? StrokeBrush : MakeBrush("#3c3d37");
            button.Foreground = staged ? MediaBrushes.Black : _modulesUnlocked ? TextBrush : MutedBrush;
            var label = definition.DisplayLabel(_language);
            if (_language != "zh")
            {
                label = label.ToUpperInvariant();
            }

            var stack = new Wpf.StackPanel();
            stack.Children.Add(staged ? CreateAddGlyph() : CreateModuleThumbnail(definition.Id, false));
            stack.Children.Add(new Wpf.TextBlock
            {
                Text = staged ? T("ADD", "添加") : label,
                Margin = new Thickness(0, 9, 0, 0),
                Foreground = staged ? MediaBrushes.Black : _modulesUnlocked ? TextBrush : MutedBrush,
                FontWeight = FontWeights.SemiBold,
                TextTrimming = TextTrimming.CharacterEllipsis
            });
            stack.Children.Add(new Wpf.TextBlock
            {
                Text = !_modulesUnlocked
                    ? T("LOCKED", "已锁定")
                    : staged
                        ? T("CLICK AGAIN", "再次点击")
                        : T("READY", "可添加"),
                Margin = new Thickness(0, 3, 0, 0),
                Foreground = staged ? MediaBrushes.Black : MutedBrush,
                FontSize = 11
            });
            button.Content = stack;
        }

        if (_moduleEmptyState is not null)
        {
            _moduleEmptyState.Visibility = visibleCount == 0 ? Visibility.Visible : Visibility.Collapsed;
            _moduleEmptyState.Text = _selectedModuleCategory == HudPanelCatalog.CategoryOnline
                ? T("No online modules are available yet. This category is reserved for future network-backed blocks.", "暂时还没有需联网的板块。该分类已预留给之后的天气、日历、RSS 等联网模块。")
                : T("No modules in this category.", "该分类下暂无板块。");
        }

        if (_editModeButton is not null)
        {
            _editModeButton.Content = _modulesUnlocked
                ? T("Edit mode active", "编辑模式已启用")
                : T("Enter edit mode", "进入编辑模式");
        }
    }

    private bool IsModuleInSelectedCategory(HudPanelDefinition definition)
    {
        return _selectedModuleCategory == HudPanelCatalog.CategoryAll ||
            string.Equals(definition.Group, _selectedModuleCategory, StringComparison.OrdinalIgnoreCase);
    }

    private UIElement CreateModuleCategoryGlyph(string categoryId, bool active)
    {
        var primary = active ? MediaBrushes.Black : TextBrush;
        var secondary = active ? MediaBrushes.Black : MutedBrush;
        var accent = active ? MediaBrushes.Black : AccentBrush;
        var border = new Wpf.Border
        {
            Width = 22,
            Height = 22,
            Background = active ? MakeBrush("#f1b800") : MakeBrush("#171915"),
            BorderBrush = active ? MediaBrushes.Black : MakeBrush("#33362d"),
            BorderThickness = new Thickness(1)
        };
        var canvas = new Wpf.Canvas
        {
            Width = 20,
            Height = 20,
            ClipToBounds = true
        };
        border.Child = canvas;

        void AddRect(double left, double top, double width, double height, MediaBrush? brush = null, double opacity = 0.72)
        {
            var rect = new System.Windows.Shapes.Rectangle
            {
                Width = width,
                Height = height,
                Fill = brush ?? primary,
                Opacity = active ? Math.Min(0.92, opacity + 0.08) : opacity
            };
            Wpf.Canvas.SetLeft(rect, left);
            Wpf.Canvas.SetTop(rect, top);
            canvas.Children.Add(rect);
        }

        void AddLine(double x1, double y1, double x2, double y2, MediaBrush? brush = null, double thickness = 1.7, double opacity = 0.72)
        {
            canvas.Children.Add(new System.Windows.Shapes.Line
            {
                X1 = x1,
                Y1 = y1,
                X2 = x2,
                Y2 = y2,
                Stroke = brush ?? primary,
                StrokeThickness = thickness,
                Opacity = active ? Math.Min(0.92, opacity + 0.08) : opacity,
                StrokeStartLineCap = PenLineCap.Square,
                StrokeEndLineCap = PenLineCap.Square
            });
        }

        void AddNode(double centerX, double centerY, MediaBrush? brush = null)
        {
            AddRect(centerX - 2, centerY - 2, 4, 4, brush ?? primary, 0.84);
        }

        switch (categoryId)
        {
            case HudPanelCatalog.CategoryTelemetry:
                AddRect(3, 13, 3, 4, secondary, 0.58);
                AddRect(8, 9, 3, 8, accent, 0.84);
                AddRect(13, 5, 3, 12, primary, 0.72);
                break;
            case HudPanelCatalog.CategoryCustom:
                AddRect(4, 4, 9, 12, primary, 0.16);
                AddLine(7, 8, 14, 8, primary, 1.4, 0.7);
                AddLine(7, 12, 12, 12, secondary, 1.4, 0.58);
                AddLine(14, 15, 18, 11, accent, 1.9, 0.84);
                break;
            case HudPanelCatalog.CategoryDecorative:
                AddLine(4, 15, 9, 5, accent, 1.8, 0.84);
                AddLine(9, 5, 14, 15, accent, 1.8, 0.84);
                AddRect(15, 6, 3, 3, primary, 0.68);
                AddRect(15, 12, 3, 3, secondary, 0.52);
                break;
            case HudPanelCatalog.CategoryOnline:
                AddLine(4, 10, 10, 5, secondary, 1.4, 0.58);
                AddLine(4, 10, 10, 15, secondary, 1.4, 0.58);
                AddLine(10, 5, 16, 10, secondary, 1.4, 0.58);
                AddLine(10, 15, 16, 10, secondary, 1.4, 0.58);
                AddNode(4, 10, accent);
                AddNode(10, 5);
                AddNode(10, 15);
                AddNode(16, 10, accent);
                break;
            default:
                AddRect(4, 4, 5, 5, primary, 0.72);
                AddRect(11, 4, 5, 5, secondary, 0.58);
                AddRect(4, 11, 5, 5, accent, 0.78);
                AddRect(11, 11, 5, 5, primary, 0.62);
                break;
        }

        return border;
    }

    private UIElement CreateModuleThumbnail(string id, bool staged)
    {
        var primary = staged ? MediaBrushes.Black : TextBrush;
        var secondary = staged ? MediaBrushes.Black : MutedBrush;
        var accent = staged ? MediaBrushes.Black : AccentBrush;
        var border = new Wpf.Border
        {
            Height = 50,
            Background = staged ? MakeBrush("#d9aa00") : MakeBrush("#0b0c0b"),
            BorderBrush = staged ? MediaBrushes.Black : MakeBrush("#2c2e28"),
            BorderThickness = new Thickness(1)
        };
        var canvas = new Wpf.Canvas
        {
            Width = 176,
            Height = 50,
            ClipToBounds = true
        };
        border.Child = canvas;

        void AddRect(double left, double top, double width, double height, MediaBrush? brush = null, double opacity = 0.72)
        {
            var rect = new System.Windows.Shapes.Rectangle
            {
                Width = width,
                Height = height,
                Fill = brush ?? primary,
                Opacity = staged ? Math.Min(0.9, opacity + 0.12) : opacity
            };
            Wpf.Canvas.SetLeft(rect, left);
            Wpf.Canvas.SetTop(rect, top);
            canvas.Children.Add(rect);
        }

        void AddLine(double x1, double y1, double x2, double y2, MediaBrush? brush = null, double thickness = 2, double opacity = 0.72)
        {
            canvas.Children.Add(new System.Windows.Shapes.Line
            {
                X1 = x1,
                Y1 = y1,
                X2 = x2,
                Y2 = y2,
                Stroke = brush ?? primary,
                StrokeThickness = thickness,
                Opacity = staged ? Math.Min(0.9, opacity + 0.12) : opacity,
                StrokeStartLineCap = PenLineCap.Square,
                StrokeEndLineCap = PenLineCap.Square
            });
        }

        void AddEllipse(double left, double top, double width, double height, MediaBrush? stroke = null, MediaBrush? fill = null, double thickness = 2, double opacity = 0.72)
        {
            var ellipse = new System.Windows.Shapes.Ellipse
            {
                Width = width,
                Height = height,
                Stroke = stroke ?? primary,
                StrokeThickness = thickness,
                Fill = fill ?? MediaBrushes.Transparent,
                Opacity = staged ? Math.Min(0.9, opacity + 0.12) : opacity
            };
            Wpf.Canvas.SetLeft(ellipse, left);
            Wpf.Canvas.SetTop(ellipse, top);
            canvas.Children.Add(ellipse);
        }

        void AddPolygon(MediaBrush brush, params System.Windows.Point[] points)
        {
            canvas.Children.Add(new System.Windows.Shapes.Polygon
            {
                Points = new PointCollection(points),
                Fill = brush,
                Opacity = staged ? 0.86 : 0.74
            });
        }

        void AddNode(double centerX, double centerY, MediaBrush? brush = null)
        {
            AddEllipse(centerX - 4, centerY - 4, 8, 8, brush ?? primary, brush ?? primary, 1, 0.82);
        }

        switch (id)
        {
            case "time":
                AddEllipse(16, 10, 30, 30, primary, null, 2, 0.84);
                AddLine(31, 25, 31, 15, accent, 2, 0.9);
                AddLine(31, 25, 40, 29, primary, 2, 0.82);
                AddRect(68, 13, 72, 4, primary, 0.64);
                AddRect(68, 24, 50, 4, secondary, 0.58);
                AddRect(68, 35, 84, 4, secondary, 0.46);
                break;
            case "media":
                AddPolygon(accent, new System.Windows.Point(20, 12), new System.Windows.Point(20, 38), new System.Windows.Point(44, 25));
                for (var index = 0; index < 7; index++)
                {
                    var height = 8 + index % 4 * 5;
                    AddRect(70 + index * 12, 38 - height, 6, height, index % 2 == 0 ? primary : secondary, 0.7);
                }
                break;
            case "cpu-summary":
                AddRect(22, 11, 42, 28, primary, 0.16);
                AddRect(28, 17, 30, 16, primary, 0.78);
                for (var pin = 0; pin < 5; pin++)
                {
                    AddLine(18, 15 + pin * 5, 22, 15 + pin * 5, secondary, 1.5, 0.66);
                    AddLine(64, 15 + pin * 5, 68, 15 + pin * 5, secondary, 1.5, 0.66);
                }
                AddRect(92, 14, 52, 4, accent, 0.82);
                AddRect(92, 25, 70, 4, primary, 0.58);
                AddRect(92, 36, 38, 4, secondary, 0.48);
                break;
            case "cpu-cores":
                for (var row = 0; row < 3; row++)
                {
                    for (var col = 0; col < 5; col++)
                    {
                        AddRect(15 + col * 30, 9 + row * 12, 18, 6, row == col % 3 ? accent : primary, 0.72);
                    }
                }
                break;
            case "memory":
                for (var row = 0; row < 3; row++)
                {
                    AddRect(18, 10 + row * 11, 112, 6, primary, 0.22);
                    AddRect(18, 10 + row * 11, 42 + row * 18, 6, row == 1 ? accent : primary, 0.76);
                    AddRect(138, 10 + row * 11, 12, 6, secondary, 0.5);
                }
                break;
            case "gpu":
                AddRect(14, 12, 54, 26, primary, 0.16);
                AddEllipse(27, 14, 22, 22, primary, null, 2, 0.82);
                AddLine(38, 25, 38, 14, accent, 2, 0.86);
                AddLine(38, 25, 49, 31, primary, 2, 0.7);
                AddLine(38, 25, 28, 31, primary, 2, 0.7);
                AddRect(88, 15, 66, 5, primary, 0.62);
                AddRect(88, 29, 44, 5, secondary, 0.56);
                break;
            case "network":
                AddLine(34, 25, 74, 13, secondary, 2, 0.56);
                AddLine(34, 25, 76, 37, secondary, 2, 0.56);
                AddLine(76, 13, 120, 25, secondary, 2, 0.56);
                AddLine(76, 37, 120, 25, secondary, 2, 0.56);
                AddNode(34, 25, accent);
                AddNode(76, 13);
                AddNode(76, 37);
                AddNode(120, 25);
                AddRect(138, 16, 22, 3, primary, 0.58);
                AddRect(138, 30, 30, 3, secondary, 0.52);
                break;
            case "storage-array":
                for (var row = 0; row < 3; row++)
                {
                    AddRect(18, 10 + row * 12, 104, 6, primary, 0.18);
                    AddRect(18, 10 + row * 12, 44 + row * 18, 6, row == 0 ? accent : primary, 0.74);
                    AddRect(134, 10 + row * 12, 22, 6, secondary, 0.52);
                }
                break;
            case "thermal-bus":
                AddLine(24, 38, 58, 12, secondary, 2, 0.48);
                AddRect(22, 16, 10, 24, accent, 0.78);
                AddRect(50, 18, 10, 22, primary, 0.64);
                AddRect(84, 13, 54, 4, primary, 0.62);
                AddRect(84, 25, 70, 4, secondary, 0.48);
                AddRect(84, 37, 42, 4, secondary, 0.44);
                break;
            case "process-watch":
                for (var row = 0; row < 4; row++)
                {
                    AddRect(18, 11 + row * 9, 42, 4, row == 0 ? accent : primary, 0.68);
                    AddRect(70, 11 + row * 9, 72 - row * 10, 4, primary, 0.18);
                    AddRect(70, 11 + row * 9, 28 + row * 8, 4, secondary, 0.58);
                }
                break;
            case "weather":
                AddRect(18, 12, 32, 32, primary, 0.14);
                AddEllipse(24, 18, 20, 20, accent, accent, 1, 0.82);
                AddRect(40, 25, 22, 8, primary, 0.82);
                AddRect(66, 13, 62, 5, primary, 0.64);
                AddRect(66, 25, 82, 5, secondary, 0.52);
                AddRect(66, 37, 48, 4, secondary, 0.46);
                break;
            case "sunset":
                AddLine(18, 34, 80, 34, primary, 2, 0.62);
                AddEllipse(35, 18, 28, 28, accent, null, 2, 0.86);
                AddRect(18, 34, 62, 10, MakeBrush("#0b0c0b"), 1);
                AddLine(94, 18, 158, 18, primary, 2, 0.18);
                AddLine(94, 18, 126, 18, accent, 3, 0.82);
                AddRect(94, 31, 52, 4, secondary, 0.52);
                break;
            case "solar-cycle":
                AddLine(18, 36, 158, 36, primary, 2, 0.32);
                AddEllipse(70, 13, 22, 22, accent, accent, 1, 0.72);
                AddLine(26, 34, 70, 17, secondary, 2, 0.46);
                AddLine(92, 17, 146, 34, secondary, 2, 0.46);
                AddRect(30, 43, 48, 4, primary, 0.52);
                AddRect(96, 43, 42, 4, secondary, 0.46);
                break;
            case "moon-phase":
                AddEllipse(18, 10, 30, 30, primary, null, 2, 0.72);
                AddEllipse(54, 10, 30, 30, secondary, null, 2, 0.5);
                AddEllipse(90, 10, 30, 30, accent, accent, 1, 0.72);
                AddRect(128, 14, 34, 4, primary, 0.62);
                AddRect(128, 27, 24, 4, secondary, 0.5);
                break;
            case "air-quality":
                AddRect(20, 14, 38, 22, accent, 0.72);
                AddRect(72, 12, 76, 5, primary, 0.62);
                AddRect(72, 24, 54, 5, secondary, 0.5);
                AddRect(72, 36, 66, 5, secondary, 0.44);
                break;
            case "terminal":
                AddLine(18, 15, 30, 25, accent, 2, 0.88);
                AddLine(18, 35, 30, 25, accent, 2, 0.88);
                AddRect(42, 15, 62, 4, primary, 0.68);
                AddRect(42, 27, 86, 4, secondary, 0.52);
                AddRect(138, 27, 16, 4, accent, 0.82);
                break;
            case "status":
                AddRect(20, 14, 28, 22, primary, 0.16);
                AddRect(84, 14, 28, 22, primary, 0.16);
                AddLine(48, 25, 84, 25, accent, 2, 0.82);
                AddRect(26, 21, 16, 8, primary, 0.72);
                AddRect(90, 21, 16, 8, primary, 0.72);
                AddRect(126, 16, 34, 4, secondary, 0.48);
                AddRect(126, 29, 22, 4, secondary, 0.48);
                break;
            case "signal-log":
                for (var row = 0; row < 4; row++)
                {
                    AddRect(18, 12 + row * 9, 26, 3, accent, row == 0 ? 0.82 : 0.5);
                    AddRect(54, 12 + row * 9, 90 - row * 8, 3, row % 2 == 0 ? primary : secondary, 0.55);
                }
                break;
            case "particle-model":
                AddLine(24, 25, 72, 13, secondary, 1.5, 0.42);
                AddLine(24, 25, 72, 37, secondary, 1.5, 0.42);
                AddLine(72, 13, 148, 25, primary, 1.5, 0.56);
                AddLine(72, 37, 148, 25, primary, 1.5, 0.56);
                AddNode(24, 25, accent);
                AddNode(48, 20, primary);
                AddNode(48, 30, primary);
                AddNode(72, 13, secondary);
                AddNode(72, 37, secondary);
                AddNode(96, 25, primary);
                AddNode(120, 21, primary);
                AddNode(120, 29, primary);
                AddNode(148, 25, accent);
                AddRect(32, 44, 86, 3, primary, 0.22);
                AddRect(32, 44, 48, 3, accent, 0.68);
                break;
            case "particle-icon":
                for (var row = 0; row < 5; row++)
                {
                    for (var column = 0; column < 5; column++)
                    {
                        if ((row == 0 && column is 0 or 4) ||
                            (row == 1 && column is 1 or 3) ||
                            (row >= 2 && column == 2))
                        {
                            AddNode(24 + column * 12, 10 + row * 8, row == 0 ? accent : primary);
                        }
                    }
                }
                AddLine(92, 13, 146, 13, primary, 1.4, 0.4);
                AddLine(92, 37, 146, 37, secondary, 1.4, 0.36);
                AddRect(92, 21, 54, 4, primary, 0.58);
                AddRect(92, 29, 36, 4, accent, 0.72);
                break;
            case "note":
                AddRect(28, 9, 46, 32, primary, 0.16);
                AddPolygon(accent, new System.Windows.Point(62, 9), new System.Windows.Point(74, 9), new System.Windows.Point(74, 21));
                AddRect(39, 18, 74, 4, primary, 0.64);
                AddRect(39, 29, 92, 4, secondary, 0.5);
                AddRect(39, 38, 56, 3, secondary, 0.42);
                break;
            case "countdown":
                AddLine(30, 10, 64, 10, primary, 2, 0.74);
                AddLine(30, 40, 64, 40, primary, 2, 0.74);
                AddLine(34, 12, 60, 38, secondary, 2, 0.56);
                AddLine(60, 12, 34, 38, secondary, 2, 0.56);
                AddRect(88, 17, 68, 6, primary, 0.2);
                AddRect(88, 17, 42, 6, accent, 0.82);
                AddRect(88, 31, 46, 4, secondary, 0.5);
                break;
            default:
                AddRect(20, 13, 82, 5, primary, 0.68);
                AddRect(20, 27, 54, 5, secondary, 0.52);
                AddRect(118, 13, 22, 19, accent, 0.74);
                break;
        }

        return border;
    }

    private static UIElement CreateAddGlyph()
    {
        var border = new Wpf.Border
        {
            Height = 50,
            Background = MakeBrush("#ffc300"),
            BorderBrush = MediaBrushes.Black,
            BorderThickness = new Thickness(1)
        };
        var grid = new Wpf.Grid();
        border.Child = grid;

        var horizontal = new System.Windows.Shapes.Rectangle
        {
            Width = 42,
            Height = 6,
            Fill = MediaBrushes.Black,
            HorizontalAlignment = System.Windows.HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        };
        var vertical = new System.Windows.Shapes.Rectangle
        {
            Width = 6,
            Height = 42,
            Fill = MediaBrushes.Black,
            HorizontalAlignment = System.Windows.HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        };
        grid.Children.Add(horizontal);
        grid.Children.Add(vertical);
        return border;
    }

    private Wpf.StackPanel CreateSection(string title, string subtitle)
    {
        var stack = new Wpf.StackPanel();
        stack.Children.Add(new Wpf.TextBlock
        {
            Text = title,
            Foreground = TextBrush,
            FontSize = 15,
            FontWeight = FontWeights.SemiBold
        });
        stack.Children.Add(new Wpf.TextBlock
        {
            Text = subtitle,
            Foreground = MutedBrush,
            Margin = new Thickness(0, 3, 0, 14),
            FontSize = 12,
            TextWrapping = TextWrapping.Wrap
        });
        return stack;
    }

    private UIElement WrapSection(UIElement child)
    {
        return new Wpf.Border
        {
            Margin = new Thickness(0, 0, 0, 14),
            Padding = new Thickness(18, 16, 18, 16),
            Background = SurfaceBrush,
            BorderBrush = StrokeBrush,
            BorderThickness = new Thickness(1),
            Child = child
        };
    }

    private Wpf.Grid CreateSliderRow(string label, Wpf.Slider slider, Wpf.TextBlock value, double minimum, double maximum, double tickFrequency, string suffix)
    {
        var row = new Wpf.Grid { Margin = new Thickness(0, 0, 0, 10) };
        row.ColumnDefinitions.Add(new Wpf.ColumnDefinition { Width = new GridLength(150) });
        row.ColumnDefinitions.Add(new Wpf.ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        row.ColumnDefinitions.Add(new Wpf.ColumnDefinition { Width = new GridLength(82) });

        row.Children.Add(new Wpf.TextBlock
        {
            Text = label,
            VerticalAlignment = VerticalAlignment.Center,
            Foreground = TextBrush
        });

        slider.Minimum = minimum;
        slider.Maximum = maximum;
        slider.TickFrequency = tickFrequency;
        slider.IsSnapToTickEnabled = true;
        slider.Tag = suffix;
        slider.ValueChanged += (_, _) =>
        {
            UpdateValueText();
            SaveWallpaperSettings();
        };
        Wpf.Grid.SetColumn(slider, 1);
        row.Children.Add(slider);

        value.VerticalAlignment = VerticalAlignment.Center;
        value.TextAlignment = TextAlignment.Right;
        value.Foreground = MutedBrush;
        Wpf.Grid.SetColumn(value, 2);
        row.Children.Add(value);
        return row;
    }

    private Wpf.Button CreateButton(string text, bool primary = false)
    {
        return new Wpf.Button
        {
            Content = text,
            MinWidth = primary ? 112 : 132,
            Padding = new Thickness(12, 7, 12, 7),
            Background = primary ? AccentBrush : SurfaceSoftBrush,
            Foreground = primary ? MediaBrushes.Black : TextBrush,
            BorderBrush = primary ? AccentBrush : StrokeBrush,
            BorderThickness = new Thickness(1)
        };
    }

    private static Style CreateCheckBoxStyle()
    {
        const string xaml = """
<Style xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
       xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
       TargetType="{x:Type CheckBox}">
  <Setter Property="Foreground" Value="#eee4d6"/>
  <Setter Property="Template">
    <Setter.Value>
      <ControlTemplate TargetType="{x:Type CheckBox}">
        <StackPanel Orientation="Horizontal" SnapsToDevicePixels="True">
          <Border x:Name="Box" Width="18" Height="12" Margin="0,1,10,0" BorderBrush="#55584d" BorderThickness="1" Background="#111310">
            <Rectangle x:Name="Mark" Width="10" Height="5" Fill="#ffc300" Visibility="Collapsed" HorizontalAlignment="Center" VerticalAlignment="Center"/>
          </Border>
          <ContentPresenter RecognizesAccessKey="True" VerticalAlignment="Center"/>
        </StackPanel>
        <ControlTemplate.Triggers>
          <Trigger Property="IsChecked" Value="True">
            <Setter TargetName="Mark" Property="Visibility" Value="Visible"/>
            <Setter TargetName="Box" Property="BorderBrush" Value="#ffc300"/>
          </Trigger>
          <Trigger Property="IsMouseOver" Value="True">
            <Setter TargetName="Box" Property="BorderBrush" Value="#eee4d6"/>
          </Trigger>
          <Trigger Property="IsEnabled" Value="False">
            <Setter Property="Opacity" Value="0.45"/>
          </Trigger>
        </ControlTemplate.Triggers>
      </ControlTemplate>
    </Setter.Value>
  </Setter>
</Style>
""";
        return ParseStyleOrFallback(xaml, typeof(Wpf.CheckBox));
    }

    private static Style CreateSliderStyle()
    {
        const string xaml = """
<Style xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
       xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
       TargetType="{x:Type Slider}">
  <Setter Property="Height" Value="24"/>
  <Setter Property="Template">
    <Setter.Value>
      <ControlTemplate TargetType="{x:Type Slider}">
        <Grid Height="24" SnapsToDevicePixels="True">
          <Track x:Name="PART_Track" VerticalAlignment="Center" Height="18">
            <Track.DecreaseRepeatButton>
              <RepeatButton Command="{x:Static Slider.DecreaseLarge}" Height="5" Background="#ffc300" BorderThickness="0"/>
            </Track.DecreaseRepeatButton>
            <Track.IncreaseRepeatButton>
              <RepeatButton Command="{x:Static Slider.IncreaseLarge}" Height="5" Background="#252720" BorderThickness="0"/>
            </Track.IncreaseRepeatButton>
            <Track.Thumb>
              <Thumb Width="12" Height="18" Background="#eee4d6" BorderBrush="#ffc300" BorderThickness="1"/>
            </Track.Thumb>
          </Track>
        </Grid>
      </ControlTemplate>
    </Setter.Value>
  </Setter>
</Style>
""";
        return ParseStyleOrFallback(xaml, typeof(Wpf.Slider));
    }

    private static Style CreateScrollBarStyle()
    {
        const string xaml = """
<Style xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
       xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
       TargetType="{x:Type ScrollBar}">
  <Setter Property="Width" Value="12"/>
  <Setter Property="MinWidth" Value="12"/>
  <Setter Property="Background" Value="#080907"/>
  <Setter Property="Template">
    <Setter.Value>
      <ControlTemplate TargetType="{x:Type ScrollBar}">
        <Grid Background="#080907" SnapsToDevicePixels="True">
          <Track x:Name="PART_Track" IsDirectionReversed="True">
            <Track.DecreaseRepeatButton>
              <RepeatButton Command="{x:Static ScrollBar.PageUpCommand}" Background="#080907" BorderThickness="0" Focusable="False"/>
            </Track.DecreaseRepeatButton>
            <Track.Thumb>
              <Thumb Background="#34362f" BorderBrush="#65685b" BorderThickness="1"/>
            </Track.Thumb>
            <Track.IncreaseRepeatButton>
              <RepeatButton Command="{x:Static ScrollBar.PageDownCommand}" Background="#080907" BorderThickness="0" Focusable="False"/>
            </Track.IncreaseRepeatButton>
          </Track>
        </Grid>
        <ControlTemplate.Triggers>
          <Trigger SourceName="PART_Track" Property="IsMouseOver" Value="True">
            <Setter TargetName="PART_Track" Property="Opacity" Value="1"/>
          </Trigger>
          <Trigger Property="IsEnabled" Value="False">
            <Setter Property="Opacity" Value="0.25"/>
          </Trigger>
          <Trigger Property="Orientation" Value="Horizontal">
            <Setter Property="Height" Value="12"/>
            <Setter Property="MinHeight" Value="12"/>
            <Setter Property="Width" Value="Auto"/>
          </Trigger>
        </ControlTemplate.Triggers>
      </ControlTemplate>
    </Setter.Value>
  </Setter>
</Style>
""";
        return ParseStyleOrFallback(xaml, typeof(System.Windows.Controls.Primitives.ScrollBar));
    }

    private static Style ParseStyleOrFallback(string xaml, Type targetType)
    {
        try
        {
            return (Style)XamlReader.Parse(xaml);
        }
        catch (Exception ex)
        {
            AppLog.Error("Settings control style failed", ex);
            return new Style(targetType);
        }
    }

    private void LoadDraftFromSettings()
    {
        var current = _settings.Current;
        _language = current.SettingsLanguage == "zh" ? "zh" : "en";
        _desktopMode = current.DesktopMode == DesktopModeStandard ? DesktopModeStandard : DesktopModeClean;
        _backgroundToneMode = current.BackgroundToneMode == ToneOriginal ? ToneOriginal : ToneDark;
        _renderQualityMode = NormalizeQualityMode(current.RenderQualityMode);
        _panelEnabledDraft.Clear();
        foreach (var definition in HudPanelCatalog.Panels)
        {
            _panelEnabledDraft[definition.Id] = HudPanelCatalog.IsPanelEnabled(current, definition.Id);
        }
    }

    private void LoadControlsFromDraft()
    {
        _loadingControls = true;
        var current = _settings.Current;
        _backgroundPath.Text = current.BackgroundImagePath ?? "";
        _samplingSlider.Value = Math.Clamp(current.SamplingIntervalMs, 250, 5000);
        _audioSamplingSlider.Value = Math.Clamp(current.AudioSamplingIntervalMs, 50, 2000);
        _frameRateSlider.Value = Math.Clamp(current.FrameRateLimitFps, 15, 60);
        _pixelStripes.IsChecked = current.PixelStripesEnabled;
        _hudGlow.IsChecked = current.HudGlowEnabled;
        _chartGlow.IsChecked = current.ChartGlowEnabled;
        _overlayMotion.IsChecked = current.OverlayMotionEnabled;
        _albumArt.IsChecked = current.AlbumArtEnabled;
        _audioVisualizer.IsChecked = current.AudioVisualizerEnabled;
        _backgroundEffects.IsChecked = current.BackgroundEffectsEnabled;
        _hudBrightnessSlider.Value = Math.Clamp(current.HudBrightnessPercent, 50, 160);
        _backgroundHueSlider.Value = Math.Clamp(current.BackgroundHueDegrees, 0, 360);
        _backgroundSaturationSlider.Value = Math.Clamp(current.BackgroundSaturationPercent, 0, 200);
        _backgroundBrightnessSlider.Value = Math.Clamp(current.BackgroundBrightnessPercent, 10, 140);
        _checkUpdatesOnStartup.IsChecked = current.CheckForUpdatesOnStartup;
        _startup.IsChecked = StartupManager.IsEnabled() || current.StartWithWindows;
        _highPriority.IsChecked = current.HighPriority;
        _loadingControls = false;
    }

    private void BrowseBackground()
    {
        var dialog = new Microsoft.Win32.OpenFileDialog
        {
            Filter = "Image files|*.png;*.jpg;*.jpeg;*.webp;*.bmp|All files|*.*",
            CheckFileExists = true
        };

        if (dialog.ShowDialog(this) == true)
        {
            _backgroundPath.Text = dialog.FileName;
            SaveWallpaperSettings();
        }
    }

    private void ToggleLanguage()
    {
        _language = _language == "zh" ? "en" : "zh";
        SaveWallpaperSettings();
        _settings.RequestCommand($"setEditLanguage:{_language}");
        LoadDraftFromSettings();
        RebuildContent();
    }

    private void OnSettingsChanged(object? sender, EventArgs e)
    {
        Dispatcher.BeginInvoke(() =>
        {
            LoadDraftFromSettings();
            RefreshToneButtons();
            RefreshDesktopModeButtons();
            RefreshQualityButtons();
            RefreshModuleButtons();
        });
    }

    private void OnCommandRequested(string command)
    {
        Dispatcher.BeginInvoke(() =>
        {
            if (command == "enterEditMode")
            {
                _modulesUnlocked = true;
                RefreshModuleButtons();
            }
            else if (command == "editModeExited")
            {
                _modulesUnlocked = false;
                _moduleClickStage.Clear();
                RefreshModuleButtons();
                _applyStatus.Text = T("EDIT MODE CLOSED", "编辑模式已关闭");
            }
        });
    }

    private void EnterEditMode()
    {
        _modulesUnlocked = true;
        SaveWallpaperSettings();
        _settings.RequestCommand("enterEditMode");
        _applyStatus.Text = T("EDIT MODE SENT TO WALLPAPER", "已向壁纸发送编辑模式");
        RefreshModuleButtons();
    }

    private void RestoreDefaultPositions()
    {
        SaveWallpaperSettings(clearPanelPositions: true, statusPrefix: T("LAYOUT RESET", "布局已重置"));
    }

    private void ApplyQualityPreset(string mode)
    {
        _renderQualityMode = NormalizeQualityMode(mode);
        _loadingControls = true;
        switch (_renderQualityMode)
        {
            case QualityHigh:
                _frameRateSlider.Value = 60;
                _samplingSlider.Value = 500;
                _audioSamplingSlider.Value = 100;
                _pixelStripes.IsChecked = true;
                _hudGlow.IsChecked = true;
                _chartGlow.IsChecked = true;
                _overlayMotion.IsChecked = true;
                _backgroundEffects.IsChecked = true;
                _albumArt.IsChecked = true;
                _audioVisualizer.IsChecked = true;
                break;
            case QualityPerformance:
                _frameRateSlider.Value = 20;
                _samplingSlider.Value = 2000;
                _audioSamplingSlider.Value = 750;
                _pixelStripes.IsChecked = true;
                _hudGlow.IsChecked = false;
                _chartGlow.IsChecked = false;
                _overlayMotion.IsChecked = false;
                _backgroundEffects.IsChecked = false;
                _albumArt.IsChecked = false;
                _audioVisualizer.IsChecked = true;
                break;
            case QualityMinimal:
                _frameRateSlider.Value = 15;
                _samplingSlider.Value = 5000;
                _audioSamplingSlider.Value = 2000;
                _pixelStripes.IsChecked = false;
                _hudGlow.IsChecked = false;
                _chartGlow.IsChecked = false;
                _overlayMotion.IsChecked = false;
                _backgroundEffects.IsChecked = false;
                _albumArt.IsChecked = false;
                _audioVisualizer.IsChecked = false;
                break;
            default:
                _renderQualityMode = QualityBalanced;
                _frameRateSlider.Value = 30;
                _samplingSlider.Value = 1000;
                _audioSamplingSlider.Value = 250;
                _pixelStripes.IsChecked = true;
                _hudGlow.IsChecked = true;
                _chartGlow.IsChecked = true;
                _overlayMotion.IsChecked = true;
                _backgroundEffects.IsChecked = true;
                _albumArt.IsChecked = true;
                _audioVisualizer.IsChecked = true;
                break;
        }

        _loadingControls = false;
        UpdateValueText();
        RefreshQualityButtons();
        SaveWallpaperSettings(statusPrefix: QualityStatusText(_renderQualityMode));
    }

    private void ApplyLayoutPreset(LayoutPreset preset)
    {
        var panelInstances = BuildPresetPanelInstances(preset);
        var enabledPanels = BuildPresetEnabledPanels(preset);
        _moduleClickStage.Clear();
        SaveSettings(
            clearPanelPositions: true,
            showStatus: true,
            statusPrefix: PresetStatusText(preset),
            applySystemSettings: false,
            panelInstancesOverride: panelInstances,
            enabledPanelsOverride: enabledPanels);
    }

    private string PresetStatusText(LayoutPreset preset)
    {
        return preset switch
        {
            LayoutPreset.Left => T("LEFT PRESET APPLIED", "左侧预设已应用"),
            LayoutPreset.Right => T("RIGHT PRESET APPLIED", "右侧预设已应用"),
            _ => T("ALL PRESET APPLIED", "全部预设已应用")
        };
    }

    private string QualityStatusText(string mode)
    {
        return mode switch
        {
            QualityHigh => T("HIGH QUALITY APPLIED", "高质量预设已应用"),
            QualityPerformance => T("PERFORMANCE QUALITY APPLIED", "性能预设已应用"),
            QualityMinimal => T("ULTRA LOW QUALITY APPLIED", "极低预设已应用"),
            _ => T("BALANCED QUALITY APPLIED", "平衡预设已应用")
        };
    }

    private void ActivateModuleButton(string panelId)
    {
        if (!_modulesUnlocked)
        {
            return;
        }

        var stage = _moduleClickStage.TryGetValue(panelId, out var currentStage) ? currentStage : 0;
        if (stage == 0)
        {
            _moduleClickStage[panelId] = 1;
            RefreshModuleButtons();
            return;
        }

        _moduleClickStage[panelId] = 0;
        _settings.RequestCommand($"addPanel:{panelId}");
        _applyStatus.Text = T("MODULE ADDED", "模块已添加");
        RefreshModuleButtons();
    }

    private void SaveWallpaperSettings(bool clearPanelPositions = false, bool showStatus = true, string statusPrefix = "SYNCED")
    {
        SaveSettings(clearPanelPositions, showStatus, statusPrefix, applySystemSettings: false);
    }

    private void ConfirmSystemSettings()
    {
        SaveSettings(clearPanelPositions: false, showStatus: true, statusPrefix: T("SYSTEM CONFIRMED", "系统设置已确认"), applySystemSettings: true);
    }

    private void SaveSettings(
        bool clearPanelPositions = false,
        bool showStatus = true,
        string statusPrefix = "SYNCED",
        bool applySystemSettings = false,
        IReadOnlyCollection<PanelInstanceSettings>? panelInstancesOverride = null,
        IReadOnlyDictionary<string, bool>? enabledPanelsOverride = null)
    {
        if (_loadingControls)
        {
            return;
        }

        var current = _settings.Current;
        var settings = new AppSettings
        {
            BackgroundImagePath = string.IsNullOrWhiteSpace(_backgroundPath.Text) ? null : _backgroundPath.Text.Trim(),
            DesktopMode = _desktopMode,
            BackgroundToneMode = _backgroundToneMode,
            SamplingIntervalMs = (int)_samplingSlider.Value,
            AudioSamplingIntervalMs = (int)_audioSamplingSlider.Value,
            FrameRateLimitFps = (int)_frameRateSlider.Value,
            RenderQualityMode = _renderQualityMode,
            PixelStripesEnabled = _pixelStripes.IsChecked == true,
            HudGlowEnabled = _hudGlow.IsChecked == true,
            ChartGlowEnabled = _chartGlow.IsChecked == true,
            OverlayMotionEnabled = _overlayMotion.IsChecked == true,
            AlbumArtEnabled = _albumArt.IsChecked == true,
            AudioVisualizerEnabled = _audioVisualizer.IsChecked == true,
            BackgroundEffectsEnabled = _backgroundEffects.IsChecked == true,
            HudBrightnessPercent = (int)_hudBrightnessSlider.Value,
            BackgroundHueDegrees = (int)_backgroundHueSlider.Value,
            BackgroundSaturationPercent = (int)_backgroundSaturationSlider.Value,
            BackgroundBrightnessPercent = (int)_backgroundBrightnessSlider.Value,
            SettingsLanguage = _language,
            EnabledPanels = enabledPanelsOverride is null
                ? new Dictionary<string, bool>(_panelEnabledDraft, StringComparer.OrdinalIgnoreCase)
                : new Dictionary<string, bool>(enabledPanelsOverride, StringComparer.OrdinalIgnoreCase),
            PanelPositions = clearPanelPositions
                ? []
                : new Dictionary<string, PanelPosition>(current.PanelPositions, StringComparer.OrdinalIgnoreCase),
            PanelInstances = panelInstancesOverride is null
                ? current.PanelInstances.Select(instance => ClonePanelInstance(instance, clearPanelPositions)).ToList()
                : panelInstancesOverride.Select(instance => ClonePanelInstance(instance, true)).ToList(),
            TimeZoneRows = current.TimeZoneRows.Select(row => new TimeZonePanelRow
            {
                Label = row.Label,
                OffsetHours = row.OffsetHours
            }).ToList(),
            TerminalLineCount = current.TerminalLineCount,
            NotePanel = new NotePanelSettings
            {
                Title = current.NotePanel.Title,
                Body = current.NotePanel.Body,
                WidthPx = current.NotePanel.WidthPx,
                HeightPx = current.NotePanel.HeightPx
            },
            CountdownPanel = new CountdownPanelSettings
            {
                Title = current.CountdownPanel.Title,
                StartAt = current.CountdownPanel.StartAt,
                TargetAt = current.CountdownPanel.TargetAt
            },
            StartWithWindows = applySystemSettings ? _startup.IsChecked == true : current.StartWithWindows,
            HighPriority = applySystemSettings ? _highPriority.IsChecked == true : current.HighPriority,
            CheckForUpdatesOnStartup = _checkUpdatesOnStartup.IsChecked == true
        };

        var startupOk = applySystemSettings ? StartupManager.SetEnabled(settings.StartWithWindows) : true;
        var priorityOk = applySystemSettings ? Program.ApplyProcessPriority(settings.HighPriority) : true;
        _settings.Save(settings);
        _startup.IsChecked = StartupManager.IsEnabled();
        LoadDraftFromSettings();
        RefreshToneButtons();
        RefreshQualityButtons();
        RefreshModuleButtons();
        if (showStatus)
        {
            _applyStatus.Text = applySystemSettings
                ? $"{statusPrefix}    STARTUP: {(startupOk ? "OK" : "FAILED")}    PRIORITY: {(priorityOk ? "OK" : "FAILED")}"
                : statusPrefix;
        }
    }

    private List<PanelInstanceSettings> BuildPresetPanelInstances(LayoutPreset preset)
    {
        var current = _settings.Current;
        return HudPanelCatalog.Panels.Select(panel => new PanelInstanceSettings
        {
            InstanceId = panel.Id,
            KindId = panel.Id,
            Enabled = panel.DefaultEnabled && IsPanelIncludedInPreset(panel.Id, preset),
            Position = null,
            TimeZoneRows = panel.Id == "time" ? CloneTimeZoneRows(current.TimeZoneRows) : null,
            TerminalLineCount = panel.Id == "terminal" ? current.TerminalLineCount : null,
            NotePanel = panel.Id == "note" ? CloneNotePanel(current.NotePanel) : null,
            CountdownPanel = panel.Id == "countdown" ? CloneCountdownPanel(current.CountdownPanel) : null,
            ParticleModelPanel = panel.Id == "particle-model" ? new ParticleModelPanelSettings() : null,
            ParticleIconPanel = panel.Id == "particle-icon" ? new ParticleIconPanelSettings() : null
        }).ToList();
    }

    private static Dictionary<string, bool> BuildPresetEnabledPanels(LayoutPreset preset)
    {
        return HudPanelCatalog.Panels.ToDictionary(
            panel => panel.Id,
            panel => panel.DefaultEnabled && IsPanelIncludedInPreset(panel.Id, preset),
            StringComparer.OrdinalIgnoreCase);
    }

    private static bool IsPanelIncludedInPreset(string panelId, LayoutPreset preset)
    {
        return preset switch
        {
            LayoutPreset.Left => panelId is "time" or "media" or "memory" or "gpu",
            LayoutPreset.Right => panelId is "status" or "cpu-summary" or "cpu-cores" or "terminal" or "network",
            _ => true
        };
    }

    private static PanelInstanceSettings ClonePanelInstance(PanelInstanceSettings instance, bool clearPosition)
    {
        return new PanelInstanceSettings
        {
            InstanceId = instance.InstanceId,
            KindId = instance.KindId,
            Enabled = instance.Enabled,
            Position = clearPosition || instance.Position is null
                ? null
                : new PanelPosition
                {
                    LeftPercent = instance.Position.LeftPercent,
                    TopPercent = instance.Position.TopPercent
                },
            TimeZoneRows = instance.TimeZoneRows is null ? null : CloneTimeZoneRows(instance.TimeZoneRows),
            TerminalLineCount = instance.TerminalLineCount,
            NotePanel = instance.NotePanel is null ? null : CloneNotePanel(instance.NotePanel),
            CountdownPanel = instance.CountdownPanel is null ? null : CloneCountdownPanel(instance.CountdownPanel),
            ParticleModelPanel = instance.ParticleModelPanel is null ? null : CloneParticleModelPanel(instance.ParticleModelPanel),
            ParticleIconPanel = instance.ParticleIconPanel is null ? null : CloneParticleIconPanel(instance.ParticleIconPanel)
        };
    }

    private static List<TimeZonePanelRow> CloneTimeZoneRows(IEnumerable<TimeZonePanelRow> rows)
    {
        return rows.Select(row => new TimeZonePanelRow
        {
            Label = row.Label,
            OffsetHours = row.OffsetHours
        }).ToList();
    }

    private static NotePanelSettings CloneNotePanel(NotePanelSettings source)
    {
        return new NotePanelSettings
        {
            Title = source.Title,
            Body = source.Body,
            WidthPx = source.WidthPx,
            HeightPx = source.HeightPx
        };
    }

    private static CountdownPanelSettings CloneCountdownPanel(CountdownPanelSettings source)
    {
        return new CountdownPanelSettings
        {
            Title = source.Title,
            StartAt = source.StartAt,
            TargetAt = source.TargetAt
        };
    }

    private static ParticleModelPanelSettings CloneParticleModelPanel(ParticleModelPanelSettings source)
    {
        return new ParticleModelPanelSettings
        {
            ModelSource = source.ModelSource,
            ModelName = source.ModelName,
            WidthPx = source.WidthPx,
            AspectRatio = source.AspectRatio,
            RotationSpeed = source.RotationSpeed,
            AnimationIntervalSeconds = source.AnimationIntervalSeconds,
            PointDensity = source.PointDensity,
            ModelScale = source.ModelScale,
            BackgroundOpacityPercent = source.BackgroundOpacityPercent,
            HideText = source.HideText
        };
    }

    private static ParticleIconPanelSettings CloneParticleIconPanel(ParticleIconPanelSettings source)
    {
        return new ParticleIconPanelSettings
        {
            ImageSource = source.ImageSource,
            ImageName = source.ImageName,
            Images = source.Images.Select(image => new ParticleIconImageSettings
            {
                Source = image.Source,
                Name = image.Name
            }).ToList(),
            WidthPx = source.WidthPx,
            HeightPx = source.HeightPx,
            PointCount = source.PointCount,
            PointSize = source.PointSize,
            InteractionRadius = source.InteractionRadius,
            InteractionStrength = source.InteractionStrength,
            ReturnSpeed = source.ReturnSpeed,
            CycleIntervalSeconds = source.CycleIntervalSeconds,
            BackgroundOpacityPercent = source.BackgroundOpacityPercent,
            HideText = source.HideText
        };
    }

    private void RefreshToneButtons()
    {
        if (_darkToneButton is null || _originalToneButton is null)
        {
            return;
        }

        ApplyToneButtonState(_darkToneButton, _backgroundToneMode == ToneDark);
        ApplyToneButtonState(_originalToneButton, _backgroundToneMode == ToneOriginal);
    }

    private void RefreshDesktopModeButtons()
    {
        if (_cleanModeButton is null || _standardModeButton is null)
        {
            return;
        }

        ApplyToneButtonState(_cleanModeButton, _desktopMode == DesktopModeClean);
        ApplyToneButtonState(_standardModeButton, _desktopMode == DesktopModeStandard);
    }

    private void RefreshQualityButtons()
    {
        if (_qualityHighButton is null ||
            _qualityBalancedButton is null ||
            _qualityPerformanceButton is null ||
            _qualityMinimalButton is null)
        {
            return;
        }

        ApplyToneButtonState(_qualityHighButton, _renderQualityMode == QualityHigh);
        ApplyToneButtonState(_qualityBalancedButton, _renderQualityMode == QualityBalanced);
        ApplyToneButtonState(_qualityPerformanceButton, _renderQualityMode == QualityPerformance);
        ApplyToneButtonState(_qualityMinimalButton, _renderQualityMode == QualityMinimal);
    }

    private static void ApplyToneButtonState(Wpf.Button button, bool active)
    {
        button.Background = active ? AccentBrush : SurfaceSoftBrush;
        button.Foreground = active ? MediaBrushes.Black : TextBrush;
        button.BorderBrush = active ? AccentBrush : StrokeBrush;
    }

    private void ShowTermsWindow()
    {
        var window = new TermsViewerWindow(ReadTermsText(), T("Yu Wallpaper Terms of Use", "宇 壁纸使用条款"))
        {
            Owner = this
        };
        window.ShowDialog();
    }

    private static string ReadTermsText()
    {
        var candidates = new List<string>
        {
            Path.Combine(AppContext.BaseDirectory, "TERMS_OF_USE.md"),
            Path.Combine(Environment.CurrentDirectory, "TERMS_OF_USE.md")
        };

        var cursor = new DirectoryInfo(AppContext.BaseDirectory);
        for (var depth = 0; depth < 6 && cursor is not null; depth++)
        {
            candidates.Add(Path.Combine(cursor.FullName, "TERMS_OF_USE.md"));
            cursor = cursor.Parent;
        }

        foreach (var path in candidates.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            if (File.Exists(path))
            {
                return File.ReadAllText(path);
            }
        }

        return "TERMS_OF_USE.md was not found. Please reinstall Yu Wallpaper or rebuild the application package.";
    }

    private void UpdateValueText()
    {
        if (_samplingValue is null)
        {
            return;
        }

        _samplingValue.Text = $"{(int)_samplingSlider.Value} MS";
        _audioSamplingValue.Text = $"{(int)_audioSamplingSlider.Value} MS";
        _frameRateValue.Text = $"{(int)_frameRateSlider.Value} FPS";
        _hudBrightnessValue.Text = $"{(int)_hudBrightnessSlider.Value}%";
        _backgroundHueValue.Text = $"{(int)_backgroundHueSlider.Value} DEG";
        _backgroundSaturationValue.Text = $"{(int)_backgroundSaturationSlider.Value}%";
        _backgroundBrightnessValue.Text = $"{(int)_backgroundBrightnessSlider.Value}%";
    }

    private string T(string en, string zh) => _language == "zh" ? zh : en;

    private static string NormalizeQualityMode(string? value)
    {
        return value?.Trim().ToLowerInvariant() switch
        {
            QualityHigh => QualityHigh,
            QualityPerformance => QualityPerformance,
            QualityMinimal => QualityMinimal,
            _ => QualityBalanced
        };
    }

    private void ApplyDarkTitleBar()
    {
        var hwnd = new WindowInteropHelper(this).Handle;
        if (hwnd == IntPtr.Zero)
        {
            return;
        }

        var enabled = 1;
        _ = DwmSetWindowAttribute(hwnd, 20, ref enabled, sizeof(int));
        _ = DwmSetWindowAttribute(hwnd, 19, ref enabled, sizeof(int));

        var captionColor = 0x00070807;
        _ = DwmSetWindowAttribute(hwnd, 35, ref captionColor, sizeof(int));
        var textColor = 0x00d6e4ee;
        _ = DwmSetWindowAttribute(hwnd, 36, ref textColor, sizeof(int));
    }

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int attributeValue, int attributeSize);

    private static SolidColorBrush MakeBrush(string hex)
    {
        return (SolidColorBrush)new BrushConverter().ConvertFromString(hex)!;
    }
}

internal sealed class TermsViewerWindow : Window
{
    public TermsViewerWindow(string termsText, string title)
    {
        Title = title;
        Width = 820;
        Height = 680;
        MinWidth = 620;
        MinHeight = 480;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        ResizeMode = ResizeMode.CanResize;
        Background = MakeBrush("#070807");
        Foreground = MakeBrush("#eee4d6");
        FontFamily = new System.Windows.Media.FontFamily("Segoe UI");
        SourceInitialized += (_, _) => ApplyDarkTitleBar();

        var root = new Wpf.Grid
        {
            Margin = new Thickness(18)
        };
        root.RowDefinitions.Add(new Wpf.RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        root.RowDefinitions.Add(new Wpf.RowDefinition { Height = GridLength.Auto });

        var text = new Wpf.TextBox
        {
            Text = termsText,
            IsReadOnly = true,
            AcceptsReturn = true,
            AcceptsTab = true,
            TextWrapping = TextWrapping.Wrap,
            VerticalScrollBarVisibility = Wpf.ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = Wpf.ScrollBarVisibility.Disabled,
            Background = MakeBrush("#10110f"),
            Foreground = MakeBrush("#eee4d6"),
            BorderBrush = MakeBrush("#303229"),
            Padding = new Thickness(12),
            FontFamily = new System.Windows.Media.FontFamily("Consolas"),
            FontSize = 12
        };
        root.Children.Add(text);

        var close = new Wpf.Button
        {
            Content = "CLOSE",
            MinWidth = 112,
            Padding = new Thickness(12, 7, 12, 7),
            Margin = new Thickness(0, 14, 0, 0),
            HorizontalAlignment = System.Windows.HorizontalAlignment.Right,
            Background = MakeBrush("#ffc300"),
            Foreground = MediaBrushes.Black,
            BorderBrush = MakeBrush("#ffc300"),
            BorderThickness = new Thickness(1)
        };
        close.Click += (_, _) => Close();
        Wpf.Grid.SetRow(close, 1);
        root.Children.Add(close);

        Content = root;
    }

    private void ApplyDarkTitleBar()
    {
        var hwnd = new WindowInteropHelper(this).Handle;
        if (hwnd == IntPtr.Zero)
        {
            return;
        }

        var enabled = 1;
        _ = DwmSetWindowAttribute(hwnd, 20, ref enabled, sizeof(int));
        _ = DwmSetWindowAttribute(hwnd, 19, ref enabled, sizeof(int));

        var captionColor = 0x00070807;
        _ = DwmSetWindowAttribute(hwnd, 35, ref captionColor, sizeof(int));
        var textColor = 0x00d6e4ee;
        _ = DwmSetWindowAttribute(hwnd, 36, ref textColor, sizeof(int));
    }

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int attributeValue, int attributeSize);

    private static SolidColorBrush MakeBrush(string hex)
    {
        return (SolidColorBrush)new BrushConverter().ConvertFromString(hex)!;
    }
}
