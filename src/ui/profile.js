'use strict';
function shareDiff(info){
  if(!info.mods)return '';
  const mine=data.mods.filter(m=>m.enabled).map(m=>m.file);
  const same=(files,name)=>files.some(f=>f.toLowerCase()===name.toLowerCase());
  const added=info.mods.filter(f=>!same(mine,f)),removed=mine.filter(f=>!same(info.mods,f));
  return `<details open><summary>Отличия от «${esc(profile.name)}» · +${added.length} / −${removed.length}</summary>
    <p class="hint">${info.changed?'≠ другой SHA-512, ? вложенный файл без сравнения хеша.':'Сравнение по именам.'} Включая необязательные файлы. Текущая сборка сохранится.</p>
    <div class="changes">${esc([...added.map(f=>'+ '+f),...removed.map(f=>'− '+f),...(info.changed||[])].join('\n'))}</div></details>`;
}
function passport(){
  return `<div class="passport"><div class="stage"><canvas id="model" width="510" height="620" aria-label="Ваш скин"></canvas>
    <input id="rotation" aria-label="Поворот" type="range" min="-180" max="180" value="-24"><input type="checkbox" hidden id="slim">
    <strong>${esc(account||'Luna')}</strong><small id="avatarState"></small></div>
    <section id="stats">Читаем статистику…</section></div>`;
}
const skinKey=()=> 'skins:'+account;
function rememberSkin(src){
  const prev=JSON.parse(localStorage.getItem(skinKey())||'[]');
  try{if(prev[0]!==src)localStorage.setItem(skinKey(),JSON.stringify([src,...prev.filter(x=>x!==src)].slice(0,8)));}
  catch{notify('Недостаточно места для истории скинов.',true);}
  skinList();
}
function skinList(){
  if(!$('#skins'))return;
  $('#skins').innerHTML=JSON.parse(localStorage.getItem(skinKey())||'[]').map((src,i)=>`<img src="${esc(src)}" alt="Скин ${i+1}">`).join('')||'<p class="hint">Здесь появятся последние восемь скинов, загруженных из профиля Minecraft.</p>';
}
function stats(events){
  const sessions=events.filter(e=>['play','crash'].includes(e.label));
  const box=$('#stats');
  const year=String(new Date().getFullYear());
  const years=[...new Set([year,...sessions.map(e=>e.date.slice(0,4))])];
  box.innerHTML=`<div class="yearRow"><h2>Итоги года</h2><select aria-label="Год">${years.map(y=>option(y,year)).join('')}</select>${tool("erase","trash-2","Очистить статистику")}</div><div id="annual"></div>`;
  const picker=box.querySelector('select');
  picker.onchange=()=>{
    const rows=sessions.filter(e=>e.date.startsWith(picker.value));
    const days=new Set(rows.map(e=>e.date.slice(0,10)));
    const seconds=rows.reduce((s,e)=>s+e.seconds,0);
    function favorite(k){
      const sums=new Map();
      for(const row of rows)sums.set(row[k],(sums.get(row[k])||0)+row.seconds);
      return [...sums].sort((a,b)=>b[1]-a[1])[0]?.[0];
    }
    const pack=config.profiles.find(p=>p.id===favorite('id'));
    let calendar='';
    for(let i=0;i<12;i++){
      const count=new Date(+picker.value,i+1,0).getDate();
      calendar+='<div><small>'+('0'+(i+1)).slice(-2)+'</small>';
      for(let d=1;d<=count;d++){
        const key=[picker.value,('0'+(i+1)).slice(-2),('0'+d).slice(-2)].join('-');
        calendar+=`<i title="${esc(key)}" class="${days.has(key)?'lit':''}"></i>`;
      }
      calendar+='</div>';
    }
    $('#annual').innerHTML=`<h2>${Math.floor(seconds/3600)} ч ${Math.floor(seconds%3600/60)} мин · ${plural(rows.length,'запуск','запуска','запусков')}</h2>
      <p>Чаще всего по времени · ${esc(pack?.name||'—')} / ${esc(favorite('version')||'—')}</p>
      <div class="calendar">${calendar}</div><p>${days.size} дн. в игре · достижения</p>
      ${[[rows.length>0,'Первый полёт'],[days.size>=7,'Семь игровых дней'],[seconds>=36000,'10 часов'],[new Set(rows.map(r=>r.version)).size>=3,'Три версии']].map(([ok,s])=>`<small class="badge ${ok?'lit':''}">${ok?'★':'☆'} ${s}</small>`).join('')}
      <p class="hint">Данные всех аккаунтов в этой библиотеке по дате завершения игры.</p>`;
  };
  picker.onchange();
}


