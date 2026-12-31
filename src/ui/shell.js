'use strict';
const $ = selector => document.querySelector(selector);
const bridge = window.chrome?.webview;
const pending = new Map();
let integrations={},deployed=false,accounts=[],serial = 0, data, config, profile, account;
let page = 'home', requestEpoch = 0, toastTimer, locked = false;
let catalogText = '', catalogOffset = 0;
const modal = $('#modal');
const screen = $('#page');
const loaders = ['Fabric', 'Vanilla', 'Forge', 'NeoForge', 'Quilt'];
const themes = {violet:'Фиолетовый', mint:'Мятный', rose:'Розовый', sky:'Голубой'};
const textures = {
  grass:['Луг','#97dc57','#609330','#397136','#815038','#54352a'],
  snow:['Снег','#f5fbff','#a3daff','#588fc1','#557799','#334564'],
  lava:['Магма','#ffb04e','#fc6835','#d03319','#6a3135','#401d2c'],
  amethyst:['Аметист','#e0a0ff','#b15af4','#772fce','#6031a4','#452570'],
  lagoon:['Лагуна','#8dffed','#3bd0b8','#128491','#236c85','#21406d'],
  rose:['Сакура','#ffe0ec','#f88fa8','#c04b88','#914071','#592953']
};
const escapeMap = {'&':'&amp;', '<':'&lt;', '>':'&gt;', '"':'&quot;', "'":'&#39;'};
const esc = value => String(value ?? '').replace(/[&<>"']/g, c => escapeMap[c]);
const icon = (id,cls='') => `<svg class="icon ${cls}" aria-hidden="true"><use href="#i-${id}"></use></svg>`;
const href = (action, value='') => `data-action="${action}" data-value="${esc(value)}"`;
const tool = (action,id,title,value='',cls='') => `<button type="button" class="tool ${cls}" title="${esc(title)}" aria-label="${esc(title)}" ${href(action,value)}>${icon(id)}</button>`;
const btn = (action,label,id='',cls='secondary',value='') => `<button type="button" class="btn ${cls}" ${href(action,value)}>${id?icon(id):''}${esc(label)}</button>`;
const plural = (n,one,two,many) => n+' '+(n%100>=11&&n%100<=14?many:n%10===1?one:n%10>=2&&n%10<=4?two:many);
const prettyBytes = size => size>1048576?(size/1048576).toFixed(1)+' МБ':Math.ceil(size/1024)+' КБ';
const enabledMods = () => data.mods.filter(m=>m.enabled).length;
const ms = '<i class="ms" aria-hidden="true"><b></b><b></b><b></b><b></b></i>';
const imageItem = idx => `<span class="item sprite${idx}" aria-hidden="true"></span>`;
function block(key) {
  const [,a,b,c,d,e] = textures[key] || textures.grass;
  // Pixel tiles on all three visible faces of a small isometric cube.
  return `<svg class="block" viewBox="0 0 40 42" aria-hidden="true">
    <path fill="${d}" d="M1 11l19 9 19-9v20L20 41 1 31Z"/>
    <path fill="${e}" d="M20 20l19-9v20L20 41Z"/>
    <path fill="${a}" d="M1 11L20 1l19 10-19 10z"/>
    <path fill="${b}" d="M1 11l19 10v7l-4-2v3l-5-2v-5l-5-3v3l-5-3z"/>
    <path fill="${c}" d="M20 21l19-10v7l-5 3v3l-4 2v-4l-5 2v4l-5 3z"/>
    <path fill="${c}" opacity=".37" d="M6 10l5-3 5 3-5 3zm9-5 5-2 4 2-4 3zm6 9 5-3 5 3-5 2z"/>
    <path fill="#ffffff" opacity=".22" d="M2 23l4 2v4l-4-2zm9 7 4 2v3l-4-2zM26 30l4-2v4l-4 2zm9-7 3-2v4l-3 2z"/>
    <path fill="#201323" opacity=".32" d="M7 25l4 2v4l-4-2zm8 8 4 2v4l-4-2zm16-6 4-2v5l-4 2z"/>
  </svg>`;
}
function call(action,args={}) {
  if (!bridge) return Promise.reject(Error('Откройте Luna.exe для доступа к игре.'));
  return new Promise((resolve,reject)=>{
    const id=++serial;
    const payload={...args,action,serial:id};
    if(JSON.stringify(payload).length>12288)return reject(Error('Слишком длинное значение.'));
    pending.set(id,{resolve,reject});
    try{bridge.postMessage(payload)}catch(error){pending.delete(id);reject(error)}
  });
}
bridge?.addEventListener('message',({data:reply})=>{
  if (reply.eventName) return onEvent(reply);
  const task=pending.get(reply.serial);
  if (!task) return;
  pending.delete(reply.serial);
  if (reply.error) task.reject(Error(reply.error)); else task.resolve(reply.result);
});
function notify(message, error=false, undo=null) {
  undoLast=undo;
  const box=$('#toast');
  box.innerHTML=icon(error?'circle-alert':'circle-check')+'<span>'+esc(message)+'</span>'+(undo?btn('undo','Отменить','','smallBtn'):'')+tool('dismiss','x','Закрыть');
  box.className=error?'error':'';
  box.hidden=false;
  clearTimeout(toastTimer);
  toastTimer=setTimeout(()=>box.hidden=true,undo?6500:error?7400:3400);
}
function report(err) { notify(err.message || 'Не удалось выполнить действие.',true); }
function showModal(title,content,actions='',wide=false) {
  modal.className=wide?'wide':'';
  modal.innerHTML=`<div class="dialogHead"><h2 id="modalTitle">${esc(title)}</h2>${tool('dismissModal','x','Закрыть')}</div>
    <div class="dialogBody">${content}<p role="alert" id="formError" hidden></p></div>${actions?' <footer>'+actions+'</footer>':''}`;
  if (!modal.open) modal.showModal();
  modal.querySelector('[autofocus]')?.focus();
}
function inlineError(err) {
  if (modal.open && $('#formError')) {
    $('#formError').hidden=false;
    $('#formError').textContent=err.message;
    $('#formError').scrollIntoView({block:'nearest'});
  } else report(err);
}
function showBusy(text,canCancel=false) {
  document.body.classList.toggle('transferring',browsing);
  const el=$('#busy');
  el.innerHTML=icon('loader-circle','spin')+'<span>'+esc(text)+'</span>'+(canCancel?btn('cancel','Отмена','', 'subtle'):'');
  el.hidden=false;
}
let browsing=false;
const browseActions=['nav','select','goProfile','category','sortVersions','reloadVersions','filterVersion','moreVersions','previous','next','resetSearch','retry','view','shotPrev','shotNext','status','library','open','skinPage','wardrobeTab','retryAvatar','capeChoice','details'];
function refreshAfterTransfer(){
  if(['catalog','versions','wardrobe','servers','shots'].includes(page))drawShell();
  else render(false);
}
function done() { browsing=false;document.body.classList.remove('transferring'); $('#busy').hidden=true; locked=false; }
function setData(response) {
  if(!response) return;
  integrations=response.integrations||{};deployed=response.deployed;accounts=response.accounts||[];data=response.library; config=data.settings; account=response.user;
  profile=config.profiles.find(p=>p.id===config.current);
  document.body.dataset.accent=config.accent;
  config.favorites??=[];config.favoriteServers??=[];
  document.body.classList.toggle('still',config.still);
  if(data.notice) notify(data.notice);
}
function nav(name,title,glyph) {
  const active=name===page || (name==='catalog' && page==='mods');
  return `<button class="nav" ${href('nav',name)} ${active?'aria-current="page"':''}>${icon(glyph)}${title}</button>`;
}
let shellConfig;
function drawShell() {
  closeMenu();
  if(shellConfig===config){
    for(const button of document.querySelectorAll('#top nav .nav')){
      const active=button.dataset.value===page||(page==='mods'&&button.dataset.value==='catalog');
      if(active)button.setAttribute('aria-current','page');else button.removeAttribute('aria-current');
    }
    return;
  }
  shellConfig=config;
  $('#sidebar').innerHTML=`
    <div class="brand"><img src="assets/luna.svg" alt="">Luna</div>
    <button class="sideLabel" ${href('nav','library')} title="Открыть библиотеку сборок · Быстрый поиск Ctrl+K">Мои сборки <span>${config.profiles.length} ${icon('chevron-right')}</span></button>
    <div id="profiles">${ordered().map(p=>`<div draggable="true" data-key="${p.id}" class="profile ${p.id===profile.id?'current':''}">
      <button class="choose" ${href('select',p.id)} title="${esc(p.name)}" aria-pressed="${p.id===profile.id}">
        ${profileIcon(p)}<span><strong>${p.favorite?icon("star","lit"):""}${esc(p.name)}</strong><small>${p.loader} · ${p.version}</small></span>
      </button>${tool('edit','ellipsis-vertical','Настроить сборку «'+p.name+'»',p.id)}
    </div>`).join('')}</div>
    <button class="create" ${href('create')}>${icon('plus')}Создать сборку</button>
    <button class="importPack" ${href('importOptions')} title="Импортировать сборку Modrinth из .mrpack">${icon('folder-input')}Импорт сборки</button>
    <div class="sideFoot">
      <button ${href('nav','wardrobe')} title="Профиль">${icon('user-round')}Профиль</button>
      <button ${href('nav','vault')} title="Копии и диагностика">${icon('archive')}Копии и проверка</button>
      <button ${href('nav','downloads')} title="Загрузки">${icon('download')}Загрузки</button>
      <button title="Настройки" ${href('settings')}>${icon('settings')}Настройки</button>
      <button class="about" ${href('about')}>Luna 2.2.0 ${icon('info')}</button>
    </div>`;
  $('#top').innerHTML=`<nav><i id="navTrack" aria-hidden="true"></i>${nav('home','Главная','house')}${nav('library','Сборки','layers-3')}${nav('versions','Версии','boxes')}${nav('catalog','Каталог','compass')}${nav('servers','Серверы','server')}</nav>
    <div class="space"></div><button class="account" ${href('account')} title="${esc(account||'Войти через Microsoft')}">${account?icon('user-round'):ms}<span>${esc(account||'Войти')}</span>${account?icon('chevron-down'):''}</button>
    <div class="windowTools">${tool('min','minus','Свернуть')}${tool('max','square','Развернуть или восстановить')}${tool('close','x','Закрыть')}</div>`;
  $('#layout').hidden=false;
  $('.current')?.scrollIntoView({block:'nearest'});
  wireDrag();markUpdate();moveTrack();
}
function render(reset=true) {
  requestEpoch++;
  const pos=reset?0:screen.scrollTop;
  drawShell();
  document.body.classList.toggle('inside',page!=='home');
  screen.className=page==='home'?'home':'inner';
  screen.innerHTML=({home,mods,catalog,worlds,shots,servers,library,versions,wardrobe,vault,downloads})[page]();
  setScene();
  afterPage();syncQuick();
  screen.scrollTop=pos;
  if(page==='catalog') loadCatalog();
  if(page==='shots') loadShots();
}
function navigate(to,query=null) {
  $('#toast').hidden=true;
  if(to==='catalog' && profile.loader==='Vanilla' && contentKind==='mod')contentKind='modpack';
  if(to==='wardrobe'&&page!==to){wardrobeMode='profile';previewLocal=false;capeChoice='current';}
  if(to!==page) {catalogText='';catalogOffset=0;libraryQuery='';groupFilter='';}
  if(to==='catalog'&&query!==null){catalogText=query;catalogOffset=0;}
  observer?.disconnect();
  page=to;
  render();
  screen.focus({preventScroll:true});
}

document.addEventListener('mousedown',event=>{
  if(event.button!==0||event.target.closest('button')||!event.target.closest('.brand,#top'))return;
  if(event.detail===2){bridge?.postMessage({action:'max'});return;}
  const drag=e=>{
    if(!(e.buttons&1))return stop();
    if(Math.hypot(e.screenX-event.screenX,e.screenY-event.screenY)<4)return;
    stop();bridge?.postMessage({action:'dragWindow'});
  };
  function stop(){
    document.removeEventListener('mousemove',drag);
    document.removeEventListener('mouseup',stop);
    window.removeEventListener('blur',stop);
  }
  document.addEventListener('mousemove',drag);
  document.addEventListener('mouseup',stop);
  window.addEventListener('blur',stop);
});
