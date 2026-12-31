'use strict';
const scenery={dusk:'Закат',winter:'Зима',end:'Край',nether:'Вулкан',sakura:'Сакура',ocean:'Океан',forest:'Лес',auto:'По времени',custom:'Свой фон'};
const climates={dusk:'violet',winter:'sky',end:'violet',nether:'ember',sakura:'rose',ocean:'sky',forest:'mint'};
const motionQuery=matchMedia('(prefers-reduced-motion: reduce)');
const weather=$('#weather'), paint=weather.getContext('2d');
const dust=Array.from({length:92},()=>({x:Math.random(),y:Math.random(),s:.23+Math.random()*.77,phase:Math.random()*Math.PI*2}));
let landscapeKey='',climate='dusk',frameId=0,previousFrame=0,elapsed=0,dx=0,dy=0;
function activeTheme(key) {
  if(key!=='auto')return Object.hasOwn(scenery,key)?key:'dusk';
  const h=new Date().getHours();
  return h<6?'end':h<10?'sakura':h<17?'forest':h<21?'dusk':'winter';
}
function setScene() {
  if(!profile)return;
  climate=activeTheme(profile.theme);
  if(climate==='custom'&&!data.custom)climate='dusk';
  const key=climate==='custom'?profile.custom:climate;
  document.body.dataset.accent=config.accent==='violet'?climates[climate]||'violet':config.accent;
  if(page!=='home'){syncMotion();return;}
  if(landscapeKey!==key) {
    landscapeKey=key;
    const custom=climate==='custom',video=custom && /\.(mp4|webm)$/.test(key);
    const layer=document.createElement(video?'video':'img');
    layer.className='scene';layer.alt='';
    if(video){layer.muted=true;layer.loop=true;layer.playsInline=true;}
    layer.addEventListener(video?'loadeddata':'load',()=>{
      if(key!==landscapeKey)return;
      const parent=$('#scenes');
      const old=Array.from(parent.children);
      parent.append(layer);shadeScene(layer);
      requestAnimationFrame(()=>requestAnimationFrame(()=>layer.classList.add('visible')));
      setTimeout(()=>old.forEach(n=>{if(n.tagName==='VIDEO')n.pause();n.remove()}),850);
      syncMotion();
    },{once:true});
    layer.onerror=()=>{if(custom)notify('Формат фона не поддерживается. Выберите другой файл.',true);};
    layer.src=custom?'wall?key='+encodeURIComponent(key):'assets/'+climate+'.png';
  }
  syncMotion();
}
function syncMotion(){
  cancelAnimationFrame(frameId);
  const quiet=!!(savingPower()||document.hidden||motionQuery.matches||config?.still||document.body.classList.contains('playing'));
  document.body.classList.toggle('quiet',quiet);
  const play=!quiet && page==='home' && !modal.open;
  document.body.classList.toggle('paused',!play);
  document.querySelectorAll('#scenes video').forEach(v=>play?v.play().catch(()=>{}):v.pause());
  if(play){previousFrame=0;frameId=requestAnimationFrame(animateSky);}
  else {paint.clearRect(0,0,weather.width,weather.height);$('#scenes').style.transform='none';}
}
function animateSky(now){
  frameId=requestAnimationFrame(animateSky);
  if(now-previousFrame<40)return;
  elapsed+=previousFrame?Math.min(.08,(now-previousFrame)/1000):0;
  previousFrame=now;
  const transform=`translate3d(${dx}px,${dy}px,0)`;
  if($('#scenes').style.transform!==transform)$('#scenes').style.transform=transform;
  const scale=Math.min(1,1440/innerWidth,900/innerHeight);
  const w=Math.round(innerWidth*scale),h=Math.round(innerHeight*scale),t=elapsed;
  if(weather.width!==w||weather.height!==h){weather.width=w;weather.height=h;}
  paint.clearRect(0,0,w,h);
  const effect=profile.effect && profile.effect!=='auto'?profile.effect:climate;
  if(effect==='none')return;
  const falling=['winter','sakura','rain'].includes(effect);
  const water=effect==='ocean';
  const glow=effect==='nether'?'#ff8b38':effect==='sakura'?'#ffb9dc':effect==='end'?'#d7adff':falling||water?'#e4faff':'#ffe899';
  paint.fillStyle=glow;paint.strokeStyle=glow;
  for(let i=0;i<(falling?92:48);i++) {
    const d=dust[i],s=d.s,angle=t*.8+d.phase;
    const x=(d.x*w+Math.sin(angle)*s*18+dx*s+2*w+(falling?t*13:0))%w;
    const y=((d.y+(falling?1:-1)*t*s*(falling?.085:.033))%1+1)%1*h+(falling?0:Math.sin(angle)*6)+dy*s;
    paint.globalAlpha=(.28+.5*s)*(.72+.28*Math.sin(angle*2))*(x<w*.53?.45:1);
    if(effect==='rain'){paint.beginPath();paint.moveTo(x,y);paint.lineTo(x-3*s,y+16*s);paint.stroke();}
    else if(water){paint.beginPath();paint.arc(x,y,3*s,0,Math.PI*2);paint.stroke();}
    else if(effect==='sakura'){paint.beginPath();paint.ellipse(x,y,4*s,Math.max(.4,2*s*Math.abs(Math.cos(angle))),angle,0,Math.PI*2);paint.fill();}
    else {
      paint.fillRect(x,y,2.4*s,2.4*s);
      if(!falling){paint.globalAlpha*=.2;paint.beginPath();paint.arc(x+1,y+1,s*5,0,Math.PI*2);paint.fill();}
    }
  }
  if(['dusk','winter','end'].includes(climate)){
    const k=(t+3)%11;
    if(k<1.6){
      const x=w*.86-k*w*.23,y=h*.04+k*h*.135;
      const tail=paint.createLinearGradient(x,y,x+94,y-32);
      tail.addColorStop(0,'#fff');tail.addColorStop(1,'#c7c9ff00');
      paint.strokeStyle=tail;paint.globalAlpha=Math.sin(k*Math.PI/1.6);
      paint.beginPath();paint.moveTo(x,y);paint.lineTo(x+94,y-32);paint.stroke();
    }
  }
  if(['dusk','winter','forest','sakura'].includes(climate)){
    for(let i=0;i<5;i++){
      const x=(t*(2+i*.4)+i*w*.38)%(w+210)-160;
      const y=h*(.12+i*.036);
      paint.fillStyle=climate==='winter'?'#d1eaff':'#ffd7dc';paint.globalAlpha=.05;
      paint.fillRect(x,y,104,4);paint.fillRect(x+34,y-5,86,5);paint.fillRect(x+58,y-9,38,4);
    }
  }
  if(climate==='dusk'||climate==='ocean'){
    paint.fillStyle='#ffe1a0';
    for(let i=0;i<32;i++) {
      const d=dust[i],x=w*(.64+(d.x-.5)*.11),y=h*(.707+d.y*.24);
      paint.globalAlpha=.12*(1+Math.sin(t*2.7+i*2));paint.fillRect(x,y,6+16*d.s,1.2);
    }
  }
  paint.globalAlpha=1;
}
document.addEventListener('pointermove',ev=>{
  if(document.body.classList.contains('paused'))return;
  dx=(.5-ev.clientX/innerWidth)*16;dy=(.5-ev.clientY/innerHeight)*10;

});
new MutationObserver(syncMotion).observe(modal,{attributes:true,attributeFilter:['open']});
motionQuery.addEventListener('change',syncMotion);
document.addEventListener('visibilitychange',syncMotion);
setInterval(()=>{if(profile&&page==='home')setScene();},60000);
