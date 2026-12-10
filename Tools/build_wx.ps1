param(
    [string]$TuanjieExe = "C:\Program Files\Tuanjie\Hub\Editor\2022.3.62t20\Editor\Tuanjie.exe",
    [ValidatePattern('^[a-zA-Z0-9_-]+$')][string]$Env = "dev",
    [string]$AppId = "touristappid",
    [switch]$CheckSize,
    [double]$MaxFirstPkgMB = 4.0,
    [double]$MaxWasmPkgMB = 10.0
)
$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
$client = Join-Path $root "Client"
$build = Join-Path $root "Build"
$work = Join-Path $build "RailWxProject"
$output = Join-Path $build "WeChatMiniGame_$Env"
if (!(Test-Path -LiteralPath $TuanjieExe -PathType Leaf)) { throw "Missing Tuanjie 1.11.3 with MiniGame support: $TuanjieExe" }
python (Join-Path $root "Config/gen.py") --validate
if ($LASTEXITCODE) { exit $LASTEXITCODE }
python (Join-Path $root "Tools/check_asmdef.py")
if ($LASTEXITCODE) { exit $LASTEXITCODE }
New-Item -ItemType Directory -Force -Path $work | Out-Null

# Track copied source files separately from UPM caches and SDK-generated settings.
$inventory = Join-Path $work "source-files.txt"
$current = [Collections.Generic.HashSet[string]]::new([StringComparer]::OrdinalIgnoreCase)
foreach ($folder in 'Assets','ProjectSettings','Packages') {
    foreach ($file in (Get-ChildItem (Join-Path $client $folder) -Recurse -File)) {
        $relative = $file.FullName.Substring($client.Length+1)
        [void]$current.Add($relative)
        $dest = Join-Path $work $relative
        if ($relative -in 'Packages\manifest.json','Packages\packages-lock.json') { continue }
        if ($relative -eq 'ProjectSettings\ProjectVersion.txt' -and (Test-Path -LiteralPath $dest)) { continue }
        $old = Get-Item -LiteralPath $dest -ErrorAction SilentlyContinue
        if (!$old -or $old.Length -ne $file.Length -or $file.LastWriteTimeUtc -gt $old.LastWriteTimeUtc) {
            [IO.Directory]::CreateDirectory((Split-Path -Parent $dest)) | Out-Null
            Copy-Item -LiteralPath $file.FullName -Destination $dest -Force
        }
    }
}
if (Test-Path -LiteralPath $inventory) {
    foreach ($relative in [IO.File]::ReadAllLines($inventory)) {
        $dest = [IO.Path]::GetFullPath((Join-Path $work $relative))
        if (!$current.Contains($relative) -and $dest.StartsWith($work+'\',[StringComparison]::OrdinalIgnoreCase) -and (Test-Path -LiteralPath $dest -PathType Leaf)) {
            Remove-Item -LiteralPath $dest
        }
    }
}
[IO.File]::WriteAllLines($inventory,[string[]]$current)
$manifest = Get-Content -Raw (Join-Path $client 'Packages/manifest.json') | ConvertFrom-Json
# The flight scene uses the built-in render pipeline and UGUI. Keep the
# standalone editor's unused URP/TMP tooling out of the 1.11 player build.
$manifest.dependencies.PSObject.Properties.Remove('com.unity.render-pipelines.universal')
$manifest.dependencies.PSObject.Properties.Remove('com.unity.textmeshpro')
$manifest.dependencies | Add-Member NoteProperty 'com.qq.weixin.minigame' 'https://github.com/wechat-miniprogram/minigame-tuanjie-transform-sdk.git#d6532c781be49eb3e6ce1673d863ff48fc98f5bb' -Force
$manifest.dependencies | Add-Member NoteProperty 'com.unity.instantgame' '1.2.2' -Force
[IO.Directory]::CreateDirectory((Join-Path $work 'Packages')) | Out-Null
[IO.File]::WriteAllText((Join-Path $work 'Packages/manifest.json'),($manifest | ConvertTo-Json -Depth 12))
$env:LEIDIAN_WX_OUTPUT = $output
$env:LEIDIAN_WX_APPID = $AppId
$log = Join-Path $build "rail-wx-build-$Env.log"
& $TuanjieExe -batchmode -nographics -quit -accept-apiupdate -projectPath $work -buildTarget WeixinMiniGame -minigamesubplatform weixin -executeMethod RailWeChatExport.Build -logFile $log | Out-Host
if ($LASTEXITCODE) { throw "WeChat export failed. See $log" }
$game = Join-Path $output 'minigame'
$config = Get-Content -Raw -LiteralPath (Join-Path $game 'game.json') | ConvertFrom-Json
$project = Get-Content -Raw -LiteralPath (Join-Path $game 'project.config.json') | ConvertFrom-Json
if ($config.deviceOrientation -notmatch '^landscape' -or $project.appid -ne $AppId -or !(Test-Path (Join-Path $game 'game.js'))) { throw 'Incomplete export or incorrect target settings' }
$files = Get-ChildItem -LiteralPath $game -Recurse -File
$wasm = $files | Where-Object { $_.Name -match '\.wasm(\.br)?$' } | Measure-Object Length -Sum
if (!$wasm.Count) { throw 'Missing executable WASM subpackage' }
$data = Get-ChildItem -LiteralPath (Join-Path $game 'data-package') -Filter '*.data.bin' -File | Measure-Object Length -Sum
if (!$data.Count -or !$data.Sum) { throw 'Missing local scene data. CDN-free development export cannot boot.' }
$mainBytes = 0L
$subRoots = @($config.subpackages | ForEach-Object { $_.root.TrimEnd('/','\') })
$ignoreSuffix = @($project.packOptions.ignore | Where-Object type -eq 'suffix' | ForEach-Object value)
foreach ($f in $files) {
    $rel = $f.FullName.Substring($game.Length+1)
    if (($rel.Split('\')[0] -in $subRoots) -or $rel -in 'project.config.json','project.private.config.json') { continue }
    if ($ignoreSuffix | Where-Object { $rel.EndsWith($_) }) { continue }
    $mainBytes += $f.Length
}
Write-Host ("Landscape export {0}; main {1:N2} MiB, WASM {2:N2} MiB" -f $game,($mainBytes/1MB),($wasm.Sum/1MB))
if ($CheckSize -and ($mainBytes -gt $MaxFirstPkgMB*1MB -or $wasm.Sum -gt $MaxWasmPkgMB*1MB)) { throw 'Package budget exceeded' }

