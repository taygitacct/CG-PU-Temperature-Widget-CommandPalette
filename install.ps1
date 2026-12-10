param(
    [switch]$CreateMsix
)

$ErrorActionPreference = "Stop"
$ProjectDir = $PSScriptRoot

$UapRoot = "${env:ProgramFiles(x86)}\Windows Kits\10\Platforms\UAP"
$SdkVersion = $null
if (Test-Path $UapRoot) {
    $SdkVersion = Get-ChildItem $UapRoot -Directory |
        Where-Object { Test-Path (Join-Path $_.FullName "Platform.xml") } |
        Sort-Object { [version]$_.Name } -Descending |
        Select-Object -First 1 -ExpandProperty Name
}

if (-not $SdkVersion) {
    Write-Host "ERROR: No Windows 10/11 SDK Platform.xml found under $UapRoot" -ForegroundColor Red
    Write-Host "Install the Windows 11 SDK by running:" -ForegroundColor Yellow
    Write-Host "  winget install Microsoft.WindowsSDK.10.0.26100" -ForegroundColor White
    exit 1
}

$Tfm = "net9.0-windows$SdkVersion"
Write-Host "Detected Windows SDK: $SdkVersion (TFM: $Tfm)" -ForegroundColor Cyan

Write-Host "Stopping any running CGPUTemperatureWidget process..." -ForegroundColor Cyan
Stop-Process -Name "CGPUTemperatureWidget" -Force -ErrorAction SilentlyContinue

if ($CreateMsix) {
    Write-Host "Building MSIX package..." -ForegroundColor Cyan
    dotnet build "$ProjectDir\CGPUTemperatureWidget.csproj" -c Release -p:TargetFramework=$Tfm -p:GenerateAppxPackageOnBuild=true
    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
    Write-Host "MSIX output is under $ProjectDir\AppPackages\" -ForegroundColor Green
    exit 0
}

Write-Host "Publishing CG-PU Temperature Widget..." -ForegroundColor Cyan
dotnet publish "$ProjectDir\CGPUTemperatureWidget.csproj" -c Release -r win-x64 --self-contained false -p:TargetFramework=$Tfm
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

$BuildDir = Join-Path $ProjectDir "bin\Release\$Tfm\win-x64"
$PublishDir = Join-Path $BuildDir "publish"

$ManifestPath = Join-Path $PublishDir "AppxManifest.xml"
if (-not (Test-Path $ManifestPath)) {
    $BuildManifest = Join-Path $BuildDir "AppxManifest.xml"
    if (Test-Path $BuildManifest) {
        $ManifestPath = $BuildManifest
    } else {
        $RawManifest = Get-Content (Join-Path $ProjectDir "Package.appxmanifest") -Raw
        $RawManifest = $RawManifest.Replace('$targetnametoken$', 'CGPUTemperatureWidget').Replace('x-generate', 'en-US')
        Set-Content -Path $ManifestPath -Value $RawManifest -Encoding UTF8
    }
}

Write-Host "Removing previous package registration if present..." -ForegroundColor Cyan
Get-AppxPackage -Name "Gemini.CGPUTemperatureWidget" | Remove-AppxPackage -ErrorAction SilentlyContinue

Write-Host "Registering extension with Windows ($ManifestPath)..." -ForegroundColor Cyan
Add-AppxPackage -Register $ManifestPath -ForceApplicationShutdown

Write-Host "Reloading PowerToys Command Palette..." -ForegroundColor Cyan
Start-Process "x-cmdpal://reload"

Write-Host "Done! If the Dock band looks stale, toggle Dock off/on in PowerToys Settings." -ForegroundColor Green
