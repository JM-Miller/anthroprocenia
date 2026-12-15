param([switch]$SkipChecks)

$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$client = Join-Path $root 'src\Anthro.Client.Xna\Anthro.Client.Xna.csproj'
$destination = Join-Path $root 'dist\win-x64'
& python (Join-Path $root 'tools\prepare-audio.py')
if ($LASTEXITCODE -ne 0) { throw 'Audio preparation failed.' }
if (-not $SkipChecks) {
    & dotnet run --project (Join-Path $root 'tests\Anthro.Core.Tests\Anthro.Core.Tests.csproj') -c Release
    if ($LASTEXITCODE -ne 0) { throw 'Campaign checks failed.' }
    & (Join-Path $root 'tools\check-optional-code.ps1')
}
& dotnet publish $client -c Release -r win-x64 --self-contained true -o $destination
if ($LASTEXITCODE -ne 0) { throw 'Windows publication failed.' }
$runtimeMetadata = & dotnet msbuild $client -nologo -p:RuntimeIdentifier=win-x64 -p:SelfContained=true -target:ResolveFrameworkReferences -getItem:ResolvedRuntimePack
if ($LASTEXITCODE -ne 0) { throw 'Runtime notice discovery failed.' }
$runtimePacks = @(($runtimeMetadata -join "`n" | ConvertFrom-Json).Items.ResolvedRuntimePack |
    Where-Object { $_.FrameworkName -eq 'Microsoft.NETCore.App' })
if ($runtimePacks.Count -ne 1 -or -not $runtimePacks[0].PackageDirectory) { throw 'Expected one resolved .NET runtime package.' }
foreach ($notice in @('LICENSE.TXT', 'THIRD-PARTY-NOTICES.TXT')) {
    Copy-Item -LiteralPath (Join-Path $runtimePacks[0].PackageDirectory $notice) -Destination (Join-Path $destination "DOTNET-$notice") -Force
}
$catalog = Get-Content -LiteralPath (Join-Path $root 'src\Anthro.Client.Xna\Assets\AudioCatalog.json') -Raw | ConvertFrom-Json
foreach ($cue in $catalog.PSObject.Properties) {
    $folder = $cue.Value.Folder
    if ($folder -notmatch '^Audio/[A-Za-z0-9]+/[A-Za-z0-9]+$') { throw "Invalid audio folder: $folder" }
    New-Item -ItemType Directory -Force -Path (Join-Path $destination ('Content\' + $folder.Replace('/', '\'))) | Out-Null
}
# foreach ($name in @('README.txt', 'CONTENT_XML.txt', 'FEATURE_PARITY.txt', 'ASSET_NOTICES.txt', 'CIVILIZATION_KITS.txt', 'PROGRESSION.txt', 'SETTLEMENT_NAME_SOURCES.txt', 'HISTORICAL_GEOGRAPHY_SOURCES.txt', 'WORLD_SYSTEMS.txt', 'SUBTILE_TOWNSCAPES.txt', 'CIVILIZATION_LINEAGES.txt', 'UNIT_ROSTER.txt')) {
foreach ($name in @('README.txt', 'FEATURE_PARITY.txt', 'ASSET_NOTICES.txt', 'AUDIO_AND_3D.txt', 'CIVILIZATION_KITS.txt', 'PROGRESSION.txt', 'SETTLEMENT_NAME_SOURCES.txt', 'HISTORICAL_GEOGRAPHY_SOURCES.txt', 'WORLD_SYSTEMS.txt', 'SUBTILE_TOWNSCAPES.txt', 'CIVILIZATION_LINEAGES.txt', 'UNIT_ROSTER.txt')) {
    Copy-Item -LiteralPath (Join-Path $root $name) -Destination (Join-Path $destination $name) -Force
}
Copy-Item -LiteralPath (Join-Path (Split-Path -Parent $root) 'LICENSE') -Destination (Join-Path $destination 'ANTHROPROCENIA-LICENSE.txt') -Force
Copy-Item -LiteralPath (Join-Path (Split-Path -Parent $root) 'STANDALONE_XNA_MIGRATION_GUIDE.txt') -Destination $destination -Force
Write-Output "Published self-contained Windows x64 game: $(Join-Path $destination 'Anthroprocenia.exe')"
Write-Output 'Keep the whole win-x64 directory together, including DLLs and Assets.'
[System.Console]::ReadKey($true)