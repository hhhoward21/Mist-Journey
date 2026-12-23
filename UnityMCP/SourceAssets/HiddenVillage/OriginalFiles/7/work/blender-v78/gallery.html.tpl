<!doctype html>
<html lang="zh-Hant"><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1"><title>隱村 ｜ 植被距離分級實測</title>
<style>
*{box-sizing:border-box}body{background:#10221f;color:#f0efe2;font:16px/1.6 "Noto Sans TC",system-ui,sans-serif;margin:0}main{max-width:1150px;margin:auto;padding:32px clamp(15px,4vw,56px) 48px}header{display:flex;align-items:center;justify-content:space-between;color:#d9cdad;font-size:12px;letter-spacing:.15em;border-bottom:1px solid #52645a;padding-bottom:15px}
h1{font-family:serif;font-size:clamp(30px,4vw,46px);margin:25px 0 6px;letter-spacing:.05em}p{margin:5px 0;color:#b7c9bf;font-size:14px}nav{display:flex;gap:6px;flex-wrap:wrap;margin:20px 0 22px}button,a{font:inherit;color:#dcdcc8}button{border:1px solid #425950;background:transparent;padding:7px 13px;border-radius:4px;font-size:14px;cursor:pointer}button:hover,button[aria-pressed=true]{background:#e8dcb9;color:#132e29;border-color:#e8dcb9}
h2{margin:0;font-size:20px}section{display:flex;justify-content:space-between;align-items:center;margin-bottom:10px}#cut{font-size:24px;color:#f5ce84;font-weight:550;font-variant-numeric:tabular-nums}
body{--bright:1;--blur:0px}body.smooth{--blur:.92px}body.bright{--bright:2.4}body.smooth img,body.bright img{filter:blur(var(--blur)) brightness(var(--bright))}figure{position:relative;aspect-ratio:16/9;margin:0;overflow:hidden;background:#061916;--at:50%}img{position:absolute;inset:0;width:100%;height:100%;object-fit:contain}#b{clip-path:inset(0 0 0 var(--at))}i{position:absolute;height:100%;width:2px;top:0;left:var(--at);background:white;box-shadow:0 0 5px #2228}i:before{content:"◀　▶";position:absolute;top:50%;left:1px;transform:translate(-50%,-50%);color:#20362b;background:#f0efe2;border-radius:50%;width:41px;text-align:center;font:11px/41px sans-serif;box-shadow:0 1px 7px #10221f88}input{cursor:ew-resize;position:absolute;inset:0;width:100%;height:100%;margin:0;opacity:0}figure:focus-within{outline:2px solid #f5ce84}
small{position:absolute;background:#061917c9;color:white;top:14px;left:14px;padding:5px 9px;font-size:13px;border-radius:3px}small+small{right:14px;left:auto}
aside{display:flex;justify-content:space-between;align-items:center;margin:9px 0 14px;font-size:13px;gap:8px;flex-wrap:wrap}aside span{display:flex;gap:9px}table{width:100%;border-collapse:collapse;text-align:right;font-variant-numeric:tabular-nums;font-size:15px}td,th{padding:9px 4px;border-bottom:1px solid #42594f}th{font-weight:400;color:#a8bfb1}td:first-child,th:first-child{text-align:left}footer{border-top:1px solid #52645a;margin-top:25px;padding-top:12px}a{text-underline-offset:3px}#side{display:none;gap:6px}#side img{position:static;height:auto;display:block}#side div{flex:1;min-width:0;font-size:14px}body.wide #side{display:flex}body.wide figure{display:none}body.wide main{max-width:1950px}
@media(max-width:600px){table{font-size:12px}h2{font-size:16px}#cut{font-size:16px}button{font-size:13px;padding:6px 8px}body.wide #side{flex-direction:column}small{font-size:11px;top:6px;padding:3px}}
</style>
<main><header><span>隱村　/　環境美術</span><span>V78　 B4.4E–1</span></header>
<h1>植被距離分級實測</h1><p>拖動白線比對同一個機位，或切換並排檢視。按數字鍵 1–7 可直接換景。</p>
<nav></nav><section><h2 id="label"></h2><div id="cut"></div></section>
<figure><img id="a" alt="原始近景模型"><img id="b" alt="自動分級"><i></i><small>左　強制 LOD0</small><small>右　自動分級</small><input type="range" min="0" max="1000" value="500" aria-label="調整兩圖分界"></figure>
<div id="side"><div>強制 LOD0<img id="f2" alt="強制近景"></div><div>自動分級<img id="a2" alt="自動分級"></div></div>
<aside><span><button id="layout">改用並排檢視</button><button aria-pressed="false" id="smooth">平滑顯示</button><button aria-pressed="false" id="bright">同步提亮</button></span><span><a id="orig" target="_blank">原圖 · 強制 LOD0</a><a id="auto" target="_blank">原圖 · 自動分級</a></span></aside>
<table><thead><tr><th>量測項目</th><th>強制 LOD0</th><th>自動分級</th></tr></thead><tbody></tbody></table>
<footer><p id="tiers"></p><p>展開量按評估後網格計入每一筆實例，含鏡頭外幾何。全場另含非實例的可見網格。遠距離保留原有可見範圍。兩側的樹木仍依原本規則切換。</p><p id="meta"></p><p>低取樣圖有路徑追蹤雜訊。平滑顯示僅在瀏覽器套用 0.92 像素模糊，同步提亮以 2.4 倍亮度顯示。兩者預設關閉，原圖保持不變。請以原圖檢查茶籬連續性、草地輪廓與色彩。完整驗證數據請見 <a href="../B4_4E1_LOD_Audit.json">稽核紀錄</a>。</p></footer></main>
<script>
const views=__VIEWS__, $=v=>document.querySelector(v),fmt=x=>x.toLocaleString('en-US'),bar=$('input');
views.forEach((v,j)=>{let bt=document.createElement('button');bt.textContent=(j+1)+' '+v.short;bt.addEventListener('click',()=>show(j));$('nav').append(bt)});
function show(j){let v=views[j],id=('0'+(j+1)).slice(-2);
document.querySelectorAll('nav button').forEach((el,k)=>el.setAttribute('aria-pressed',k==j));
$('#a').src=$('#f2').src=$('#orig').href='F-'+id+'.png';$('#b').src=$('#a2').src=$('#auto').href='A-'+id+'.png';
$('#label').textContent=id+'　'+v.name;$('#cut').textContent='全場減少 '+v.drop.toFixed(2)+'%';
let r='';for(let [k,x,y] of v.rows){r+='<tr><td>'+k+'</td><td>'+fmt(x)+'</td><td>'+fmt(y)+'</td></tr>'}$('tbody').innerHTML=r;
$('#tiers').textContent='本次接線的實例分布　'+v.tiers.map((n,i)=>'LOD'+i+'　'+fmt(n)).join('　／　');
$('#meta').textContent=v.meta;bar.value=500;split()}
function split(){$('figure').style.setProperty('--at',bar.value/10+'%')}
bar.addEventListener('input',split);$('#layout').onclick=()=>{$('#layout').textContent=document.body.classList.toggle('wide')?'改用滑桿檢視':'改用並排檢視'};$('#smooth').onclick=()=>{$('#smooth').setAttribute('aria-pressed',document.body.classList.toggle('smooth'))};$('#bright').onclick=()=>{$('#bright').setAttribute('aria-pressed',document.body.classList.toggle('bright'))};window.onkeydown=e=>{if(/^[1-7]$/.test(e.key))show(+e.key-1)};show(0)
</script></html>
