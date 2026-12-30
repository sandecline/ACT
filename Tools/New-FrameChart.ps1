# 从独立版逐帧记录重建每秒分布。读写均使用 UTF-8，坐标统一用小数点。
param([Parameter(Mandatory)][string]$Directory)
$ErrorActionPreference = 'Stop'
chcp 65001 | Out-Null
[Console]::OutputEncoding = [System.Text.UTF8Encoding]::new($false)
$culture = [Globalization.CultureInfo]::InvariantCulture
$run = Get-Content -LiteralPath (Join-Path $Directory 'PlayerRun.json') -Encoding UTF8 -Raw | ConvertFrom-Json
$data = $run.sustained
if (-not $run.passed -or $data.seconds -lt 180) { throw '持续采样未完成。' }
$elapsed = 0.0
$count = 0
$buckets = @{}
$rows = Import-Csv -LiteralPath (Join-Path $Directory 'FrameIntervals.csv') -Encoding UTF8
foreach ($row in $rows) {
    $count++
    $ms = [double]::Parse($row.intervalMs, $culture)
    if ($ms -le 0 -or [int]$row.frame -ne $count) { throw "帧序号或采样时间无效 $count" }
    # 按帧起点归组，最后一帧在第 180 秒末附近结束。
    $key = [int][Math]::Floor($elapsed / 1000)
    if (-not $buckets.ContainsKey($key)) { $buckets[$key] = [Collections.Generic.List[double]]::new() }
    $buckets[$key].Add($ms)
    $elapsed += $ms
}
if ($count -ne $data.frames -or [Math]::Abs($elapsed / 1000 - $data.seconds) -gt 0.0001) {
    throw '逐帧记录与运行报告不一致。'
}

$series = foreach ($i in ($buckets.Keys | Sort-Object)) {
    $frames = $buckets[$i]
    $frames.Sort()
    [pscustomobject]@{ t=$i; mid=$frames[[Math]::Ceiling($frames.Count * 0.5) - 1]
        high=$frames[[Math]::Ceiling($frames.Count * 0.95) - 1]; peak=$frames[-1] }
}
$upper = [Math]::Max(20.0, [Math]::Ceiling($data.maximumMs))
$lower = [Math]::Min(14.0, [Math]::Floor(($series.mid | Measure-Object -Minimum).Minimum))
function Format-ChartNumber([double]$x) { $x.ToString('0.##', $culture) }
function Get-ChartX([double]$t) { Format-ChartNumber (88 + $t * 1020 / $data.seconds) }
function Get-ChartY([double]$ms) { Format-ChartNumber (462 - 300 * ($ms - $lower) / ($upper - $lower)) }
$phaseX = Get-ChartX $data.secondAt
$grid = for ($i=0; $i -le 6; $i++) {
    $value = $lower + $i * ($upper - $lower) / 6
    $y = Get-ChartY $value
    $x = Get-ChartX ($i * 30)
    '<path d="M88 {0}H1108" stroke="#294353"/><text x="74" y="{0}" text-anchor="end" dy="5">{1}</text><text x="{2}" y="490" text-anchor="middle">{3}</text>' -f $y,(Format-ChartNumber $value),$x,($i * 30)
}
$lines = foreach ($pair in @(@('peak','#f2bc77'),@('high','#839bee'),@('mid','#62dfc4'))) {
    $points = foreach ($b in $series) { (Get-ChartX ($b.t + 0.5)) + ',' + (Get-ChartY $b.($pair[0])) }
    '<polyline stroke="{0}" stroke-width="2.1" fill="none" points="{1}"/>' -f $pair[1],($points -join ' ')
}
$fps = Format-ChartNumber ($count * 1000 / $elapsed)
$chart = @"
<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 1180 568" width="1180" height="568" role="img" aria-labelledby="title desc">
<title id="title">普通挑战三分钟运行采样</title>
<desc id="desc">横轴为实测秒数，纵轴为帧间隔毫秒。每秒聚合中位数、95 分位和最慢一帧。</desc>
<rect width="1180" height="568" rx="18" fill="#0d1b25"/>
<g font-family="Microsoft YaHei, sans-serif" font-size="15" fill="#abc2ce">
<text x="54" y="54" fill="white" font-size="28" font-weight="bold">双阶段首领战　·　逐秒帧间隔</text>
<text x="54" y="90">1920 × 1080　 /　目标 60 FPS　 /　$count 帧　 /　实测 $fps FPS</text>
<text x="1108" y="53" text-anchor="end" font-size="20" fill="#f2bc77">最慢一帧　$(Format-ChartNumber $data.maximumMs) ms</text>
<text x="798" y="90" fill="#62dfc4">━ 中位数</text><text x="916" y="90" fill="#839bee">━ P95</text><text x="1016" y="90" fill="#f2bc77">━ 最大值</text>
<text x="52" y="140">毫秒</text>
$($grid -join [Environment]::NewLine)
<path stroke="#67818c" stroke-dasharray="5 5" d="M88 $(Get-ChartY (1000/60))H1108"/>
<path stroke="#a6b6c1" stroke-dasharray="5 5" d="M$phaseX 153V462"/>
<text x="$phaseX" y="139" text-anchor="middle">第二阶段　$(Format-ChartNumber $data.secondAt) 秒</text>
$($lines -join [Environment]::NewLine)
<text x="1135" y="490">秒</text>
<text x="54" y="539">Windows 开发版 · 双骨架 · 模拟输入与补血，包含转阶段干预。虚线水平基准为 16.67 ms。</text>
</g></svg>
"@
[IO.File]::WriteAllText((Join-Path $Directory 'FrameTiming.svg'),$chart,[Text.UTF8Encoding]::new($false))
