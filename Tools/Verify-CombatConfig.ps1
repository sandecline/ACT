# 在新构建的独立副本上改值，保持原始构建和工程配置不变。
param([switch]$Graybox, [string]$CompareTo, [switch]$Sustained)
if ($Sustained -and ($Graybox -or $CompareTo)) { throw 'Sustained measurement requires the default appearance.' }
$ErrorActionPreference = 'Stop'
chcp 65001 | Out-Null
[Console]::OutputEncoding = [System.Text.UTF8Encoding]::new($false)
$root = Split-Path -Parent $PSScriptRoot
$report = Join-Path $root 'Logs/Combat-C16c-BuildResult.json'
$build = Get-Content -LiteralPath $report -Encoding UTF8 -Raw | ConvertFrom-Json
$source = (Resolve-Path -LiteralPath $build.outputPath).Path
$builds = (Resolve-Path -LiteralPath (Join-Path $root 'Builds/Windows')).Path
if ($build.result -ne 'Succeeded' -or $build.milestone -ne 'Combat-C16c' -or
    $source -notlike "$builds\UnityARPG-*\UnityARPG.exe" -or $build.buildGuid -notmatch '^[a-fA-F0-9]{32}$') {
    throw 'Expected a local Combat-C16c Windows build.'
}

$id = 'Combat-C16c-' + $build.buildGuid + '-' + (Get-Date -Format 'yyyyMMdd-HHmmss-fff')
$work = Join-Path $root "Logs/$id"
New-Item -ItemType Directory -Path $work | Out-Null
$copy = Join-Path $work 'Player'
Copy-Item -LiteralPath (Split-Path -Parent $source) -Destination $copy -Recurse
$exe = Join-Path $copy 'UnityARPG.exe'
$runtime = Join-Path $copy 'UnityARPG_Data/Managed/UnityARPG.Runtime.dll'
$config = Join-Path $copy 'UnityARPG_Data/StreamingAssets/Config'
$original = @{}
$hashes = [ordered]@{}
foreach ($name in 'PlayerAttack', 'PlayerDodge', 'EnemyAttack', 'Player', 'Defense', 'FightingSpirit', 'Healing') {
    $path = Join-Path $config "$name.json"
    $asset = Join-Path $root "Assets/StreamingAssets/Config/$name.json"
    $hashes[$name] = (Get-FileHash -LiteralPath $path).Hash
    if ($hashes[$name] -ne (Get-FileHash -LiteralPath $asset).Hash) { throw "Unexpected packaged file $name" }
    $original[$name] = Get-Content -LiteralPath $path -Raw -Encoding UTF8
}
$exeHash = (Get-FileHash -LiteralPath $exe).Hash
$dllHash = (Get-FileHash -LiteralPath $runtime).Hash
$log = Join-Path $work 'Player.log'
$arguments = "-batchmode -screen-fullscreen 0 -screen-width 1280 -screen-height 720 -unityarpg-validate-config -validationOutput ""$work"" -logFile ""$log"""
if ($Sustained) {
    # 独立进程连续运行，避免截图、改配置或其他验证在取样期间争用图形设备。
    $arguments = $arguments.Replace('1280 -screen-height 720', '1920 -screen-height 1080') + ' -unityarpg-sustain'
    $probe = Start-Process -FilePath $exe -ArgumentList $arguments -WorkingDirectory $copy -WindowStyle Hidden -PassThru
    Write-Output "Sustained $work PID $($probe.Id)"
    if (-not $probe.WaitForExit(280000) -or $probe.ExitCode -ne 0) { throw "Sustained run failed. See $work" }
    $metrics = Join-Path $work 'PlayerRun.json'
    $csvPath = Join-Path $work 'FrameIntervals.csv'
    $run = Get-Content -LiteralPath $metrics -Raw -Encoding UTF8 | ConvertFrom-Json
    $data = $run.sustained
    if (-not $run.passed -or $run.buildGuid -ne $build.buildGuid -or $data.seconds -lt 180 -or
        $data.frames -ne (Import-Csv -LiteralPath $csvPath -Encoding UTF8 | Measure-Object).Count -or
        $data.secondAt -le 0 -or $data.playerAttacks -le 0 -or $data.bossAttacks -le 0 -or
        $dllHash -ne (Get-FileHash -LiteralPath $runtime).Hash -or
        $exeHash -ne (Get-FileHash -LiteralPath $exe).Hash) { throw "Sustained report mismatch. See $work" }
    $evidence = Join-Path $root "Docs/Evidence/$id-Sustained"
    New-Item -ItemType Directory -Path $evidence | Out-Null
    Copy-Item -LiteralPath $metrics,$csvPath,$report -Destination $evidence
    & (Join-Path $PSScriptRoot 'New-FrameChart.ps1') -Directory $evidence
    Write-Output "PASS $($data.frames) frames $evidence"
    return
}
if ($Graybox) { $arguments += ' -unityarpg-graybox' }
# 只在默认骨架构建做一次直道测量，主流程继续使用固定步长对照。
if (-not $Graybox) {
    $motion = Join-Path $work 'Movement'
    New-Item -ItemType Directory -Path $motion | Out-Null
    $motionArgs = $arguments.Replace($work, $motion).Replace('1280 -screen-height 720', '1920 -screen-height 1080') + ' -unityarpg-measure-motion'
    $probe = Start-Process -FilePath $exe -ArgumentList $motionArgs -WorkingDirectory $copy -WindowStyle Hidden -PassThru
    if (-not $probe.WaitForExit(90000) -or $probe.ExitCode -ne 0) { throw "Movement failed. See $motion" }
    $movement = Get-Content -LiteralPath (Join-Path $motion 'PlayerRun.json') -Raw -Encoding UTF8 | ConvertFrom-Json
    if (-not $movement.passed -or $movement.buildGuid -ne $build.buildGuid -or $movement.samples.Count -ne 6 -or
        $movement.screenWidth -ne 1920 -or $movement.screenHeight -ne 1080) { throw "Invalid movement run. See $motion" }
}
$player = Start-Process -FilePath $exe -ArgumentList $arguments -WorkingDirectory $copy -WindowStyle Hidden -PassThru
$utf8 = [System.Text.UTF8Encoding]::new($false)
Write-Output "Run $work PID $($player.Id)"

