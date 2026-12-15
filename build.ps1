# Builds HeatBar.
#   dist\                      plugin DLL + probe exe, plus your own HeatBar.json (kept if it exists)
#   release\HeatBar-<ver>.zip  what goes on GitHub: plugin DLL, probe exe, default HeatBar.json, README, LICENSE
$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot

dotnet build src\HeatBar\HeatBar.csproj -c Release
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
dotnet publish tools\HeatBarProbe\HeatBarProbe.csproj -c Release -o tools\HeatBarProbe\bin\publish
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

$dll = 'src\HeatBar\bin\Release\net10.0\FanControl.HeatBar.dll'
$exe = 'tools\HeatBarProbe\bin\publish\HeatBarProbe.exe'

New-Item -ItemType Directory -Force dist | Out-Null
Copy-Item $dll, $exe dist\ -Force
if (-not (Test-Path dist\HeatBar.json)) { Copy-Item config\HeatBar.json dist\ }

$version = (Select-Xml -Path src\HeatBar\HeatBar.csproj -XPath '//Version').Node.InnerText
$stage = "release\HeatBar-$version"
Remove-Item -Recurse -Force $stage -ErrorAction SilentlyContinue
New-Item -ItemType Directory -Force $stage | Out-Null
Copy-Item $dll, $exe, config\HeatBar.json, README.md, LICENSE $stage
# The setup guide PDF (build it with docs\guide\build-guide.ps1)
if (Test-Path docs\guide\HeatBar-Setup-Guide.pdf) { Copy-Item docs\guide\HeatBar-Setup-Guide.pdf $stage }
else { Write-Warning 'docs\guide\HeatBar-Setup-Guide.pdf not found: run docs\guide\build-guide.ps1 first.' }
$zip = "release\HeatBar-$version.zip"
Remove-Item $zip -ErrorAction SilentlyContinue
Compress-Archive -Path "$stage\*" -DestinationPath $zip
Remove-Item -Recurse -Force $stage

Get-ChildItem dist, $zip | Select-Object FullName, Length
