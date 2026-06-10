# HUD Wallpaper App

Windows desktop wallpaper shell for the HTML HUD prototype.

## Current Scope

- WPF native borderless window.
- WebView2 loads the existing HTML/CSS/JS from `WebRoot`.
- Initial WorkerW desktop attachment so the window sits behind desktop icons.
- Existing frontend remains the source of truth for layout and animation.

## Build

This machine currently has the .NET runtime but not the .NET SDK. After installing the .NET 8 SDK:

```powershell
dotnet restore .\src\HudWallpaper.App\HudWallpaper.App.csproj
dotnet build .\src\HudWallpaper.App\HudWallpaper.App.csproj
dotnet run --project .\src\HudWallpaper.App\HudWallpaper.App.csproj
```

## Next Implementation Steps

1. Add local telemetry service in C# and expose data to WebView2.
2. Replace frontend mock data with `window.chrome.webview` messages.
3. Add tray menu: show/hide, reload wallpaper, open settings, exit.
4. Add multi-monitor window management.
5. Add persisted settings for background, modules, sampling rate, and low-power mode.
