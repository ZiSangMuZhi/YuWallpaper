param(
  [string]$Version = "",
  [switch]$SkipLegacyInstaller,
  [switch]$PublishGitHub
)

$ErrorActionPreference = "Stop"

$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$dist = Join-Path $root "dist"
$payload = Join-Path $dist "payload"
$installerOut = Join-Path $dist "installer"
$velopackOut = Join-Path $dist "velopack"
$releasesOut = Join-Path $velopackOut "Releases"
$appProject = Join-Path $root "src\HudWallpaper.App\HudWallpaper.App.csproj"
$uninstallerProject = Join-Path $root "src\HudWallpaper.Uninstaller\HudWallpaper.Uninstaller.csproj"
$installerProject = Join-Path $root "src\HudWallpaper.Installer\HudWallpaper.Installer.csproj"
$termsPath = Join-Path $root "TERMS_OF_USE.md"
$iconPath = Join-Path $root "src\HudWallpaper.App\Assets\AppIcon.ico"
$repoUrl = "https://github.com/ZiSangMuZhi/YuWallpaper"

function Get-GitHubCli {
  $command = Get-Command gh -ErrorAction SilentlyContinue
  if ($command) {
    return $command.Source
  }

  $fallback = Join-Path $env:ProgramFiles "GitHub CLI\gh.exe"
  if (Test-Path -LiteralPath $fallback) {
    return $fallback
  }

  throw "GitHub CLI was not found. Install GitHub CLI or add gh.exe to PATH."
}

if ([string]::IsNullOrWhiteSpace($Version)) {
  $project = [xml](Get-Content -LiteralPath $appProject -Raw)
  $Version = ($project.Project.PropertyGroup | ForEach-Object { $_.Version } | Where-Object { $_ } | Select-Object -First 1)
}

if ([string]::IsNullOrWhiteSpace($Version)) {
  $Version = "0.1.0"
}

Remove-Item -LiteralPath $payload -Recurse -Force -ErrorAction SilentlyContinue
if (-not $SkipLegacyInstaller) {
  Remove-Item -LiteralPath $installerOut -Recurse -Force -ErrorAction SilentlyContinue
}

New-Item -ItemType Directory -Force -Path $payload | Out-Null
New-Item -ItemType Directory -Force -Path $releasesOut | Out-Null
if (-not $SkipLegacyInstaller) {
  New-Item -ItemType Directory -Force -Path $installerOut | Out-Null
}

dotnet publish $appProject `
  --configuration Release `
  --runtime win-x64 `
  --self-contained true `
  --output $payload `
  -p:PublishSingleFile=false `
  -p:DebugType=none `
  -p:DebugSymbols=false

dotnet publish $uninstallerProject `
  --configuration Release `
  --runtime win-x64 `
  --self-contained true `
  --output $payload `
  -p:DebugType=none `
  -p:DebugSymbols=false

if (-not $SkipLegacyInstaller) {
  dotnet publish $installerProject `
    --configuration Release `
    --runtime win-x64 `
    --self-contained true `
    --output $installerOut `
    -p:PublishSingleFile=true `
    -p:IncludeNativeLibrariesForSelfExtract=true `
    -p:DebugType=none `
    -p:DebugSymbols=false

  $setup = Join-Path $installerOut "YuWallpaperSetup.exe"
  if (-not (Test-Path $setup)) {
    throw "Legacy installer was not generated: $setup"
  }
}

dotnet tool restore

if ($PublishGitHub) {
  try {
    dotnet vpk download github `
      --outputDir $releasesOut `
      --channel win `
      --repoUrl $repoUrl `
      --timeout 10
  }
  catch {
    Write-Warning "Could not download previous Velopack release assets. Continuing without delta base packages."
  }
}

dotnet vpk pack `
  --packId YuWallpaper `
  --packVersion $Version `
  --packDir $payload `
  --mainExe YuWallpaper.exe `
  --outputDir $releasesOut `
  --runtime win-x64 `
  --channel win `
  --packTitle "Yu Wallpaper" `
  --packAuthors "ZiSangMuZhi" `
  --icon $iconPath `
  --instLicense $termsPath `
  --shortcuts "Desktop,StartMenuRoot" `
  --splashProgressColor "#FFC300" `
  --yes

if ($PublishGitHub) {
  $gh = Get-GitHubCli
  $token = (& $gh auth token).Trim()
  if ([string]::IsNullOrWhiteSpace($token)) {
    throw "GitHub CLI did not return an auth token. Run 'gh auth login' first."
  }

  try {
    $env:VPK_TOKEN = $token
    dotnet vpk upload github `
      --outputDir $releasesOut `
      --channel win `
      --repoUrl $repoUrl `
      --publish true `
      --merge true `
      --releaseName "Yu Wallpaper $Version" `
      --timeout 30
  }
  finally {
    Remove-Item Env:\VPK_TOKEN -ErrorAction SilentlyContinue
  }
}

Write-Host "Payload generated:"
Write-Host $payload
if (-not $SkipLegacyInstaller) {
  Write-Host "Legacy installer generated:"
  Write-Host (Join-Path $installerOut "YuWallpaperSetup.exe")
}
Write-Host "Velopack release generated:"
Write-Host $releasesOut
