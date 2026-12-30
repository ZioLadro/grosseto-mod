# Draws the sheet of the adverts: tools/Ads/ads.html -> src/GrossetoMod/Data/ads.png
$root = Split-Path (Split-Path $PSScriptRoot)
$page = 'file:///' + ((Join-Path $PSScriptRoot 'ads.html') -replace '\\', '/' -replace ' ', '%20')
$out = Join-Path $root 'src\GrossetoMod\Data\ads.png'
$profile = Join-Path $env:TEMP 'grosseto-ads'
$edge = 'C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe'
Start-Process $edge -Wait -ArgumentList '--headless=new', '--disable-gpu', '--hide-scrollbars', '--force-device-scale-factor=1', '--window-size=2048,5800', '--default-background-color=00000000', "--user-data-dir=`"$profile`"", "--screenshot=`"$out`"", "`"$page`""
Get-Item $out | Select-Object Name, Length
