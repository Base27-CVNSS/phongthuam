const $ = id => document.getElementById(id);
const audio = $('audio'), button = $('toggle'), seek = $('seek'), track = $('track');
const samples = {
  story: $('words').textContent,
  book: 'Đồng bằng sông Cửu Long có mạng lưới sông ngòi và kênh rạch chằng chịt.',
  talk: '“Cuối tuần này, mình đi đâu nhỉ?” — “Về Bến Tre nhé! Mình nhớ những vườn dừa bên sông rồi.”'
};
function shape(parent, name, attrs) {
  const el = document.createElementNS('http://www.w3.org/2000/svg', name);
  for (const [key,value] of Object.entries(attrs)) el.setAttribute(key,value);
  parent.append(el);
  return el;
}
for(let i=0;i<19;i++){
  const y=213+4*i;
  shape($('lines'),'path',{d:'M-2 '+y+' C110 '+(y-28)+' 164 '+(310+i*1.7)+' 330 '+(205+5*i),opacity:0.84-i*.027});
}
const bars=Array.from({length:90},(_,i)=>{
  const h=4+Math.abs(Math.sin(i*.182)*Math.cos(i*.371)*29)+10*Math.abs(Math.sin(i*7.3));
  return shape($('bars'),'rect',{x:i*4,y:24-h/2,height:h,width:2.6,rx:1.3});
});
function update(){
  const progress=audio.duration?audio.currentTime/audio.duration:0;
  seek.value=Math.round(progress*1000);
  bars.forEach((bar,i)=>bar.style.fill=i<progress*bars.length?'#155745':'');
  const t=Math.floor(audio.currentTime || audio.duration || 0);
  $('time').textContent=Math.floor(t/60)+':'+String(t%60).padStart(2,'0');
  seek.setAttribute('aria-valuetext',Math.round(audio.currentTime)+' giây');
}
function playing(value){
  document.querySelector('.demo').classList.toggle('playing',value);
  button.querySelector('use').setAttribute('href',value?'#pause':'#play');
  button.setAttribute('aria-label',value?'Tạm dừng':'Phát mẫu');
}
function failure(){
  $('msg').textContent='Chưa tải được âm thanh. Bạn có thể mở lời đọc bên dưới.';
  playing(false);
}
button.onclick=async()=>{
  if(!audio.paused){ audio.pause();return; }
  $('msg').textContent='';
  if(audio.error) audio.load();
  try {await audio.play()} catch(e){if(e.name!=='AbortError')failure()}
};
track.onchange=()=>{
  audio.pause();
  $('msg').textContent='';
  $('words').textContent=samples[track.value];
  audio.src=track.value+'.mp3';
  audio.load();
  update();
};
seek.oninput=()=>{if(Number.isFinite(audio.duration)) audio.currentTime=seek.value/1000*audio.duration};
audio.onplaying=()=>playing(true);
audio.onpause=()=>playing(false);
audio.onended=()=>playing(false);
audio.ontimeupdate=audio.onloadedmetadata=update;
audio.onerror=failure;
if(audio.error)failure();
update();


async function checkRevision() {
  if (location.protocol !== 'https:') return;
  try {
    const response = await fetch('./release.json?t=' + Date.now(), {cache:'no-store'});
    if (!response.ok) return;
    const {revision} = await response.json();
    const changed = /^[a-f0-9]{40}$/.test(revision) &&
      revision !== document.querySelector('meta[name="revision"]').content;
    $('refresh').hidden = !changed;
    if (changed) $('latest').href = './?v=' + revision + location.hash;
  } catch { /* The loaded page remains readable offline. */ }
}
window.addEventListener('pageshow',checkRevision);
document.addEventListener('visibilitychange',()=>{ if (!document.hidden) checkRevision() });
