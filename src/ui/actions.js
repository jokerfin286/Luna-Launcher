'use strict';
let gameVersions=['26.4.1','26.3','26.2','26.1.2','1.21.11','1.21.10','1.21.8','1.21.5','1.21.4','1.21.1','1.21','1.20.6','1.20.4','1.20.1','1.19.4','1.19.2','1.18.2','1.17.1','1.16.5','1.12.2','1.8.9','1.7.10'];
let resumePlay, resuming=false;
const cancelBtn=btn('dismissModal','Отмена');
const option=(s,current)=>`<option ${s===current?'selected':''}>${esc(s)}</option>`;
const okButton=(action,text='Сохранить',value='')=>btn(action,text,'','primary',value);
function profileDialog(id,version) {
  const p=config.profiles.find(item=>item.id===id) || {name:version?'Minecraft '+version:'',icon:'grass',loader:version?'Vanilla':'Fabric',version:version||'1.21.1'};
  const custom=id&&localStorage.getItem('icon:'+id);
  const versions=v=>[...new Set([v,...gameVersions])].map(item=>option(item,v)).join('');
  showModal(id?'Настройки сборки':'Новая сборка',
    `<label>Название<input id="name" maxlength="40" autofocus placeholder="Например, Мой сервер" value="${esc(p.name)}"></label>
     <fieldset><legend>Значок</legend><div class="choices">${Object.entries(textures).map(([key,[name]])=>
       `<label title="${name}"><input type="radio" name="texture" value="${key}" ${!custom&&p.icon===key?'checked':''} aria-label="${name}"><span>${block(key)}</span></label>`).join('')}
       <label class="iconUpload" title="Свой значок · PNG, JPEG или WebP до 2 МБ">
         <input id="iconFile" type="file" accept="image/png,image/jpeg,image/webp" aria-label="Загрузить свой значок сборки">
         <span>${custom?profileIcon(p):icon('plus')}</span>
       </label></div></fieldset>
     <div class="versionPanel">
       <div class="vHeader">${profileIcon(p)}<div><small>Minecraft Java Edition</small><h3 id="chosenVersion">${esc(p.version)}</h3></div>
       ${btn('pickVersion','Изменить','chevron-down','smallBtn')}</div>
       <div id="versionPicker" hidden>
         <input type="search" id="versionSearch" placeholder="Найти версию" aria-label="Найти версию">
         <div class="filters" id="versionTypes"></div><div id="choicesList"></div>
       </div>
       <select id="version" hidden>${versions(p.version)}</select><select id="loader" hidden>${loaders.map(l=>option(l,p.loader)).join('')}</select>
       <div class="loaderChips"></div><small id="buildHint"></small>
     </div>
     ${profileOptions(p)}`,
    (id&&config.profiles.length>1?tool('detach','trash-2','Убрать сборку из списка',id,'danger push'):'')+cancelBtn+okButton('saveProfile',id?'Сохранить':'Создать',id));
  profileFields(p);
  wireIconPicker(p,custom);
  wirePicker();
}
function wirePicker(){
  const picker=$('#versionPicker'),search=$('#versionSearch'),selection=$('#version'),loader=$('#loader');
  let kind='release',items=versionCache?.items||gameVersions.map(id=>({id,type:'release'}));
  function chips(){
    $('.loaderChips').innerHTML=loaders.map(l=>`<button type="button" aria-pressed="${loader.value===l}">${l}</button>`).join('');
    for(const b of document.querySelectorAll('.loaderChips button'))b.onclick=()=>{
      if(loader.value===b.textContent)return;
      loader.value=b.textContent;loader.onchange();chips();
    };
  }
  function fill(){
    $('#versionTypes').innerHTML=Object.entries({release:'Релизы',snapshot:'Снапшоты',old_beta:'Beta',old_alpha:'Alpha',stars:'★'}).map(([v,title])=>`<button type="button" class="btn smallBtn ${kind===v?'active':''}" data-type="${v}">${title}</button>`).join('');
    for(const b of document.querySelectorAll('#versionTypes button'))b.onclick=()=>{kind=b.dataset.type;fill()};
    const result=items.filter(v=>(kind==='stars'?config.favorites.includes(v.id):kind===v.type)&&v.id.toLowerCase().includes(search.value.trim().toLowerCase()));
    const list=$('#choicesList');
    list.innerHTML=result.map(v=>`<button type="button" aria-pressed="${selection.value===v.id}" data-version="${esc(v.id)}"><strong>${esc(v.id)}</strong><small>${v.installed?'На диске · ':''}${esc(v.date)}</small></button>`).join('')||'<p class="hint">Нет подходящих версий</p>';
    list.scrollTop=0;
  }
  $('#choicesList').onclick=e=>{
    const v=e.target.closest('button')?.dataset.version;if(!v)return;
    if(v!==selection.value){
      selection.replaceChildren(new Option(v,v,true,true));
      $('#chosenVersion').textContent=v;selection.onchange();
    }
    picker.hidden=true;toggle.focus();
  };
  const toggle=$('[data-action=pickVersion]');
  toggle.removeAttribute('data-action');toggle.id='changeVersion';
  toggle.onclick=async()=>{
    picker.hidden=!picker.hidden;if(picker.hidden)return;
    kind=items.find(v=>v.id===selection.value)?.type||'release';
    fill();search.focus();
    if(!versionCache){
      try{releaseRequest??=call('manifest');versionCache=await releaseRequest;items=versionCache.items;if(picker.isConnected)fill();}
      catch{notify('Доступен встроенный список релизов.');}
      finally{releaseRequest=null;}
    }
  };
  search.oninput=fill;chips();
}
function settingsDialog() {
  const check=(id,title,checked)=>`<label class="check">${title}<input type="checkbox" id="${id}" ${checked?'checked':''}></label>`;
  showModal('Настройки',`<label class="rangeLabel" for="memory">Память для Java <output id="memoryValue">${config.memory} ГБ</output></label>
    <input type="range" min="1" max="32" step="1" id="memory" value="${config.memory}">
    <label class="rangeLabel" for="clickVolume">Звук нажатия <output id="soundLevel">${clickVolume()}%</output></label>
    <input id="clickVolume" type="range" min="0" max="100" value="${clickVolume()}">
    <fieldset><legend>Цвет интерфейса</legend><div class="choices colors">${Object.entries(themes).map(([key,name])=>
      `<label title="${name}" data-accent="${key}"><input type="radio" name="theme" value="${key}" aria-label="${name}" ${config.accent===key?'checked':''}><span></span></label>`).join('')}</div></fieldset>
    ${check('minimize','Свернуть Luna при запуске игры',config.minimize)}
    ${check('still','Уменьшить движение',config.still)}${check('autoBackup','Копировать миры перед игрой',config.automaticBackup)}
    <details class="fold" ${newVersion?'open':''}><summary>Discord и обновления</summary><div>
    ${check('discordEnabled','Показывать активность в Discord',!integrations.discordDisabled)}
    <p class="hint">Luna подключается к настольному Discord автоматически. Версия Minecraft видна только во время игры.</p>
    ${check('updates',deployed?'Автообновление ClickOnce':'Проверять GitHub при запуске',integrations.autoUpdate!==false)}
    ${!deployed?releasePanel():''}
    </div></details><div class="location"><h3>Библиотека · свободно ${data.free} ГБ</h3><p class="path">${esc(data.root)}</p>
      ${btn('location','Выбрать папку','folder-input','smallBtn')}
      ${data.standard?'':btn('defaultLocation','По умолчанию','rotate-ccw','smallBtn')}
      <p class="hint">В выбранной папке откроется библиотека Luna Games. Файлы текущей библиотеки останутся на месте.</p></div>`,cancelBtn+okButton('saveSettings'));
  $('#clickVolume').oninput=e=>$('#soundLevel').textContent=e.target.value+'%';
  $('#memory').oninput=e=>$('#memoryValue').textContent=e.target.value+' ГБ';
}
function accountDialog(playArgs) {
  resumePlay=playArgs;
  if(account) {
    showModal('Профиль Microsoft',`<article class="row"><span class="tile">${icon('user-round')}</span><div class="grow"><h3>${esc(account)}</h3><small>Minecraft Java Edition</small></div></article>
      ${accounts.filter(n=>n!==account).map(n=>btn('chooseAccount',n,'user-round','secondary',n)).join('')}${btn('login','Добавить аккаунт','plus')}<p>Выход завершит текущую сессию Luna на этом компьютере.</p>`,btn('logout','Выйти из аккаунта','log-out'));
  } else {
    showModal('Вход через Microsoft',`<div class="loginMark">${ms}</div>
      <p>Понадобится аккаунт с доступом к Minecraft Java Edition. Luna покажет одноразовый код PortableMC. Введите его на странице Microsoft в браузере.</p>
      <p class="hint">Пароль вводится только у Microsoft. Никому не передавайте код.</p>
      ${playArgs?`<div class="location"><h3>Файлы игры · свободно ${data.free} ГБ</h3><p class="path">${esc(data.root)}</p><p class="hint">Папку можно сменить в настройках до начала загрузки.</p></div>`:''}`,
      cancelBtn+okButton('login','Получить код'));
  }
}
function onEvent(e) {
  if(e.eventName==='notice')notify(e.text,true);
  if(e.eventName==='progress' && $('#busy span')){
    $('#busy span').textContent=e.text;
    if(document.body.classList.contains('opening'))launchStatus(e.text);
  }
  if(e.eventName==='finished'){launchStatus('Сохранение…');showBusy('Сохранение статистики…');}
  if(e.eventName==='running') {
    document.body.classList.remove('opening');document.body.classList.add('playing');syncMotion();launchStatus('В игре');showBusy('Minecraft запущен');
    $('#busy').innerHTML=icon('gamepad-2')+'<span>Игра запущена · '+esc(profile.name)+'</span>'+btn('min','Свернуть','minus','subtle');
  }
  if(e.eventName==='loginCode') {
    showModal('Подтвердите вход',`<p>Откройте ${esc(e.host)} и введите этот код. Не делитесь им с другими людьми.</p>
      <div class="code">${esc(e.code)}</div><p class="hint">Завершите вход в браузере и вернитесь в Luna. Окно закроется автоматически.</p>`,
      btn('cancel','Отмена')+btn('openLogin','Открыть Microsoft','external-link','primary'));
    modal.dataset.auth='true';
  }
}
async function mutate(action,args={},message='',target=null,onSaved=null) {
  if(locked) return;
  locked=true;
  const dialog=modal.open;
  if(dialog) modal.classList.add('pendingAction');
  try {
    const response=await call(action,args);
    if(!response) return;
    if(dialog) modal.close();
    setData(response);
    onSaved?.();
    if(target) navigate(target); else render(false);
    if(message) notify(message);
  } finally { modal.classList.remove('pendingAction'); locked=false; }
}
async function longAction(action,args,text) {
  if(locked) return;
  locked=true;
  modal.close();
  browsing=['install','importPack','play'].includes(action);
  document.body.classList.toggle('opening',action==='play');
  showBusy(text,true);
  if(action==='play'){$('#toast').hidden=true;launchStatus('Подготовка…');}
  try {
    const response=await transfer(action,args,text);
    if(modal.open && !browsing) modal.close();
    setData(response);
    if(browsing)refreshAfterTransfer();else render(false);
    if(action==='importPack') notify('Сборка импортирована.');
    if(action==='install') notify('Моды установлены в сборку «'+profile.name+'».');
    if(action==='login') notify('Вход выполнен.');
    if(action==='play'){versionCache=null;notify('Игра завершена.');}
  } finally {
    if(modal.dataset.auth) {delete modal.dataset.auth; modal.close();}
    document.body.classList.remove('playing','opening');syncMotion();done();
    if(action==='play')launchStatus('');
  }
}
async function play(args={}) {
  if(!account) return accountDialog(args);
  if(!profile.last && !resuming) {
    resumePlay=args;
    showModal('Первый запуск',`<p>PortableMC загрузит Minecraft ${profile.version} и недостающие файлы для сборки «${esc(profile.name)}». При необходимости он добавит Java в папку библиотеки.</p>
      <div class="location"><h3>Свободно ${data.free} ГБ</h3><p class="path">${esc(data.root)}</p>${btn('settings','Выбрать другую папку','folder','smallBtn')}</div>
      <p class="hint">Запускайте только те моды, источникам которых доверяете.</p>`,
      cancelBtn+okButton('firstPlay','Загрузить и играть'));
    return;
  }
  resuming=false;
  await longAction('play',args,'Подготовка Minecraft…');
}
async function prepareMod(id) {
  if(locked) return;
  locked=true;
  showBusy('Проверка зависимостей…');
  try {
    const plan=await call('resolve',{id});
    showModal('Установить в «'+profile.name+'»?',`<p>${profile.loader} ${profile.version} · ${prettyBytes(plan.reduce((n,x)=>n+x.bytes,0))}</p>
      <div class="rows">${plan.map((item,i)=>`<article class="row"><div class="grow"><h3>${esc(item.title)}</h3><small>${i?'Зависимость · ':''}${esc(item.number)}</small></div>${tool('openProject','external-link','Страница проекта',item.project)}</article>`).join('')}</div>
      <p class="hint">Моды выполняют сторонний код. Проверьте авторов на Modrinth перед установкой.</p>`,
      cancelBtn+okButton('install','Установить',id));
  } finally { done(); }
}
async function dispatch(action,value) {
  if(['min','max','close'].includes(action)) { bridge.postMessage({action}); return; }
  if(action==='dismiss') { $('#toast').hidden=true;return; }
  if(action==='cancel') { if(modal.open&&!browsing) modal.close(); return call('cancel'); }
  if(action==='dismissModal') { if(modal.dataset.auth) await call('cancel'); modal.close();return; }
  if(action==='openLogin') return call('openLogin');
  if(action==='openProject' || action==='link') return call(action,{id:value,kind:page==='catalog'?contentKind:'mod'});
  if(locked && !(browsing && browseActions.includes(action))) {
    notify('Операция ещё идёт. Можно просматривать разделы и сборки.');return;
  }
  switch(action) {
    case 'nav': return navigate(value);
    case 'select':
      if(value===profile.id)return navigate('home');
      if(browsing)return notify('Сменить активную сборку можно после окончания операции.');
      catalogText='';catalogOffset=0;
      return mutate('select',{id:value},'', page==='catalog'?'catalog':'home');
    case 'create': return profileDialog('');
    case 'pickPack': {
      locked=true;
      try {
        const info=await call('pickPack');
        if(!info) return;
        confirmPack(info);
      } finally {locked=false;}
      return;
    }
    case 'importPack': {
      const name=$('#packName').value.trim();
      if(!name || config.profiles.some(p=>p.name.toLowerCase()===name.toLowerCase())) throw Error('Укажите уникальное название сборки.');
      return longAction('importPack',{name,full:!!$('#optional')?.checked},'Чтение сборки…');
    }
    case 'edit': return profileDialog(value);
    case 'saveProfile': {
      const file=$('#iconFile');
      if(file.disabled)throw Error('Дождитесь загрузки значка.');
      const src=file.dataset.src;
      const selected=$('input[name=texture]:checked')?.value||file.dataset.fallback;
      return mutate('profile',{...readOptions(),id:value,name:$('#name').value.trim(),loader:$('#loader').value,version:$('#version').value,icon:selected},
        value?'Сборка сохранена.':'Сборка создана.','home',()=>{
          shellConfig=null;
          const key='icon:'+(value||profile.id);
          try{if(src)localStorage.setItem(key,src);else localStorage.removeItem(key);}
          catch{notify('Сборка сохранена, но не хватило места для значка.',true);return;}
        });
    }
    case 'detach':
      return showModal('Убрать сборку из списка?',`<p>«${esc(config.profiles.find(p=>p.id===value).name)}» исчезнет из библиотеки. Моды, миры и остальные файлы сохранятся на диске.</p>`,
        cancelBtn+btn('confirmDetach','Убрать','','destructive',value));
    case 'confirmDetach': return mutate('detach',{id:value},'Сборка убрана из списка.','home');
    case 'settings': return settingsDialog();
    case 'saveSettings': {
      const volume=$('#clickVolume').value;
      return mutate('settings',{number:+$('#memory').value,accent:$('input[name=theme]:checked').value,minimize:$('#minimize').checked,still:$('#still').checked,backup:$('#autoBackup').checked,discordDisabled:!$('#discordEnabled').checked,full:$('#updates')?.checked??true},'Настройки сохранены.',null,()=>localStorage.setItem('clickVolume',volume));
    }
    case 'location': case 'defaultLocation': return mutate(action,{},'Библиотека открыта.','home');
    case 'about':
      return showModal('Luna 2.2.0',`<p>Независимый лаунчер для Minecraft Java Edition на Windows.</p><p>Запуск и вход через PortableMC 5.0.6. Поиск модов — Modrinth.</p>
        <p class="hint">Luna не является официальным продуктом Minecraft. Проект не связан с Mojang или Microsoft и не одобрен ими.</p>`,btn('link','PortableMC','external-link','secondary','engine')+btn('link','Minecraft','external-link','secondary','minecraft'));
    case 'account': return accountDialog(null);
    case 'login': {
      const after=resumePlay;
      await longAction('login',{},'Получение кода Microsoft…');
      if(account && after) await play(after);
      return;
    }
    case 'logout': return mutate('logout',{},'Сессия на этом компьютере завершена.');
    case 'play': return play();
    case 'firstPlay': resuming=true; return play(resumePlay);
    case 'library':return call('open',{section:'library'});
    case 'open':return call('open',{section:value});
    case 'refresh':return mutate('refresh',{},'Список обновлён.');
    case 'jars': return showModal('Локальные моды',`<p>Выберите JAR-файлы для ${profile.loader} ${profile.version}. Luna скопирует их в папку сборки и проверит наличие описания загрузчика.</p><p class="hint">Проверьте версию игры и зависимости. Устанавливайте только моды, источникам которых доверяете.</p>`, cancelBtn+okButton('chooseJars','Выбрать файлы'));
    case 'chooseJars': return mutate('jars',{},'Файлы добавлены в сборку.');
    case 'toggle': return toggleMod(value);
    case 'undo': return runUndo();
    case 'releaseCheck': return checkRelease();
    case 'releasePage': return call('releasePage',{id:value});
    case 'instanceFolder': return call('open',{id:value});
    case 'resolve': return contentKind==='mod'?prepareMod(value):contentDialog(value);
    case 'install': return longAction('install',{id:value},'Загрузка модов…');
    case 'previous': case 'next':
      catalogOffset+=action==='next'?12:-12;screen.scrollTop=0;return loadCatalog();
    case 'resetSearch':catalogOffset=0;catalogText='';$('#query').value='';return loadCatalog();
    case 'retry':return loadCatalog();
    case 'view':return viewShot(+value);
    case 'shotPrev':return viewShot(currentShot-1);
    case 'shotNext':return viewShot(currentShot+1);
    case 'joinWorld':return play({world:value});
    case 'join':return play({address:value});
    case 'newServer':
      return showModal('Новый сервер','<label>Название<input id="serverName" autofocus maxlength="48" placeholder="Сервер друзей"></label><label>Адрес<input id="address" maxlength="259" placeholder="play.example.org:25565"></label>',cancelBtn+okButton('saveServer','Добавить'));
    case 'saveServer': return mutate('server',{name:$('#serverName').value.trim(),address:$('#address').value.trim()},'Сервер добавлен.');
    case 'removeServer': return showModal('Убрать сервер?',`<p>Адрес ${esc(value)} будет удалён из списка Luna.</p>`,cancelBtn+btn('confirmRemove','Убрать','','destructive',value));
    case 'confirmRemove':return mutate('removeServer',{address:value});
    default:return extraAction(action,value);
  }
}
document.addEventListener('click',event=>{
  const button=event.target.closest('button[data-action]');
  if(button) dispatch(button.dataset.action,button.dataset.value).catch(inlineError);
});
document.addEventListener('submit',e=>{
  e.preventDefault();
  if(e.target.id!=='searchbar' || (locked&&!browsing)) return;
  catalogText=$('#query').value.trim();catalogOffset=0;loadCatalog();
});
modal.addEventListener('cancel',e=>{
  if(modal.classList.contains('pendingAction')) e.preventDefault();
  else if(modal.dataset.auth) call('cancel').catch(report);
});
document.addEventListener('keydown',e=>{
  if(modal.open) {
    if(e.key==='Enter' && e.target.matches('input[type="text"], input:not([type])')) {
      e.preventDefault();modal.querySelector('footer .primary')?.click();
    }
    if($('.photo') && ['ArrowLeft','ArrowRight'].includes(e.key)) dispatch(e.key==='ArrowLeft'?'shotPrev':'shotNext').catch(inlineError);
  } else if((!locked||browsing) && e.key==='Escape' && page!=='home') navigate('home');
  else if(e.ctrlKey && e.key.toLowerCase()==='n' && !locked) {e.preventDefault();profileDialog('');}
});
async function boot() {
  try {
    setData(await call('init'));
    render();
    $('#boot').hidden=true;
    if(!deployed && integrations.autoUpdate!==false)checkRelease();
  } catch(err) {
    $('#boot').textContent=err.message;
  }
}
boot();

function confirmPack(info){
        showModal('Импорт сборки',`<label>Название<input id="packName" value="${esc(info.name)}" maxlength="40" autofocus></label>
          <p> Minecraft ${esc(info.version)} · ${esc(info.loader)} ${esc(info.loaderVersion)}<br>
          Файлов для загрузки — ${info.count} (до ${prettyBytes(info.bytes)}). В архиве ещё ${info.local}.</p>
          ${shareDiff(info)}
          ${info.optional?`<label class="check">Добавить необязательные файлы (${info.optional})<input type="checkbox" id="optional"></label>`:''}
          <p class="hint">Импортируйте сборки только из доверенных источников. Моды могут выполнять код на компьютере.</p>`,cancelBtn+okButton('importPack','Импортировать'));
}