function Write-CombatProbeFiles($attack, $dodge, $enemy, $resources, $defense, $spirit, $healing) {
    [System.IO.File]::WriteAllText((Join-Path $config 'PlayerAttack.json'), $attack, $utf8)
    [System.IO.File]::WriteAllText((Join-Path $config 'PlayerDodge.json'), $dodge, $utf8)
    [System.IO.File]::WriteAllText((Join-Path $config 'EnemyAttack.json'), $enemy, $utf8)
    [System.IO.File]::WriteAllText((Join-Path $config 'Player.json'), $resources, $utf8)
    [System.IO.File]::WriteAllText((Join-Path $config 'Defense.json'), $defense, $utf8)
    [System.IO.File]::WriteAllText((Join-Path $config 'FightingSpirit.json'), $spirit, $utf8)
    [System.IO.File]::WriteAllText((Join-Path $config 'Healing.json'), $healing, $utf8)
}

try {
    foreach ($step in 1..4) {
        $signal = Join-Path $work "step-$step"
        $deadline = [DateTime]::UtcNow.AddSeconds(60)
        while (-not (Test-Path -LiteralPath "$signal.ready")) {
            if ($player.HasExited -or [DateTime]::UtcNow -gt $deadline) { throw "Step $step failed. See $log" }
            Start-Sleep -Milliseconds 100
        }
        # 第二轮故意混入旧版敌人参数，第三轮只修复该文件。
        switch ($step) {
            1 { Write-CombatProbeFiles '{"revision":1,"light1":{"damage":17}}' '{"revision":1,"distance":2}' '{"revision":1,"damage":7}' '{"revision":1}' '{"revision":1}' '{"revision":1,"light1":100}' '{"revision":1,"uses":2}' }
            2 { Write-CombatProbeFiles '{"revision":2,"light1":{"damage":23}}' '{"revision":2,"distance":4}' '{"revision":1,"damage":55}' '{"revision":2}' '{"revision":2}' '{"revision":2,"light1":250}' '{"revision":2}' }
            3 { [System.IO.File]::WriteAllText((Join-Path $config 'EnemyAttack.json'), '{"revision":2,"damage":11}', $utf8) }
            4 { Write-CombatProbeFiles $original.PlayerAttack $original.PlayerDodge $original.EnemyAttack $original.Player $original.Defense $original.FightingSpirit $original.Healing }
        }
        [System.IO.File]::WriteAllText("$signal.written", 'ok', $utf8)
    }
    if (-not $player.WaitForExit(60000) -or $player.ExitCode -ne 0) { throw "Player failed. See $log" }
}
finally {
    Write-CombatProbeFiles $original.PlayerAttack $original.PlayerDodge $original.EnemyAttack $original.Player $original.Defense $original.FightingSpirit $original.Healing
}

