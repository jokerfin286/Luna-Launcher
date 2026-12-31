'use strict';
let newVersion='', checking, checked=false;
function markUpdate(){
  const button=$('[data-action=settings]');
  if(!button)return;
  button.classList.toggle('updateReady',!!newVersion);
  button.title=newVersion?'Настройки · доступна Luna '+newVersion:'Настройки';
}
function releasePanel(){
  return `<section id="releasePanel">
    <p class="hint" role="status" id="releaseStatus">${releaseText()}</p>
    <div>${btn('releaseCheck','Проверить','refresh-cw','smallBtn')}
    ${btn('releasePage','Выпуск на GitHub','external-link','smallBtn','latest')}</div>
    <details><summary>Вернуться к 2.1.1</summary>
      <p class="hint">Сохраните копии сборок. Закройте Luna и распакуйте ZIP 2.1.1 в отдельную папку. Для установки через MSI сначала удалите Luna 2.2 в параметрах Windows. Откат приложения не отменяет изменения миров и модов.</p>
      ${btn('releasePage','Открыть 2.1.1','rotate-ccw','smallBtn','previous')}</details>
    </section>`;
}
function releaseText(){
  return checking?'Проверяем GitHub…':newVersion?'Доступна Luna '+newVersion:checked?'Установлена актуальная версия':'Luna 2.2.0 · стабильные выпуски';
}
async function checkRelease(){
  if(checking)return;
  checking=call('releaseCheck');
  const label=$('#releaseStatus');
  if(label)label.textContent=releaseText();
  try{
    const info=await checking;
    newVersion=info.newer||'';checked=true;markUpdate();
  }catch{
    checked=false;
    if($('#releaseStatus'))$('#releaseStatus').textContent='GitHub недоступен. Повторите позже.';
    return;
  }finally{checking=null;}
  if($('#releaseStatus'))$('#releaseStatus').textContent=releaseText();
}
function continueGame(){
  const target=config.resume?.[profile.id]||'';
  const server=config.servers.find(s=>'server:'+s.address===target);
  const world=data.worlds.find(w=>'world:'+w.name===target)||data.worlds[0];
  const entry=server||world;
  if(!entry)return '';
  return `<button type="button" class="btn continueWorld" ${href(server?'join':'joinWorld',server?server.address:world.name)} title="${server?'Сервер':'Мир'} · ${esc(entry.name)}">${icon('play')}<span>Продолжить · ${esc(entry.name)}</span></button>`;
}
let launchText='';
function launchStatus(text){
  launchText=text;
  const b=$('.play');
  if(!b)return;
  const cancel=$('.launch .cancelLaunch');
  if(!document.body.classList.contains('opening'))cancel?.remove();
  if(!cancel&&text&&document.body.classList.contains('opening')){
    b.insertAdjacentHTML('afterend',tool('cancel','x','Отменить запуск','','cancelLaunch'));
  }
  if(!text){
    b.innerHTML=icon('play')+'Играть';b.disabled=false;b.removeAttribute('title');b.removeAttribute('aria-busy');return;
  }
  const numbers=text.match(/(\d+)\/(\d+)/);
  const percent=numbers&&+numbers[2]>0?Math.min(100,Math.floor(+numbers[1]*100/+numbers[2])):null;
  b.title=text;b.disabled=true;b.setAttribute('aria-busy',String(text!=='В игре'));
  const label=percent!==null?'Загрузка '+percent+'%':text.startsWith('Копирование')?'Копирование…':text;
  b.innerHTML=`<span>${esc(label)}</span>${text==='В игре'?'':`<progress max="100" ${percent===null?'':'value="'+percent+'"'} aria-label="Прогресс запуска"></progress>`}`;
}
let undoLast=null;
function reversible(message,undo){
  const before=config;
  notify(message,false,async()=>{
    if(before!==config)throw Error('Состояние изменилось. Обновите список.');
    await undo();
  });
}
async function runUndo(){
  const action=undoLast;undoLast=null;$('#toast').hidden=true;
  if(action)await action();
}
async function toggleMod(file){
  const enabled=file.toLowerCase().endsWith('.jar');
  const reverse=enabled?file+'.disabled':file.slice(0,-9);
  await mutate('toggle',{file});
  reversible(enabled?'Мод отключён':'Мод включён',()=>mutate('toggle',{file:reverse},'Изменение отменено.'));
}
async function favoriteChange(action,args){
  await mutate(action,args);
  const added=action==='star'?config.profiles.find(p=>p.id===args.id)?.favorite:
    action==='favoriteVersion'?config.favorites.includes(args.version):config.favoriteServers.includes(args.address);
  reversible(added?'Добавлено в избранное':'Убрано из избранного',()=>mutate(action,args,'Изменение отменено.'));
}
function moveTrack(){
  const track=$('#navTrack'),active=$('#top .nav[aria-current]');
  if(!track)return;
  track.hidden=!active;
  if(active){
    track.style.width=active.offsetWidth+'px';
    track.style.transform='translateX('+active.offsetLeft+'px)';
  }
}
function syncQuick(){
  moveTrack();launchStatus(launchText);
}
window.addEventListener('resize',()=>{moveTrack();closeMenu();});
document.fonts.ready.then(moveTrack);
function shadeScene(layer){
  const ctx=document.createElement('canvas').getContext('2d');
  let strength=.22;
  try{
    ctx.drawImage(layer,0,0,20,12);
    const pixels=ctx.getImageData(5,2,8,6).data;
    let light=0;
    for(let i=0;i<pixels.length;i+=4)light+=.2126*pixels[i]+.7152*pixels[i+1]+.0722*pixels[i+2];
    strength=Math.max(.04,Math.min(.62,light/(48*255)*.8-.08));
  }catch{ /* Keep the fallback shade if the video frame cannot be sampled. */ }
  $('#landscape').style.setProperty('--shadeStrength',strength);
}
screen.addEventListener('pointermove',e=>{
  if(document.body.matches('.quiet,.paused'))return;
  const card=e.target.closest('.shortcut');if(!card)return;
  const r=card.getBoundingClientRect();
  card.style.setProperty('--tiltY',((e.clientX-r.left)/r.width-.5)*26+'deg');
  card.style.setProperty('--tiltX',(.5-(e.clientY-r.top)/r.height)*24+'deg');
});

