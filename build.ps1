$ErrorActionPreference = 'Stop'

$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$csc = Join-Path $env:SystemRoot 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'

if (-not (Test-Path $csc)) {
    Write-Error "Built-in Windows C# compiler not found at $csc"
}

$distDir = Join-Path $root 'dist'
if (-not (Test-Path $distDir)) {
    New-Item -ItemType Directory -Path $distDir | Out-Null
}

$outExe = Join-Path $distDir 'TaskbarSnow.exe'
$manifest = Join-Path $root 'src\app.manifest'
$icon = Join-Path $root 'assets\icon.ico'

$argsList = @(
    '/nologo',
    '/target:winexe',
    '/platform:anycpu',
    '/optimize+',
    '/unsafe',
    '/debug-',
    '/codepage:65001',
    "/win32manifest:$manifest",
    "/out:$outExe"
)

if (Test-Path $icon) {
    $argsList += "/win32icon:$icon"
}

$sources = @(
    'src\AssemblyInfo.cs',
    'src\NativeMethods.cs',
    'src\AppIcon.cs',
    'src\Localization.cs',
    'src\Config.cs',
    'src\SnowEngine.cs',
    'src\FrostRenderer.cs',
    'src\LightsEngine.cs',
    'src\TaskbarOverlay.cs',
    'src\SettingsWindow.cs',
    'src\TrayManager.cs',
    'src\Program.cs'
) | ForEach-Object { Join-Path $root $_ }

$argsList += $sources

Write-Host 'Building TaskbarSnow.exe ...' -ForegroundColor Cyan
& $csc @argsList
if ($LASTEXITCODE -ne 0) {
    throw "Compilation failed with exit code $LASTEXITCODE"
}

$info = Get-Item $outExe
Write-Host ("Built successfully: {0} ({1:N1} KB)" -f $info.FullName, ($info.Length / 1KB)) -ForegroundColor Green