$resultPath = Join-Path $work 'PlayerRun.json'
$result = Get-Content -LiteralPath $resultPath -Raw -Encoding UTF8 | ConvertFrom-Json
if (-not $result.passed -or -not $result.configValidated -or $result.encounterResets -ne 4 -or
    $result.buildGuid -ne $build.buildGuid -or $exeHash -ne (Get-FileHash -LiteralPath $exe).Hash -or
    $dllHash -ne (Get-FileHash -LiteralPath $runtime).Hash) { throw "Failed identity or validation check. See $work" }
foreach ($name in $hashes.Keys) {
    if ((Get-FileHash -LiteralPath (Join-Path $config "$name.json")).Hash -ne $hashes[$name]) { throw "$name not restored" }
}
# 使用同一独立副本重新启动，验证真实设置页写入的按键可以跨进程恢复。
$relaunch = Join-Path $work 'Relaunch'
New-Item -ItemType Directory -Path $relaunch | Out-Null
$again = $arguments.Replace($work, $relaunch) + ' -unityarpg-heal-relaunch -unityarpg-boss'
# 固定两套表现的采样分辨率，避免把分辨率差异计入骨架开销。
$again = $again.Replace('1280 -screen-height 720', '1920 -screen-height 1080')
$retest = Start-Process -FilePath $exe -ArgumentList $again -WorkingDirectory $copy -WindowStyle Hidden -PassThru
if (-not $retest.WaitForExit(60000) -or $retest.ExitCode -ne 0) { throw "Relaunch failed. See $relaunch" }
$readback = Get-Content -LiteralPath (Join-Path $relaunch 'PlayerRun.json') -Raw -Encoding UTF8 | ConvertFrom-Json
if (-not $readback.passed -or -not $readback.configValidated -or $readback.buildGuid -ne $build.buildGuid) {
    throw "Relaunch identity or validation failed. See $relaunch"
}
if (($readback.challengeFrames.requestedFps -join ',') -ne '30,60,120' -or
    @($readback.challengeFrames | Where-Object {
        $_.width -ne 1920 -or $_.height -ne 1080 -or $_.frames -lt 2 -or $_.realSeconds -lt 2 -or
        $_.measuredFps -le 0 -or $_.p95Ms -le 0 -or $_.maximumMs -lt $_.p95Ms
    }).Count -gt 0) { throw "Invalid challenge frame samples. See $relaunch" }
