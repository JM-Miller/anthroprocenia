function Get-AnthroEarthCompatibilityPatch {
    param([string]$ModsRoot)
    if (-not (Test-Path -LiteralPath $ModsRoot)) { return $null }
    $matches = @(Get-ChildItem -LiteralPath $ModsRoot -Recurse -File -Filter '*.modinfo' | Where-Object {
        [xml]$info = Get-Content -LiteralPath $_.FullName -Raw
        $info.Mod.id -eq 'ged-ynamp'
    })
    if (-not $matches.Count) { return $null }
    if ($matches.Count -ne 1) { throw 'Colossal Earth requires exactly one installed YnAMP identity.' }
    $moduleRoot = $matches[0].DirectoryName
    if (-not (Test-Path -LiteralPath (Join-Path $moduleRoot 'maps\ynamp-map-loading.js'))) {
        $moduleRoot = Join-Path $moduleRoot 'modules'
    }
    $path = Join-Path $moduleRoot 'maps\ynamp-map-loading.js'
    $riverHelper = Join-Path $moduleRoot 'maps\giant-earth-map\giant-earth-rivers.js'
    if (-not (Test-Path -LiteralPath $riverHelper)) {
        throw 'This YnAMP installation lacks the river compatibility helper required by Colossal Earth.'
    }
    $bytes = [System.IO.File]::ReadAllBytes($path)
    $utf8 = New-Object System.Text.UTF8Encoding($false, $true)
    $text = $utf8.GetString($bytes)
    $riverMarker = "typeof genParameters?.prepareRivers === 'function'"
    $continentMarker = "typeof genParameters?.paintContinents === 'function'"
    if ($text.Contains($riverMarker) -and $text.Contains($continentMarker)) {
        return [pscustomobject]@{ Path = $path; Changed = $false; Bytes = $bytes; Original = $bytes }
    }
    if ($text.Contains($riverMarker) -or $text.Contains($continentMarker)) {
        throw 'YnAMP has a partial Colossal Earth integration; refusing to overwrite it.'
    }
    $river = "if (mapName === 'GiantEarth' && mapType === 'CIV6') {"
    $continent = "if (mapName === 'GiantEarth') {`n        paintGiantEarthContinents"
    $nl = "`n"
    if ($text.Contains("`r`n")) { $nl = "`r`n" }
    $continent = $continent.Replace("`n", $nl)
    if (($text.Split([string[]]@($river), [System.StringSplitOptions]::None).Length -ne 2) -or
        ($text.Split([string[]]@($continent), [System.StringSplitOptions]::None).Length -ne 2)) {
        throw 'Unrecognized YnAMP generation pipeline; no compatibility changes were made.'
    }
    if ((Get-Item -LiteralPath $path).IsReadOnly) { throw 'YnAMP loader is read-only; Colossal Earth integration cannot be installed.' }
    $text = $text.Replace($river,
        "if ($riverMarker) {$nl        importedRiverPlan = genParameters.prepareRivers(iWidth, iHeight);$nl    } else $river")
    $text = $text.Replace($continent,
        "if ($continentMarker) {$nl        genParameters.paintContinents(importedMap, iWidth, iHeight);$nl    } else $continent")
    return [pscustomobject]@{ Path = $path; Changed = $true; Bytes = $utf8.GetBytes($text); Original = $bytes }
}