let popup,menuOrigin;
function closeMenu(focus=false){
  if(!popup)return;
  popup.remove();popup=null;
  if(focus)menuOrigin?.focus();
}
function instanceMenu(row,x,y){
  closeMenu();
  const id=row.dataset.key,p=config.profiles.find(item=>item.id===id);
  if(!p||locked||modal.open)return;
  menuOrigin=row.querySelector('button');
  popup=document.createElement('div');popup.id='instanceMenu';
  popup.setAttribute('role','group');popup.setAttribute('aria-label',p.name);
  popup.innerHTML=`<strong>${esc(p.name)}</strong>`+
    [['select','Открыть','arrow-right'],['edit','Настроить','settings'],['instanceFolder','Папка сборки','folder'],
     ['star',p.favorite?'Открепить':'В избранное','star'],['duplicate','Дублировать','copy']]
     .map(([a,t,i])=>btn(a,t,i,'subtle',id)).join('');
  document.body.append(popup);
  popup.style.left=Math.max(6,Math.min(x,innerWidth-popup.offsetWidth-8))+'px';
  popup.style.top=Math.max(6,Math.min(y,innerHeight-popup.offsetHeight-8))+'px';
  popup.querySelector('button').focus({preventScroll:true});
  popup.onclick=()=>closeMenu();
}
document.addEventListener('contextmenu',e=>{
  const row=e.target.closest('[data-key]');
  if(row){e.preventDefault();instanceMenu(row,e.clientX,e.clientY);}
});
document.addEventListener('pointerdown',e=>{if(popup&&!popup.contains(e.target))closeMenu();});
window.addEventListener('blur',()=>closeMenu());
document.addEventListener('scroll',()=>closeMenu(),true);
document.addEventListener('keydown',e=>{
  if(popup){
    if(e.key==='Escape'||e.key==='Tab'){e.preventDefault();e.stopImmediatePropagation();closeMenu(true);return;}
    if(e.key==='ArrowDown'||e.key==='ArrowUp'){
      e.preventDefault();
      const items=[...popup.querySelectorAll('button')];
      items[(items.indexOf(document.activeElement)+(e.key==='ArrowDown'?1:-1)+items.length)%items.length].focus();
    }
  }
  if(e.ctrlKey&&e.code==='KeyK'){
    e.preventDefault();
    if(!modal.open&&!locked){closeMenu();quickSearch();}
    else $('#quickInput')?.select();
  }
  if(e.shiftKey&&e.key==='F10'){
    const row=e.target.closest('[data-key]');
    if(row){e.preventDefault();const r=row.getBoundingClientRect();instanceMenu(row,r.left+30,r.top+20);}
  }
});
function quickSearch(){
  showModal('Быстрый поиск',`<input type="search" id="quickInput" autofocus autocomplete="off" maxlength="90" aria-label="Сборки, моды или версии" placeholder="Сборки, моды или версии">
    <div id="quickResults"></div>`);
  const input=$('#quickInput'),list=$('#quickResults');
  let selected=0;
  function highlight(){
    [...list.children].forEach((el,i)=>el.classList.toggle('chosen',i===selected));
    list.children[selected]?.scrollIntoView({block:'nearest'});
  }
  function fill(){
    const term=input.value.trim().toLowerCase(),matches=s=>s.toLowerCase().includes(term);
    const results=[];
    function add(label,hint,glyph,go){results.push({label,hint,glyph,go});}
    for(const p of ordered().filter(p=>matches(p.name+' '+p.version+' '+p.loader)).slice(0,6))
      add(p.name,p.loader+' '+p.version,'layers-3',()=>dispatch('select',p.id));
    if(profile.loader!=='Vanilla'){
      for(const m of data.mods.filter(m=>matches(m.title+' '+m.file)).slice(0,5))
        add(m.title||m.file,m.enabled?'Включён':'Отключён','puzzle',()=>{
          navigate('mods');
          const row=[...screen.querySelectorAll('[data-mod]')].find(el=>el.dataset.mod===m.file);
          row?.scrollIntoView({block:'center'});row?.querySelector('.switch')?.focus();
        });
    }
    const versions=versionCache?.items?.map(v=>v.id)||gameVersions;
    for(const v of versions.filter(matches).sort((a,b)=>Number(b.toLowerCase()===term)-Number(a.toLowerCase()===term)).slice(0,5))add('Minecraft '+v,'Создать сборку','boxes',()=>profileDialog('',v));
    if(term&&profile.loader!=='Vanilla')add('Найти «'+input.value.trim()+'»','Modrinth','search',()=>{
      contentKind='mod';navigate('catalog',input.value.trim());
    });
    if(term)add('Все версии по запросу','Minecraft','search',()=>{
      versionQuery=input.value.trim();filterType='all';versionLimit=40;navigate('versions');
    });
    list.replaceChildren();
    for(const r of results){
      const b=document.createElement('button');b.type='button';
      b.innerHTML=icon(r.glyph)+'<span>'+esc(r.label)+'</span><small>'+esc(r.hint)+'</small>';
      b.onclick=()=>{modal.close();Promise.resolve().then(r.go).catch(inlineError);};
      list.append(b);
    }
    selected=0;highlight();
  }
  input.oninput=fill;
  input.onkeydown=e=>{
    if(e.key==='Enter'){e.preventDefault();list.children[selected]?.click();}
    if(['ArrowDown','ArrowUp'].includes(e.key)){
      e.preventDefault();selected=(selected+(e.key==='ArrowDown'?1:-1)+list.children.length)%list.children.length;highlight();
    }
  };
  fill();
}
