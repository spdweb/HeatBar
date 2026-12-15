# Renders ram-illustration.html to the guide's two RAM pictures with headless Microsoft Edge.
#   .\render-art.ps1                     GPU stick 70 %, CPU stick 100 %
#   .\render-art.ps1 -Left 60 -Right 90
param([int]$Left = 70, [int]$Right = 100, [string]$IdleColor = 'FF5A00')
$ErrorActionPreference = 'Stop'

$edge = @("${env:ProgramFiles(x86)}\Microsoft\Edge\Application\msedge.exe",
          "$env:ProgramFiles\Microsoft\Edge\Application\msedge.exe") | Where-Object { Test-Path $_ } | Select-Object -First 1
if (-not $edge) { throw 'Microsoft Edge not found.' }

$html    = (Resolve-Path (Join-Path $PSScriptRoot 'ram-illustration.html')).Path
$images  = Join-Path $PSScriptRoot '..\images'
New-Item -ItemType Directory -Force $images | Out-Null
$profile = Join-Path $env:TEMP 'heatbar-art-edge'
$uri     = [Uri]::new($html).AbsoluteUri

$shots = @(
    @{ File = '00-ram-gauges.png'; Query = "?left=$Left&right=$Right" },
    @{ File = '01-ram-idle.png';   Query = "?idle=$IdleColor" }
)
foreach ($s in $shots) {
    $out = Join-Path (Resolve-Path $images).Path $s.File
    if (Test-Path $out) { Remove-Item $out }
    Start-Process $edge -Wait -WindowStyle Hidden -ArgumentList @(
        '--headless', '--disable-gpu', '--hide-scrollbars', "--user-data-dir=$profile",
        '--window-size=1200,800', '--virtual-time-budget=2000',
        "--screenshot=$out", "$uri$($s.Query)")
    if (Test-Path $out) { "Wrote $out" } else { Write-Warning "Edge did not write $out" }
}