$evidence = Join-Path $root "Docs/Evidence/$id"
New-Item -ItemType Directory -Path $evidence | Out-Null
Copy-Item -LiteralPath $report,$resultPath -Destination $evidence
if (-not $Graybox) {
    Copy-Item -LiteralPath (Join-Path $motion 'PlayerRun.json') -Destination (Join-Path $evidence 'Movement.json')
    Copy-Item -LiteralPath (Join-Path $motion 'LockedView.png') -Destination $evidence
}
Copy-Item -LiteralPath (Join-Path $relaunch 'PlayerRun.json') -Destination (Join-Path $evidence 'Relaunch.json')
Copy-Item -LiteralPath (Join-Path $relaunch 'Rebound.png') -Destination $evidence
foreach ($frame in 'Controls','BossWaiting','BossApproach','BossStrike','BossImpact','BossReturn','BossRecovery','BossParry','BossGuard','BossCounter','BossRetreat','BossCleave','BossDelayed','BossAwakening','BossSecond','Difficulty','Challenge','KnightFall','Victory','History') {
    Copy-Item -LiteralPath (Join-Path $relaunch "$frame.png") -Destination $evidence -ErrorAction Stop
}
$records = Join-Path $relaunch 'BattleRecords'
$json = @(Get-ChildItem -LiteralPath $records -Filter '*.json')
$csv = @(Get-ChildItem -LiteralPath $records -Filter '*.csv')
if ($json.Count -ne 1 -or $csv.Count -ne 1) { throw "Expected one record and one CSV. See $records" }
$battle = Get-Content -LiteralPath $json[0].FullName -Encoding UTF8 -Raw | ConvertFrom-Json
$rows = @(Import-Csv -LiteralPath $csv[0].FullName -Encoding UTF8)
if ($rows.Count -ne 1 -or $rows[0].id -ne $battle.id -or $battle.mode -ne 'Validation' -or
    $battle.outcome -ne 'Victory' -or $battle.difficulty -ne 'Hard' -or $battle.damageDealt -ne 3200 -or
    [double]$rows[0].damageDealt -ne $battle.damageDealt) { throw "Challenge result mismatch. See $records" }
Copy-Item -LiteralPath $records -Destination $evidence -Recurse
$bossSample = @($readback.checks -match '^C16c (Boss|Guard|Branch) ')
if ($bossSample.Count -ne 3 -or $readback.encounterResets -ne 1) { throw "Missing boss result. See $relaunch" }
foreach ($frame in 'Drink','FocusPaused','Healed','Binding','Cut','Light1','Light2','Light3','Light4','Ready','Draw','NormalIai','Charge1','Charge2','Charge3','Flash','Cross','Trace','TraceReturn','Interrupt','Run','Dodge','Training','Modes') {
    Copy-Item -LiteralPath (Join-Path $work "$frame.png") -Destination $evidence -ErrorAction Stop
}
$identity = [ordered]@{ buildGuid = $build.buildGuid; exitCode = $player.ExitCode; exeSha256 = $exeHash; graybox = [bool]$Graybox
    relaunchExit = $retest.ExitCode; relaunchChecks = $readback.checks.Count; runtimeSha256 = $dllHash; configSha256 = $hashes; restored = $true }
if ($CompareTo) {
    $other = Get-Content -LiteralPath (Join-Path $CompareTo 'FileChecks.json') -Encoding UTF8 -Raw | ConvertFrom-Json
    $run = Get-Content -LiteralPath (Join-Path $CompareTo 'PlayerRun.json') -Encoding UTF8 -Raw | ConvertFrom-Json
    $bossRun = Get-Content -LiteralPath (Join-Path $CompareTo 'Relaunch.json') -Encoding UTF8 -Raw | ConvertFrom-Json
    if (-not $bossRun.passed -or ($bossSample -join "`n") -cne (($bossRun.checks -match '^C16c (Boss|Guard|Branch) ') -join "`n")) {
        throw "Boss comparison failed. See $relaunch"
    }
    $samples = @($result.checks -like 'C16c *')
    if (-not $run.passed -or -not $other.restored -or $other.graybox -eq $identity.graybox -or
        $other.buildGuid -ne $build.buildGuid -or $other.runtimeSha256 -ne $dllHash -or $other.exeSha256 -ne $exeHash -or
        $samples.Count -lt 10 -or ($samples -join "`n") -cne (($run.checks -like 'C16c *') -join "`n")) {
        throw "Appearance comparison failed. See $work"
    }
    foreach ($name in $hashes.Keys) {
        if ($other.configSha256.$name -ne $hashes[$name]) { throw "Different baseline for $name" }
    }
    $identity.comparedWith = Split-Path -Leaf $CompareTo
    $identity.matchingSamples = $samples.Count
    $identity.bossSample = $bossSample
}
[System.IO.File]::WriteAllText((Join-Path $evidence 'FileChecks.json'), ($identity | ConvertTo-Json), $utf8)
Write-Output "PASS $($result.checks.Count) + $($readback.checks.Count) checks $evidence"
