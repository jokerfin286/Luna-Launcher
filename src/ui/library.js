'use strict';
let dragging='', libraryQuery='', filterType='all', groupFilter='', versionQuery='', newest=true;
let versionCache=null, releaseRequest, requestedBuild=0;
const ordered=()=>[...config.profiles].sort((a,b)=>Number(b.favorite)-Number(a.favorite));
function wireDrag(){
  document.querySelectorAll('[data-key]').forEach(row=>{
    row.ondragstart=e=>{dragging=row.dataset.key;e.dataTransfer.setData('text/plain',dragging);e.dataTransfer.effectAllowed='move';};
    row.ondragover=e=>{if(dragging){e.preventDefault();row.classList.add('dropzone');}};
    row.ondragleave=()=>row.classList.remove('dropzone');
    row.ondragend=()=>{dragging='';document.querySelectorAll('.dropzone').forEach(n=>n.classList.remove('dropzone'));};
    row.ondrop=e=>{
      e.preventDefault();
      const id=dragging,target=row.dataset.key;
      dragging='';row.classList.remove('dropzone');
      if(!id||target===id||locked)return;
      if(config.profiles.find(p=>p.id===id).favorite!==config.profiles.find(p=>p.id===target).favorite)return notify('Избранные сборки всегда закреплены сверху.');
      mutate('reorder',{id,target}).catch(report);
    };
  });
}
function library(){
  const groups=[...new Set(config.profiles.map(p=>p.group).filter(Boolean))];
  if(!groups.includes(groupFilter)&&groupFilter!=='*')groupFilter='';
  return heading('Библиотека',tool('library','folder-open','Папка сборок')+btn('importOptions','Импорт','folder-input')+btn('create','Создать','plus','primary'))+
    `<div class="filterBar"><input id="findBundle" type="search" placeholder="Поиск по названию, версии или загрузчику" aria-label="Поиск сборок" value="${esc(libraryQuery)}">
    <select id="groupFilter" aria-label="Группа"><option value="">Все группы</option><option value="*" ${groupFilter==='*'?'selected':''}>Избранное</option>${groups.map(g=>option(g,groupFilter)).join('')}</select></div>
    <div class="bundleGrid" id="bundles"></div>`;
}
function drawBundles(){
  const filtered=ordered().filter(p=>(!groupFilter||(groupFilter==='*'?p.favorite:p.group===groupFilter)) &&
    [p.name,p.group,p.description,p.version,p.loader].join(' ').toLowerCase().includes(libraryQuery.toLowerCase()));
  $('#bundles').innerHTML=filtered.map(p=>`<article class="bundle" draggable="true" data-key="${p.id}">
    <div class="coverArt"><button class="coverButton" ${href("goProfile",p.id)} aria-label="Открыть ${esc(p.name)}"><img src="assets/${p.theme==='custom'?'dusk':activeTheme(p.theme)}.png" alt=""></button>
    ${tool('star','star',p.favorite?'Открепить':'В избранное',p.id,p.favorite?'lit':'')}
    <small>${esc(p.group||p.loader)} · ${esc(p.version)}</small></div>
    <button class="bundleInfo" ${href("goProfile",p.id)}><h3>${esc(p.name)}</h3><p>${esc(p.description||p.loader+' · '+(p.seconds?Math.floor(p.seconds/60)+' мин в игре':'Новая сборка'))}</p></button>
    <footer>${btn('goProfile','Открыть','arrow-right','smallBtn',p.id)}
    ${p.id===profile.id?tool('export','upload','Экспорт .mrpack'):''}${tool('duplicate','copy','Дублировать',p.id)}${tool('edit','sliders-horizontal','Параметры',p.id)}</footer>
  </article>`).join('')||'<p class="hint">Сборки не найдены.</p>';
  wireDrag();
}
function themePicker(current,custom){
  return `<fieldset><legend>Пейзаж</legend><div class="swatches">${Object.entries(scenery).filter(([id])=>id!=='custom'||custom).map(([id,title])=>
    `<label><input type="radio" name="scenery" value="${id}" ${current===id?'checked':''}><span><img src="assets/${id==='custom'?'dusk':activeTheme(id)}.png" alt="">${title}</span></label>`).join('')}</div></fieldset>`;
}
const effects={auto:'По пейзажу',rain:'Дождь',winter:'Снег',forest:'Светлячки',sakura:'Лепестки',none:'Без эффекта'};
const selectedEffect=()=>$('input[name=effect]:checked')?.value||'auto';
function effectPicker(p){
  const current=Object.hasOwn(effects,p.effect)?p.effect:'auto';
  const previews={auto:'dusk',rain:'ocean',winter:'winter',forest:'forest',sakura:'sakura',none:'end'};
  return `<fieldset><legend>Эффект на главной</legend><div class="swatches effects">${Object.entries(effects).map(([id,title])=>
    `<label><input type="radio" name="effect" value="${id}" ${current===id?'checked':''}><span><i class="effectPreview ${id}"><img src="assets/${previews[id]}.png" alt="">${!['auto','none'].includes(id)?'<b></b>'.repeat(8):''}</i>${title}</span></label>`).join('')}</div></fieldset>`;
}
function themeDialog(){
  showModal('Оформление сборки',themePicker(profile.theme,profile.custom)+effectPicker(profile)+
    `<p class="hint">«По времени» меняет фон утром, днём, вечером и ночью. Для своего фона подойдёт картинка или видео MP4 / WebM до 150 МБ.</p>`,
    btn('wall','Свой файл','upload','secondary push')+cancelBtn+okButton('applyTheme','Применить'));
}
function profileOptions(p){
  const recommended=Math.min(8,Math.max(1,Math.floor((data.memory||8)*.45)));
  return `<details class="fold"><summary>Описание, группа и оформление</summary><div>
    <label>Описание<input id="description" maxlength="140" placeholder="О чём эта сборка" value="${esc(p.description)}"></label>
    <label>Группа<input id="group" maxlength="30" placeholder="Например, С друзьями" value="${esc(p.group)}"></label>
    <label class="check">Закрепить в избранном<input id="pinned" type="checkbox" ${p.favorite?'checked':''}></label>
    ${themePicker(p.theme||'dusk',p.custom)}${effectPicker(p)}</div></details>
    <details class="fold"><summary>Java, производительность и окно</summary><div>
    <label>Версия загрузчика<select id="build"><option value="">Автоматически</option>${p.loaderVersion?option(p.loaderVersion,p.loaderVersion):''}</select></label>
    
    <label>Источник Java<select id="java"><option value="">Автоматически</option><option value="system" ${p.java==='system'?'selected':''}>Только системная</option><option value="mojang" ${p.java==='mojang'?'selected':''}>От Mojang</option></select></label>
    <div class="pair"><label>Память<select id="ram"><option value="0">Общая · ${config.memory} ГБ</option>${Array.from({length:32},(_,i)=>`<option value="${i+1}" ${p.ram===i+1?'selected':''}>${i+1} ГБ</option>`).join('')}</select></label>
    <label>Разрешение<select id="resolution"><option value="">По умолчанию</option>${['854x480','1280x720','1600x900','1920x1080','2560x1440','3840x2160'].map(x=>option(x,p.resolution)).join('')}</select></label></div>
    <p class="hint">Ориентир для этого ПК — ${recommended} ГБ. Пресеты меняют лимит памяти и размер окна.</p>
    <div class="filters">${['Экономный','Баланс','Качество'].map((x,i)=>btn('preset',x,'','smallBtn',i)).join('')}</div></div></details>`;
}
function readOptions(){
  return {effect:selectedEffect(),description:$('#description').value.trim(),group:$('#group').value.trim(),theme:$('input[name=scenery]:checked')?.value||'dusk',favorite:$('#pinned').checked,java:$('#java').value,number:+$('#ram').value,resolution:$('#resolution').value,build:$('#build').value};
}
async function loadBuilds(){
  const seq=++requestedBuild;
  const select=$('#build'), hint=$('#buildHint'), loader=$('#loader').value, version=$('#version').value;
  const previous=select.value;
  select.innerHTML='<option value="">Автоматически</option>';
  select.disabled=loader==='Vanilla';
  if(previous&&!select.disabled)select.add(new Option(previous,previous,true,true));
  if(select.disabled){hint.textContent='Vanilla работает без загрузчика.';return;}
  hint.textContent='Проверяем совместимость…';
  try {
    const list=await call('loaders',{version,loader});
    if(seq!==requestedBuild || !select.isConnected)return;
    const items=[...new Set([previous,...list].filter(Boolean))];
    select.innerHTML='<option value="">Автоматически</option>'+items.map(b=>option(b,previous)).join('');
    select.value=previous;
    hint.textContent=list.length?'Доступно версий загрузчика — '+list.length: 'Совместимые версии не найдены. Проверьте сочетание.';
  }catch{if(seq===requestedBuild)hint.textContent='Каталог недоступен. Подбор при запуске.';}
}
function profileFields(p){
  for(const id of ['version','loader'])$('#'+id).onchange=()=>{$('#build').value='';loadBuilds();};
  loadBuilds();
}
function versions(){
  return heading('Версии Minecraft',tool('reloadVersions','refresh-cw','Обновить список'))+
    `<div class="filterBar"><input id="findVersion" type="search" aria-label="Номер версии" placeholder="Поиск, например 1.21.1 или 24w" value="${esc(versionQuery)}">${btn('sortVersions',newest?'Сначала новые':'Сначала старые','sliders-horizontal')}</div>
    <div class="filters">${Object.entries({all:'Все',release:'Релизы',snapshot:'Снапшоты',old_beta:'Beta',old_alpha:'Alpha',installed:'На диске',stars:'Избранное'}).map(([id,label])=>btn('filterVersion',label,'',filterType===id?'smallBtn active':'smallBtn',id)).join('')}</div>
    <p id="countVersion" class="hint"></p><div id="versionsList" class="rows"></div>`;
}
let versionLimit=40;
async function drawVersions(){
  const list=$('#versionsList');
  if(!list)return;
  if(!versionCache){
    list.innerHTML=`<div class="pending">${icon('loader-circle','spin')}Список Mojang…</div>`;
    try{releaseRequest??=call('manifest');versionCache=await releaseRequest;}
    catch{versionCache={offline:true,items:gameVersions.map(id=>({id,type:'release',date:''}))};}
    finally{releaseRequest=null;}
  }
  if(!list.isConnected)return;
  const items=versionCache.items.filter(v=>(filterType==='all'||filterType===v.type || (filterType==='installed'&&v.installed) || (filterType==='stars'&&config.favorites.includes(v.id)))&&v.id.toLowerCase().includes(versionQuery.toLowerCase()));
  if(!newest)items.reverse();
  $('#countVersion').textContent=(versionCache.offline?'Локальный список':'Каталог Mojang')+' · '+items.length+' · Выберите версию для новой сборки или копии текущей.';
  list.innerHTML=items.slice(0,versionLimit).map(v=>`<article class="row versionRow">${block(({release:'grass',snapshot:'amethyst',old_alpha:'lava',old_beta:'snow'})[v.type])}
    <div class="grow"><h3>${esc(v.id)}</h3><small>${({release:'Релиз',snapshot:'Снапшот',old_alpha:'Alpha',old_beta:'Beta'})[v.type]} · ${esc(v.date)} ${v.installed?' · На диске':''}</small></div>
    ${tool('favoriteVersion','star','Избранное',v.id,config.favorites.includes(v.id)?'lit':'')}
    ${tool('migrate','copy','Проверить моды и создать копию для этой версии',v.id)}
    ${btn('useVersion','Создать','plus','smallBtn',v.id)}</article>`).join('')+
    (items.length>versionLimit?btn('moreVersions','Показать ещё','chevron-down'):'');
}
function copyDialog(id,version){
  const p=config.profiles.find(p=>p.id===id);
  const title=p.name.slice(0,20)+' · '+(version||'копия');
  showModal(version?'Копия для Minecraft '+version:'Дублировать сборку',
    `<label>Название<input id="copyName" autofocus value="${esc(title.slice(0,40))}" maxlength="40"></label>
    ${version?`<label>Загрузчик<select id="copyLoader">${loaders.map(x=>option(x,p.loader)).join('')}</select></label>`:''}
    <p>${version?'При переходе на другую версию или загрузчик моды в копии будут отключены. Перед открытием мира проверьте его совместимость.':'Скопируются миры, моды, настройки и скриншоты. Исходная сборка сохранится.'}</p>
    <div id="migration" data-version="${esc(version)}"></div>`,
    cancelBtn+okButton(version?'checkMigration':'doCopy',version?'Проверить моды':'Создать копию',id));
  if(version)$('#copyLoader').onchange=()=>{$('#migration').textContent='';modal.querySelector('footer .primary').dataset.action='checkMigration';modal.querySelector('footer .primary').textContent='Проверить моды';};
}
function importOptions(){
  showModal('Импорт сборки',`<p>Создадим отдельную копию. Сессии аккаунтов и файлы запуска не импортируются.</p>
    ${btn('pickPack','Архив Modrinth · .mrpack','file-archive')}
    ${btn('folderProfile','Папка игры другого лаунчера','folder-input')}
    ${data.legacy?btn('legacyPrompt','Перенести библиотеку Luma','layers-3'):''}`);
}
function vault(){
  return heading('Копии и диагностика',tool('backups','folder','Открыть папку копий')+btn('backup','Создать копию','archive','primary'))+
    `<article class="row"><span class="tile">${icon('wrench')}</span><div class="grow"><h3>Проверка сборки</h3><small>Архивы, дубликаты, память, журнал игры</small></div>${btn('diagnose','Проверить','search')}</article>
    <h2 class="sectionTitle">История копий</h2><p class="hint">Восстановление создаёт отдельную сборку. ${config.automaticBackup?'Автокопирование миров включено.':'Автокопирование отключено.'}</p>
    <div class="rows">${data.history?.map(h=>`<article class="row">${icon('archive')}<div class="grow"><h3>${h.worlds?'Миры':'Сборка'} · ${esc(h.date)}</h3><small>${prettyBytes(h.size)}</small></div>${btn('restorePrompt','Восстановить','rotate-ccw','smallBtn',h.file)}</article>`).join('')||'<p>У сборки пока нет копий.</p>'}</div>`;
}
