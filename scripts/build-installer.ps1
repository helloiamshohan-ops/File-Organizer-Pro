[CmdletBinding()]
param(
    [string]$Version = "3.1.0",
    [string]$Configuration = "Release",
    [string]$PublishDir = "",
    [string]$OutputDir = "",
    [switch]$SkipPublish
)

$ErrorActionPreference = "Stop"
$repoRoot = Split-Path -Parent $PSScriptRoot

if ([string]::IsNullOrWhiteSpace($PublishDir)) {
    $PublishDir = Join-Path $repoRoot "artifacts/publish"
}
if ([string]::IsNullOrWhiteSpace($OutputDir)) {
    $OutputDir = Join-Path $repoRoot "artifacts/installer"
}

$PublishDir = [System.IO.Path]::GetFullPath($PublishDir)
$OutputDir = [System.IO.Path]::GetFullPath($OutputDir)

if (-not $SkipPublish) {
    Write-Host "Publishing self-contained win-x64 build..."
    dotnet publish (Join-Path $repoRoot "src/FileOrganizerPro.App/FileOrganizerPro.App.csproj") `
        --configuration $Configuration `
        --runtime win-x64 `
        --self-contained true `
        -p:Version=$Version `
        --output $PublishDir
    if ($LASTEXITCODE -ne 0) {
        throw "dotnet publish failed with exit code $LASTEXITCODE."
    }
}

$exePath = Join-Path $PublishDir "FileOrganizerPro.exe"
if (-not (Test-Path $exePath)) {
    throw "Published executable not found: $exePath"
}

$isccCandidates = @(
    $env:INNO_SETUP_COMPILER,
    "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe",
    "$env:ProgramFiles\Inno Setup 6\ISCC.exe",
    "${env:ProgramFiles(x86)}\Inno Setup 5\ISCC.exe"
) | Where-Object { -not [string]::IsNullOrWhiteSpace($_) }

$iscc = $isccCandidates | Where-Object { Test-Path $_ } | Select-Object -First 1
if (-not $iscc) {
    $command = Get-Command ISCC.exe -ErrorAction SilentlyContinue
    if ($command) {
        $iscc = $command.Source
    }
}

if (-not $iscc) {
    throw "Inno Setup compiler (ISCC.exe) was not found. Install Inno Setup 6 or set INNO_SETUP_COMPILER to the full ISCC.exe path."
}

New-Item -ItemType Directory -Force -Path $OutputDir | Out-Null
$scriptPath = Join-Path $repoRoot "installer/FileOrganizerPro.iss"

Write-Host "Building installer with $iscc..."
& $iscc `
    "/DMyAppVersion=$Version" `
    "/DPublishDir=$PublishDir" `
    "/DOutputDir=$OutputDir" `
    $scriptPath
if ($LASTEXITCODE -ne 0) {
    throw "Inno Setup failed with exit code $LASTEXITCODE."
}

$installer = Get-ChildItem -Path $OutputDir -Filter "FileOrganizerPro-Setup-v$Version-win-x64.exe" |
    Select-Object -First 1
if (-not $installer) {
    throw "Installer was not created in $OutputDir."
}

$hash = (Get-FileHash -Path $installer.FullName -Algorithm SHA256).Hash
$checksumPath = "$($installer.FullName).sha256"
Set-Content -Path $checksumPath -Value "$hash  $($installer.Name)" -Encoding UTF8

Write-Host "Installer created: $($installer.FullName)"
Write-Host "SHA-256: $hash"
