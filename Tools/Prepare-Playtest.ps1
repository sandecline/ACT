# 从已通过独立进程验证的构建制作本地演示目录，不覆盖旧版本和用户改过的配置。
param([Parameter(Mandatory)][string]$EvidenceDirectory)
$ErrorActionPreference = 'Stop'
chcp 65001 | Out-Null
[Console]::OutputEncoding = [Text.UTF8Encoding]::new($false)
$root = Split-Path -Parent $PSScriptRoot
$evidence = (Resolve-Path -LiteralPath $EvidenceDirectory).Path
$checks = Get-Content -LiteralPath (Join-Path $evidence 'FileChecks.json') -Raw -Encoding UTF8 | ConvertFrom-Json
$report = @(Get-ChildItem -LiteralPath $evidence -File -Filter 'Combat-*-BuildResult.json')
if ($report.Count -ne 1) { throw '需要一份构建记录。' }
$build = Get-Content -LiteralPath $report[0].FullName -Raw -Encoding UTF8 | ConvertFrom-Json
$exe = (Resolve-Path -LiteralPath $build.outputPath).Path
$inputFolder = Split-Path -Parent $exe
$builds = (Resolve-Path -LiteralPath (Join-Path $root 'Builds/Windows')).Path
if ($checks.graybox -or -not $checks.restored -or $checks.exitCode -ne 0 -or $checks.relaunchExit -ne 0 -or
    $checks.buildGuid -ne $build.buildGuid -or $build.result -ne 'Succeeded' -or
    (Split-Path -Parent $inputFolder) -ne $builds -or $exe -notlike '*\UnityARPG.exe' -or
    $build.milestone -notmatch '^Combat-C\d+[a-z]$') { throw '请选择同一工程中验证通过的骨架版证据目录。' }
foreach ($reportName in 'PlayerRun.json','Relaunch.json') {
    $run = Get-Content -LiteralPath (Join-Path $evidence $reportName) -Encoding UTF8 -Raw | ConvertFrom-Json
    if (-not $run.passed -or $run.buildGuid -ne $build.buildGuid) { throw "验证未通过 $reportName" }
}
$expected = @{
    'UnityARPG.exe' = $checks.exeSha256
    'UnityARPG_Data/Managed/UnityARPG.Runtime.dll' = $checks.runtimeSha256
}
foreach ($prop in $checks.configSha256.PSObject.Properties) {
    if ($prop.Name -notmatch '^[A-Za-z]+$') { throw '配置名称无效。' }
    $expected["UnityARPG_Data/StreamingAssets/Config/$($prop.Name).json"] = $prop.Value
}
function Confirm-PlaytestFiles([string]$Folder) {
    foreach ($item in $expected.Keys) {
        if ((Get-FileHash -LiteralPath (Join-Path $Folder $item)).Hash -ne $expected[$item]) {
            throw "检测到文件与验证时不同，保留原件 $item"
        }
    }
}
Confirm-PlaytestFiles $inputFolder
$stamp = Get-Date -Format 'yyyyMMdd-HHmmss-fff'
$dest = Join-Path $builds "Playtest-$($build.milestone)-$stamp"
New-Item -ItemType Directory -Path $dest | Out-Null
foreach ($entry in (Get-ChildItem -LiteralPath $inputFolder)) {
    if ($entry.Name -like '*_DoNotShip') { continue }
    Copy-Item -LiteralPath $entry.FullName -Destination $dest -Recurse
}
Copy-Item -LiteralPath (Join-Path $root 'Docs/试玩说明.txt') -Destination $dest
$launcher = '@echo off' + "`r`n" + 'start "" "%~dp0UnityARPG.exe" -unityarpg-graybox' + "`r`n"
[IO.File]::WriteAllText((Join-Path $dest 'Graybox.cmd'), $launcher, [Text.UTF8Encoding]::new($false))
Confirm-PlaytestFiles $dest
Write-Output $dest
