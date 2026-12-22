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

# Thumb = $true: no labels, cropped to the board (the sticks only), for the small style examples.
$shots = @(
    @{ File = '00-ram-gauges.png';        Query = "?left=$Left&right=$Right" },
    @{ File = '01-ram-idle.png';          Query = "?idle=$IdleColor" },
    @{ File = '02-thumb-redline.png';     Query = "?left=$Left&right=$Right&thumb=1"; Thumb = $true },
    @{ File = '03-thumb-thermometer.png'; Query = "?mode=thermo&left=50&right=80&thumb=1"; Thumb = $true },
    @{ File = '04-thumb-split.png';       Query = "?mode=split&lb=60&lt=40&rb=80&rt=20&thumb=1"; Thumb = $true },
    # Color schemes for "Match your build" (Thermometer with FillColor / EmptyColor / EmptyBrightness).
    @{ File = '05-scheme-ice.png';        Query = "?mode=thermo&left=45&right=75&fill=00A0FF&empty=FFFFFF&eb=10&thumb=1"; Thumb = $true },
    @{ File = '06-scheme-purple.png';     Query = "?mode=thermo&left=45&right=75&fill=A000FF&empty=FF1493&eb=15&thumb=1"; Thumb = $true },
    @{ File = '07-scheme-white.png';      Query = "?mode=thermo&left=45&right=75&fill=FFFFFF&eb=0&thumb=1"; Thumb = $true },
    @{ File = '08-scheme-sunset.png';     Query = "?mode=thermo&left=45&right=75&fill=FF2000&empty=FFA000&eb=20&thumb=1"; Thumb = $true }
)
Add-Type -AssemblyName System.Drawing
foreach ($s in $shots) {
    $out = Join-Path (Resolve-Path $images).Path $s.File
    if (Test-Path $out) { Remove-Item $out }
    Start-Process $edge -Wait -WindowStyle Hidden -ArgumentList @(
        '--headless', '--disable-gpu', '--hide-scrollbars', "--user-data-dir=$profile",
        '--window-size=1200,800', '--virtual-time-budget=2000',
        "--screenshot=$out", "$uri$($s.Query)")
    if (-not (Test-Path $out)) { Write-Warning "Edge did not write $out"; continue }
    if ($s.Thumb) {
        # The board sits at 330,90 and is 540 x 600 in ram-illustration.html.
        $full = [System.Drawing.Bitmap]::FromFile($out)
        $crop = $full.Clone([System.Drawing.Rectangle]::new(330, 90, 540, 600), $full.PixelFormat)
        $full.Dispose()
        $crop.Save($out, [System.Drawing.Imaging.ImageFormat]::Png)
        $crop.Dispose()
    }
    "Wrote $out"
}
