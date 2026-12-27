# Tests, builds and packs the mod into dist/. Nothing from the game or from S1API goes in.
$ErrorActionPreference = 'Stop'
Set-Location (Split-Path $PSScriptRoot)

dotnet run -c Release --project tests/GrossetoMod.Tests | Select-Object -Last 1
if ($LASTEXITCODE -ne 0) { throw 'Tests failed' }
dotnet build src/GrossetoMod -c Release -p:Deploy=false --no-incremental -v quiet
if ($LASTEXITCODE -ne 0) { throw 'Build failed' }

$version = ([xml](Get-Content src/GrossetoMod/GrossetoMod.csproj)).Project.PropertyGroup.Version | Select-Object -First 1
$stage = Join-Path ([IO.Path]::GetTempPath()) "GrossetoMod-$([guid]::NewGuid())"
New-Item -ItemType Directory "$stage/Mods" | Out-Null
try {
    Copy-Item src/GrossetoMod/bin/Release/net6.0/GrossetoMod.dll "$stage/Mods"
    # The map data is under the ODbL: whoever gets the mod gets the data too.
    Copy-Item README.md, CREDITS.md, src/GrossetoMod/Data/map.json $stage
    New-Item -ItemType Directory -Force dist | Out-Null
    Compress-Archive "$stage/*" "dist/GrossetoMod-$version.zip" -Force
}
finally { Remove-Item -Recurse -Force $stage }
"dist/GrossetoMod-$version.zip"
