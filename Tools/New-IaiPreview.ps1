# 在 PlayMode 的 -captureIai 输出目录中生成离线对照页，原始截图保持不变。
param([Parameter(Mandatory)][string]$Directory)
$ErrorActionPreference = 'Stop'
chcp 65001 | Out-Null
[Console]::OutputEncoding = [System.Text.UTF8Encoding]::new($false)
$root = (Resolve-Path -LiteralPath (Join-Path $Directory 'Iai')).Path
$counts = foreach ($level in 1..3) {
    $frames = @(Get-ChildItem -LiteralPath (Join-Path $root "Level$level") -Filter '*.png' -File | Sort-Object Name)
    if ($frames.Count -lt 2) { throw "第 $level 阶缺少逐帧截图" }
    for ($i = 0; $i -lt $frames.Count; $i++) {
        if ($frames[$i].Name -ne ('{0:D3}.png' -f $i)) { throw "第 $level 阶第 $i 帧不存在" }
    }
    $frames.Count
}
$page = @'
<!doctype html>
<html lang="zh-CN">
<meta charset="utf-8">
<meta name="viewport" content="width=device-width, initial-scale=1">
<title>太刀 · 三阶居合动作对照</title>
<style>
*{box-sizing:border-box}body{margin:0;background:#0a1017;color:#f1eee8;font:16px/1.65 "Segoe UI","Microsoft YaHei",sans-serif}
main{max-width:1550px;margin:auto;padding:clamp(22px,4vw,60px)}h1,h2,p{margin:0}
h1{font:600 clamp(30px,4vw,58px)/1.4 Georgia,"STSong","SimSun",serif;letter-spacing:.06em}
small,output{font:600 13px Consolas,monospace;color:#edc583;letter-spacing:.08em}
p,footer{color:#9dafc0}section{display:grid;grid-template-columns:repeat(3,1fr);gap:14px;margin:28px 0 20px}
article{overflow:hidden;border:1px solid #31404f;border-radius:10px;background:#121c27;--ink:#ffb970}
article:nth-child(2){--ink:#71c9ff}article:nth-child(3){--ink:#ffe099}
h2,article p{padding:16px 18px 0}h2{color:var(--ink);font-size:25px;display:flex;justify-content:space-between;align-items:center}
h2 span{color:#c0cedc;font:14px "Microsoft YaHei",sans-serif}img{display:block;width:100%;aspect-ratio:5/3;object-fit:contain}
article p{border-top:1px solid #253344;padding-bottom:16px;font-size:15px;color:#c0cedc}
nav{display:flex;gap:10px;align-items:center;flex-wrap:wrap}
button,select{font:inherit;font-size:15px;background:#182633;border:1px solid #344b60;color:#f1eee8;padding:8px 15px;border-radius:6px;cursor:pointer}
button:hover,select:hover{border-color:#f6c174}#play{min-width:102px;background:#edc583;color:#131b25;font-weight:bold}
input{width:100%;margin:0 0 18px;accent-color:#edc583;cursor:pointer}output{margin-left:auto;font-size:16px}
footer{font-size:14px;border-top:1px solid #253344;margin-top:28px;padding-top:18px}
@media(max-width:780px){section{grid-template-columns:1fr}output{margin:0}main{padding:18px}}
</style>
<main>
<small>UNITY ARPG　 /　60 FPS　 /　PLAYMODE</small>
<h1>太刀 · 三阶居合</h1>
<p>从松开重击后同步播放。观察刀尖、脚步和回鞘，先完成的动作停在末帧。</p>
<section>
<article><h2>一闪 <span>一阶　·　100 战意</span></h2><img alt="一闪横斩"><p>由左向右横切，越过中线后收势。</p></article>
<article><h2>断月 <span>二阶　·　200 战意</span></h2><img alt="断月交错双斩"><p>右上挑斩，翻腕压刀，再撩回左上。两刀只结算一次。</p></article>
<article><h2>无痕 <span>三阶　·　300 战意</span></h2><img alt="无痕突进回鞘"><p>低身突进，留下两道身影。定势回鞘，再恢复持刀。</p></article>
</section>
<input id="seek" type="range" min="0" step="1" value="0" aria-label="选择画面">
<nav aria-label="播放控制">
<button id="play">从头播放</button><button id="prev">上一帧</button><button id="next">下一帧</button>
<select id="speed" aria-label="速度"><option value=".125">⅛ 倍速</option><option value=".25" selected>¼ 倍速</option><option value=".5">½ 倍速</option><option value="1">原速</option></select>
<output id="status" aria-live="off"></output>
</nav>
<footer>空格播放或暂停，方向键逐帧查看。画面来自 Unity 武士骨架测试，固定镜头、模拟可识破来击，隐藏场景与对手。帧号按 60 Hz 模拟步长计算，不代表设备实测帧率。</footer>
</main>
<script>
const counts=[_COUNTS_], last=Math.max(...counts)-1;
const byId=id=>document.getElementById(id);
const seek=byId('seek'), play=byId('play'), speed=byId('speed');
const views=Array.from(document.images);
const frames=counts.map((count,i)=>Array.from({length:count},(_,n)=>{
  const img=new Image();
  img.src='Level'+(i+1)+'/'+String(n).padStart(3,'0')+'.png';
  img.onerror=()=>{pause();byId('status').textContent='截图缺失，请检查 Level'+(i+1)+' 目录'};
  return img;
}));
let frame=0,poster=true,playing=false,t=0,offset=0,request;
seek.max=last;
function show(n){
  frame=Math.min(last,Math.max(0,n));
  seek.value=frame;
  views.forEach((view,i)=>{const img=frames[i][Math.min(frame,counts[i]-1)];if(view.src!==img.src)view.src=img.src});
  byId('status').textContent=String(frame+1).padStart(2,'0')+' / '+(last+1)+'　'+(frame/60).toFixed(3)+' s';
}
function pause(){cancelAnimationFrame(request);playing=false;play.textContent=frame===last?'重播':'播放'}
function tick(now){
  const n=offset+Math.floor(Math.max(0,now-t)*.06*Number(speed.value));
  if(n!==frame)show(n);
  if(frame===last)pause();else request=requestAnimationFrame(tick);
}
function toggle(){
  if(playing){pause();return}
  if(poster||frame===last)show(0);
  poster=false;
  playing=true;play.textContent='暂停';offset=frame;t=performance.now();request=requestAnimationFrame(tick);
}
function jump(n){poster=false;show(n);pause()}
play.onclick=toggle;byId('prev').onclick=()=>jump(frame-1);byId('next').onclick=()=>jump(frame+1);
seek.oninput=()=>jump(Number(seek.value));speed.onchange=()=>{t=performance.now();offset=frame};
document.addEventListener('keydown',e=>{
  if(e.target.tagName==='SELECT'||e.altKey||e.ctrlKey||e.metaKey)return;
  if(e.code==='Space')toggle();
  else if(e.key==='ArrowLeft')jump(frame-1);
  else if(e.key==='ArrowRight')jump(frame+1);
  else return;
  e.preventDefault();
});
document.addEventListener('visibilitychange',()=>{if(document.hidden)pause()});
show(Math.min(last,22));
</script>
</html>
'@
$path = Join-Path $root 'index.html'
[IO.File]::WriteAllText($path, $page.Replace('_COUNTS_', ($counts -join ',')), [Text.UTF8Encoding]::new($false))
Write-Output $path
