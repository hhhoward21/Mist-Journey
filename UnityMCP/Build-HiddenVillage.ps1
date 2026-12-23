# Build the current game from the CLI. Run with -CheckOnly to verify the source layout.
[CmdletBinding()]
param(
    [switch]$CheckOnly,
    [switch]$UseOpenEditor,
    [ValidateRange(1,65535)][int]$EditorPort = 7800,
    [string]$UnityCli,
    [ValidateRange(90,3600)][int]$TimeoutSeconds = 1200
)
$ErrorActionPreference = 'Stop'
$project = $PSScriptRoot
if (-not $UnityCli) {
    $paths = @(
        (Join-Path $env:USERPROFILE 'AppData\Local\Packages\UnityTechnologies.UnityHub_2vrhnee42bhxm\LocalCache\Local\Unity\bin\unity.exe'),
        (Join-Path $env:USERPROFILE 'AppData\Local\Unity\bin\unity.exe')
    )
    $UnityCli = $paths | Where-Object { Test-Path -LiteralPath $_ -PathType Leaf } | Select-Object -First 1
}
if (-not $UnityCli -or -not (Test-Path -LiteralPath $UnityCli -PathType Leaf)) { throw 'Installed Unity CLI not found. Use -UnityCli to specify the installed binary.' }
if ($UnityCli -match '[\\/]Editor[\\/]Unity.exe$') { throw 'The -UnityCli argument must point to the Unity CLI.' }
$metadata = Get-Content -LiteralPath (Join-Path $project 'ProjectSettings\ProjectVersion.txt') -Raw
if ($metadata -notmatch '(?m)^m_EditorVersion:\s*([0-9a-z.]+)') { throw 'Invalid project editor version.' }
$version = $Matches[1]
$editor = Join-Path $env:ProgramFiles "Unity\Hub\Editor\$version\Editor\Unity.exe"
if (-not (Test-Path -LiteralPath $editor -PathType Leaf)) { throw "Unity $version is required." }
foreach ($path in @(
    'Assets\Scenes\TitleScreen.unity','Assets\Scenes\SampleScene.unity','Assets\GameScreen\Resources\Journey\JiaHao.fbx',
    'Assets\HiddenVillage\Resources\HVGroundColor.png','Assets\HiddenVillage\Resources\HVGroundRoad.png',
    'Assets\HiddenVillage\Resources\HVGroundTracks.png','Assets\HiddenVillage\Resources\HVGroundClearance.png',
    'Assets\HiddenVillage\Resources\HVAgX.bytes','Assets\HiddenVillage\Shaders\HVSourceFinishes.hlsl',
    'Assets\HiddenVillage\Runtime\HVAgXFeature.cs','Assets\HiddenVillage\Shaders\HV_ViewAgX.shader',
    'Assets\HiddenVillage\Resources\HVSceneLight.json','Assets\HiddenVillage\Resources\HVSurfaceIndex.json',
    'Assets\HiddenVillage\Resources\HVWater.bytes','Assets\HiddenVillage\Resources\VillageSky.png',
    'Assets\HiddenVillage\Runtime\HVRainMap.cs','Assets\HiddenVillage\Runtime\HVBiomes.cs',
    'Assets\HiddenVillage\Resources\HVBiomes.json','HV_Assembled\WeatherTiles\Rain.json','HV_Assembled\WeatherTiles\Meadow.json',
    'HV_Assembled\Verification.json','HV_Assembled\Dependency_Manifest.json','HV_Assembled\Resolved_Models.json'
)) {
    if (-not (Test-Path -LiteralPath (Join-Path $project $path) -PathType Leaf)) { throw "Missing game asset $path." }
}
function Get-HiddenVillageDigest([string]$Path) {
    # PowerShell 5.1 launched from another shell can lack the Utility script module.
    $sha = [Security.Cryptography.SHA256]::Create()
    $inputFile = $null
    try {
        $inputFile = [IO.File]::OpenRead($Path)
        return [BitConverter]::ToString($sha.ComputeHash($inputFile)).Replace('-', '')
    } finally {
        if ($inputFile) { $inputFile.Dispose() }
        $sha.Dispose()
    }
}
function Test-VillageCells([string]$Root) {
    $weather = Join-Path $Root 'WeatherTiles'
    foreach ($part in @('Rain','Meadow')) {
        $manifest = Get-Content -LiteralPath (Join-Path $weather "$part.json") -Raw -Encoding UTF8 | ConvertFrom-Json
        $entries = @($manifest.cells.PSObject.Properties)
        if ($entries.Count -ne 195) { throw "Expected 195 $part cells at $weather." }
        $suffix = if ($part -eq 'Rain') { '.hvrain' } else { '.hvgrass' }
        foreach ($entry in $entries) {
            if ($entry.Name -notmatch '^-?\d+_-?\d+$') { throw 'Invalid tile key.' }
            $file = Join-Path $weather ($entry.Name + $suffix)
            if ((Get-HiddenVillageDigest $file) -ne $entry.Value.sha256) { throw "Invalid $file" }
        }
    }
    $stats = Get-Content -LiteralPath (Join-Path $Root 'Verification.json') -Raw -Encoding UTF8 | ConvertFrom-Json
    $cells = @(Get-ChildItem -LiteralPath (Join-Path $Root 'E3_Binary\Cells') -File -Filter '*.hvcell')
    if ($stats.measured.instances -ne 257271 -or $stats.dependency_missing -ne 0 -or $cells.Count -ne 195) {
        throw "Incomplete map in $Root."
    }
}
Test-VillageCells (Join-Path $project 'HV_Assembled')
$villageAssets = Join-Path $project 'Assets\HiddenVillage'
$index = Get-Content -LiteralPath (Join-Path $villageAssets 'Resources\HVSurfaceIndex.json') -Raw -Encoding UTF8
$finish = Get-HiddenVillageDigest (Join-Path $villageAssets 'Shaders\HVSourceFinishes.hlsl')
if ($index.IndexOf($finish, [StringComparison]::OrdinalIgnoreCase) -lt 0) { throw 'Stale source finish hash.' }
$optics = Get-HiddenVillageDigest (Join-Path $villageAssets 'Shaders\HVWaterInputs.hlsl')
if ($index.IndexOf($optics, [StringComparison]::OrdinalIgnoreCase) -lt 0) { throw 'Stale water program hash.' }
$surface = Get-Content -LiteralPath (Join-Path $villageAssets 'Shaders\HVSurfaceCommon.hlsl') -Raw -Encoding UTF8
foreach ($parameter in @('_AWSoak','_AWSoil','_AWTile','_HVLeafPass','_HVLeafRamp')) {
    if (-not $index.Contains($parameter) -or -not $surface.Contains($parameter)) { throw "Missing material input $parameter." }
}
$cliVersion = & $UnityCli --version
if ($LASTEXITCODE -ne 0) { throw 'Unable to query Unity CLI.' }
Write-Output "Unity CLI $cliVersion, Editor $version. TitleScreen, SampleScene and 195 village cells present."
if ($CheckOnly) { return }
if ($UseOpenEditor) {
    $target = @('command','--port',"$EditorPort",'--timeout','30')
    $state = & $UnityCli @target editor status
    if ($LASTEXITCODE -ne 0) { throw "Unable to reach the existing editor on port $EditorPort. No build was submitted." }
    $text = $state -join [Environment]::NewLine
    if ($text -notmatch '(?m)^projectPath:\s*(.+)$' -or $Matches[1].Trim() -ne $project) {
        throw "The editor on $EditorPort must have $project open."
    }
    if ($text -notmatch '(?m)^status:\s*ready\s*$' -or $text -match '(?m)^(compiling|domainReloadInProgress|sceneDirty):\s*true' -or $text -notmatch '(?m)^playMode:\s*stopped\s*$') {
        throw 'The editor is busy, playing or has unsaved scene changes. No build was submitted.'
    }
    # A connected editor can be in the background with automatic refresh waiting for focus.
    # Trigger its supported, non-UI refresh before checking for the compiled revision.
    $refresh = @('command','--port',"$EditorPort",'--timeout','90','asset','refresh')
    & $UnityCli @refresh
    $refreshCode = $LASTEXITCODE
    $compiled = Join-Path $project 'Library\ScriptAssemblies\Assembly-CSharp.dll'
    $compiledEditor = Join-Path $project 'Library\ScriptAssemblies\Assembly-CSharp-Editor.dll'
    $lastScript = Get-ChildItem -LiteralPath (Join-Path $project 'Assets\HiddenVillage\Runtime') -Filter '*.cs' -File | Sort-Object LastWriteTimeUtc -Descending | Select-Object -First 1
    $editorScript = Get-Item -LiteralPath (Join-Path $project 'Assets\HiddenVillage\Editor\HVWorldBuild.cs')
    $timer = [Diagnostics.Stopwatch]::StartNew()
    $ready = $false
    do {
        Start-Sleep -Seconds 2
        $state = & $UnityCli @target editor status
        $text = $state -join [Environment]::NewLine
        if ($LASTEXITCODE -ne 0 -or $text -notmatch '(?m)^status:\s*ready\s*$' -or $text -match '(?m)^(compiling|domainReloadInProgress|sceneDirty):\s*true' -or $text -notmatch '(?m)^playMode:\s*stopped\s*$') { continue }
        if ($text -notmatch '(?m)^projectPath:\s*(.+)$' -or $Matches[1].Trim() -ne $project) { throw 'Active project changed during compilation.' }
        if (-not (Test-Path -LiteralPath $compiled) -or -not (Test-Path -LiteralPath $compiledEditor)) { continue }
        if ((Get-Item -LiteralPath $compiled).LastWriteTimeUtc -lt $lastScript.LastWriteTimeUtc -or (Get-Item -LiteralPath $compiledEditor).LastWriteTimeUtc -lt $editorScript.LastWriteTimeUtc) { continue }
        $symbols = [Text.Encoding]::ASCII.GetString([IO.File]::ReadAllBytes($compiled))
        $editorSymbols = [Text.Encoding]::ASCII.GetString([IO.File]::ReadAllBytes($compiledEditor))
        $latest = [Text.Encoding]::ASCII.GetString([Text.Encoding]::Unicode.GetBytes('_HV_RainResidual'))
        $ready = $symbols.Contains('HVRainMap') -and $symbols.Contains('HVBiomes') -and $symbols.Contains('AccessPriority') -and $symbols.Contains($latest) -and $symbols.Contains('waterInputHash') -and $editorSymbols.Contains('ValidatePayload') -and $editorSymbols.Contains('waterInputHash')
    } while (-not $ready -and $timer.Elapsed.TotalSeconds -lt 180)
    if (-not $ready) { throw "The current village scripts were not compiled. Asset refresh returned $refreshCode. No build was submitted." }
    $task = $target + @('build','run','--target','StandaloneWindows64','--output-path','Builds/MistJourney-HiddenVillage/MistJourney.exe')
    $preview = & $UnityCli @task --dry-run true
    $validation = $preview -join [Environment]::NewLine
    Write-Output $preview
    if ($LASTEXITCODE -ne 0 -or $validation -notmatch '(?m)^valid:\s*true\s*$' -or $validation -notmatch 'TitleScreen\.unity' -or $validation -notmatch 'SampleScene\.unity') {
        throw 'The Windows scene preflight failed. No build was submitted.'
    }
    $queued = & $UnityCli @task --confirm true
    Write-Output $queued
    if ($LASTEXITCODE -ne 0 -or ($queued -join [Environment]::NewLine) -notmatch '(?m)^buildId:\s*(build_[a-zA-Z0-9_-]+)') {
        throw 'No build ID received. Check the editor build status before submitting another build.'
    }
    $id = $Matches[1]
    $reportPath = Join-Path $project 'Temp\pipeline_build_report.json'
    $watch = [Diagnostics.Stopwatch]::StartNew()
    $report = $null
    do {
        if (Test-Path -LiteralPath $reportPath -PathType Leaf) {
            try { $report = Get-Content -Raw -Encoding UTF8 -LiteralPath $reportPath | ConvertFrom-Json } catch { $report = $null }
            if ($report.buildId -eq $id -and $report.status -in @('completed','failed','cancelled')) { break }
        }
        Start-Sleep -Seconds 2
    } while ($watch.Elapsed.TotalSeconds -lt $TimeoutSeconds)
    if ($report.buildId -ne $id -or $report.status -notin @('completed','failed','cancelled')) {
        throw "No final report for $id yet. Check with unity command --port $EditorPort build status --id $id"
    }
    if ($report.failed -or $report.result -ne 'Succeeded' -or $report.totalErrors -gt 0) { throw "Build $id failed. See $reportPath" }
    Write-Output "Build $id completed with $($report.totalWarnings) warnings."
} else {
$log = Join-Path $project 'Logs\HiddenVillage-Windows.log'
$null = New-Item -Path (Join-Path $project 'Logs') -ItemType Directory -Force
& $UnityCli --non-interactive --json build $project --target StandaloneWindows64 --execute-method HiddenVillage.EditorTools.HVWorldBuild.BuildWindows --editor-path $editor --log-file $log --timeout $TimeoutSeconds --no-tail
if ($LASTEXITCODE -ne 0) { throw "Unity build stopped with exit code $LASTEXITCODE. See $log" }
}
$build = Join-Path $project 'Builds\MistJourney-HiddenVillage'
$game = Join-Path $build 'MistJourney.exe'
if (-not (Test-Path -LiteralPath $game -PathType Leaf)) { throw 'Missing Windows executable.' }
Test-VillageCells (Join-Path $build 'MistJourney_Data\StreamingAssets\HV_Assembled')
foreach ($file in @('Rain.json','Meadow.json')) {
    $source = Join-Path $project "HV_Assembled\WeatherTiles\$file"
    $packed = Join-Path $build "MistJourney_Data\StreamingAssets\HV_Assembled\WeatherTiles\$file"
    if ((Get-HiddenVillageDigest $source) -ne (Get-HiddenVillageDigest $packed)) { throw "Stale $file in build." }
}
$playerAssembly = Join-Path $build 'MistJourney_Data\Managed\Assembly-CSharp.dll'
$symbols = [Text.Encoding]::ASCII.GetString([IO.File]::ReadAllBytes($playerAssembly))
foreach ($key in @('HVBiomes','HVRainMap','AccessPriority','Throughfall','SplashCount','LeafDropCount')) {
    if (-not $symbols.Contains($key)) { throw "Missing $key in player assembly." }
}
Write-Output 'Verified new village assembly, 195 meadow and 195 rain cells.'
$python = Get-Command python.exe -ErrorAction SilentlyContinue
if ($python -and $python.Source -notmatch '\\WindowsApps\\python.exe$') {
    & $python.Source -B -X utf8 (Join-Path $project 'SourceAssets\HiddenVillage\CheckPlayer.py')
    if ($LASTEXITCODE -ne 0) { throw 'Full streaming or resource verification failed. Review the preceding output.' }
} else {
    Write-Warning 'Full resource hashing needs the local Python used for the original archive import.'
}
Write-Output "Verified Windows game at $game"

