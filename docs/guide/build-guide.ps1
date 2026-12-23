# Turns HeatBar-Setup-Guide.html into HeatBar-Setup-Guide.pdf with Microsoft Edge (already on Windows).
# Screenshots go in .\images with the file names used in HeatBar-Setup-Guide.html; missing ones show as placeholders.
$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot

$edge = @("${env:ProgramFiles(x86)}\Microsoft\Edge\Application\msedge.exe",
          "$env:ProgramFiles\Microsoft\Edge\Application\msedge.exe") | Where-Object { Test-Path $_ } | Select-Object -First 1
if (-not $edge) { throw 'Microsoft Edge not found.' }

$html = (Resolve-Path 'HeatBar-Setup-Guide.html').Path
$pdf = Join-Path $PSScriptRoot 'HeatBar-Setup-Guide.pdf'
$profileDir = Join-Path $env:TEMP 'heatbar-guide-edge'
Remove-Item $pdf -ErrorAction SilentlyContinue

$p = Start-Process $edge -PassThru -Wait -WindowStyle Hidden -ArgumentList @(
    '--headless', '--disable-gpu', '--no-first-run', "--user-data-dir=$profileDir",
    '--no-pdf-header-footer', '--virtual-time-budget=5000',
    "--print-to-pdf=$pdf", ([Uri]$html).AbsoluteUri)
if (-not (Test-Path $pdf)) { throw "Edge didn't produce the PDF (exit code $($p.ExitCode))." }

$missing = Select-String -Path $html -Pattern 'data-file="([^"]+)"' -AllMatches |
    ForEach-Object { $_.Matches } | ForEach-Object { $_.Groups[1].Value } | Sort-Object -Unique |
    Where-Object { -not (Test-Path (Join-Path 'images' $_)) }
Get-Item $pdf | Select-Object Name, Length
if ($missing) { "Screenshots still to add ($($missing.Count)): $($missing -join ', ')" } else { 'All screenshots present.' }