function loadStats(){
  const target=$('#stats');
  call('journal').then(rows=>{if(target.isConnected)stats(rows);}).catch(e=>{
    if(target.isConnected)target.textContent=e.message;
  });
}
let battery,audioCtx;
const savingPower=()=>battery?.charging===false||navigator.connection?.saveData;
navigator.getBattery?.().then(b=>{
  battery=b;b.addEventListener('chargingchange',syncMotion);syncMotion();
}).catch(()=>{});
function profileIcon(p){
  const src=localStorage.getItem('icon:'+p.id);
  return src?`<img class="block" src="${esc(src)}" alt="">`:block(p.icon);
}

function clickVolume(){
  const saved=localStorage.getItem('clickVolume');
  if(saved!==null)return Number(saved);
  try{return Number(JSON.parse(localStorage.getItem('universe'))?.volume)||0;}catch{return 0;}
}
document.addEventListener('click',e=>{
  const volume=clickVolume();
  if(!volume||!e.target.closest('button')||document.body.classList.contains('playing'))return;
  audioCtx??=new AudioContext();
  const osc=audioCtx.createOscillator(),gain=audioCtx.createGain(),t=audioCtx.currentTime;
  osc.frequency.value=660;osc.frequency.exponentialRampToValueAtTime(980,t+.07);
  gain.gain.value=volume*.00075;gain.gain.exponentialRampToValueAtTime(.00001,t+.12);
  osc.connect(gain).connect(audioCtx.destination);osc.start();osc.stop(t+.13);
},true);


async function profileAction(action,value){
  switch(action){
    case 'erase':return showModal('Очистить статистику?', '<p>Обнулить время и историю запусков всех сборок в этой библиотеке, удалить историю скинов текущего профиля? Архивы сохранятся.</p>',cancelBtn+okButton('clearStats','Очистить'));
    case 'clearStats':await mutate('clearStats',{},'Статистика очищена.');localStorage.removeItem(skinKey());skinList();return;
  }
}

function wireIconPicker(p,custom){
  const input=$('#iconFile'),tile=input.nextElementSibling;
  const radios=modal.querySelectorAll('input[name=texture]');
  input.dataset.fallback=p.icon;
  function show(src){
    input.dataset.src=src;
    tile.innerHTML=src?`<img class="block" src="${esc(src)}" alt="">`:icon('plus');
    tile.classList.toggle('picked',!!src);
    if(src){
      for(const radio of radios)radio.checked=false;
      $('.vHeader .block').outerHTML=tile.innerHTML;
    }
  }
  show(custom||'');
  for(const radio of radios)radio.onchange=()=>{
    show('');input.dataset.fallback=radio.value;
    $('.vHeader .block').outerHTML=block(radio.value);
  };
  input.onchange=async()=>{
    const file=input.files[0];
    if(!file)return;
    input.disabled=true;
    try{
      if(file.size>2097152||!['image/png','image/jpeg','image/webp'].includes(file.type))
        throw Error('Выберите PNG, JPEG или WebP до 2 МБ.');
      const image=await createImageBitmap(file);
      if(!input.isConnected){image.close();return;}
      const canvas=document.createElement('canvas');canvas.width=canvas.height=64;
      const scale=64/Math.max(image.width,image.height);
      const w=image.width*scale,h=image.height*scale;
      canvas.getContext('2d').drawImage(image,(64-w)/2,(64-h)/2,w,h);
      image.close();
      show(canvas.toDataURL());$('#formError').hidden=true;
    }catch(error){if(input.isConnected)inlineError(error instanceof DOMException?Error('Не удалось прочитать картинку.'):error);}
    finally{input.value='';input.disabled=false;}
  };
}
