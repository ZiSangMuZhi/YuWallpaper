param(
  [string]$Version = "",
  [switch]$SkipLegacyInstaller,
  [switch]$PublishGitHub,
  [switch]$Sign,
  [string]$SigningThumbprint = "",
  [string]$SignToolPath = "",
  [string]$TimestampUrl = "http://timestamp.digicert.com"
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

function Get-SignTool {
  if (-not [string]::IsNullOrWhiteSpace($SignToolPath)) {
    if (Test-Path -LiteralPath $SignToolPath) {
      return $SignToolPath
    }

    throw "signtool.exe was not found at '$SignToolPath'."
  }

  $command = Get-Command signtool.exe -ErrorAction SilentlyContinue
  if ($command) {
    return $command.Source
  }

  $kitsRoot = Join-Path ${env:ProgramFiles(x86)} "Windows Kits\10\bin"
  $candidate = Get-ChildItem -Path $kitsRoot -Recurse -Filter signtool.exe -ErrorAction SilentlyContinue |
    Where-Object { $_.FullName -match '\\x64\\signtool\.exe$' } |
    Sort-Object FullName -Descending |
    Select-Object -First 1

  if ($candidate) {
    return $candidate.FullName
  }

  throw "signtool.exe was not found. Install the Windows SDK or pass -SignToolPath."
}

function Get-CodeSigningThumbprint {
  if (-not [string]::IsNullOrWhiteSpace($SigningThumbprint)) {
    return $SigningThumbprint.Trim()
  }

  $cert = Get-ChildItem Cert:\CurrentUser\My -CodeSigningCert |
    Where-Object { $_.HasPrivateKey -and $_.NotAfter -gt (Get-Date) } |
    Sort-Object NotAfter -Descending |
    Select-Object -First 1

  if (-not $cert) {
    throw "No current-user code signing certificate with a private key was found. Create one or pass -SigningThumbprint."
  }

  return $cert.Thumbprint
}

function Invoke-CodeSign {
  param(
    [Parameter(Mandatory = $true)]
    [string]$FilePath,
    [Parameter(Mandatory = $true)]
    [string]$Thumbprint,
    [Parameter(Mandatory = $true)]
    [string]$ToolPath
  )

  if (-not (Test-Path -LiteralPath $FilePath)) {
    throw "Cannot sign missing file: $FilePath"
  }

  $args = @("sign", "/sha1", $Thumbprint, "/fd", "SHA256")
  if (-not [string]::IsNullOrWhiteSpace($TimestampUrl)) {
    $args += @("/tr", $TimestampUrl, "/td", "SHA256")
  }
  $args += $FilePath

  & $ToolPath @args
  if ($LASTEXITCODE -ne 0) {
    throw "signtool failed for $FilePath"
  }
}

function Invoke-CodeSignDirectory {
  param(
    [Parameter(Mandatory = $true)]
    [string]$DirectoryPath,
    [Parameter(Mandatory = $true)]
    [string]$Thumbprint,
    [Parameter(Mandatory = $true)]
    [string]$ToolPath
  )

  $files = Get-ChildItem -LiteralPath $DirectoryPath -Recurse -File |
    Where-Object { $_.Extension -in ".exe", ".dll" }

  foreach ($file in $files) {
    $signature = Get-AuthenticodeSignature -LiteralPath $file.FullName
    if ($signature.Status -eq "NotSigned") {
      Invoke-CodeSign -FilePath $file.FullName -Thumbprint $Thumbprint -ToolPath $ToolPath
    }
  }
}

if ([string]::IsNullOrWhiteSpace($Version)) {
  $project = [xml](Get-Content -LiteralPath $appProject -Raw)
  $Version = ($project.Project.PropertyGroup | ForEach-Object { $_.Version } | Where-Object { $_ } | Select-Object -First 1)
}

if ([string]::IsNullOrWhiteSpace($Version)) {
  $Version = "0.1.0"
}

$signTool = $null
$signingThumbprintValue = ""
$signParams = ""
if ($Sign) {
  $signTool = Get-SignTool
  $signingThumbprintValue = Get-CodeSigningThumbprint
  $signParams = "/sha1 $signingThumbprintValue /fd SHA256"
  if (-not [string]::IsNullOrWhiteSpace($TimestampUrl)) {
    $signParams = "$signParams /tr $TimestampUrl /td SHA256"
  }

  Write-Host "Signing enabled:"
  Write-Host "  Certificate: $signingThumbprintValue"
  Write-Host "  SignTool: $signTool"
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

if ($Sign) {
  Invoke-CodeSignDirectory -DirectoryPath $payload -Thumbprint $signingThumbprintValue -ToolPath $signTool
}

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

  if ($Sign) {
    Invoke-CodeSign -FilePath $setup -Thumbprint $signingThumbprintValue -ToolPath $signTool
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

$packArgs = @(
  "vpk", "pack",
  "--packId", "YuWallpaper",
  "--packVersion", $Version,
  "--packDir", $payload,
  "--mainExe", "YuWallpaper.exe",
  "--outputDir", $releasesOut,
  "--runtime", "win-x64",
  "--channel", "win",
  "--packTitle", "Yu Wallpaper",
  "--packAuthors", "ZiSangMuZhi",
  "--icon", $iconPath,
  "--instLicense", $termsPath,
  "--shortcuts", "Desktop,StartMenuRoot",
  "--splashProgressColor", "#FFC300",
  "--yes"
)

if ($Sign) {
  $packArgs += @("--signParams", $signParams)
}

dotnet @packArgs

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
