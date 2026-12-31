'use strict';
function shortcut(target,index,title,subtitle) {
  return `<button class="shortcut" ${href('nav',target)}>
    ${imageItem(index)}<span class="shortcutText"><strong>${title}</strong><small>${esc(subtitle)}</small></span>${icon('chevron-right')}
  </button>`;
}
function home() {
  const count=enabledMods();
  const length=profile.name.length;
  const time=profile.seconds<60?'меньше минуты':Math.floor(profile.seconds/3600)+' ч '+Math.floor(profile.seconds%3600/60)+' мин';
  return `<div class="hero">
      <div class="edition">Minecraft <span></span> Java Edition</div>
      <h1 class="${length>24?'longTitle':length>14?'midTitle':''}" title="${esc(profile.name)}">${esc(profile.name)}</h1>
      ${profile.description?`<p class="tagline">${esc(profile.description)}</p>`:''}
      ${profile.last?`<div class="playtime">${icon('clock-3')}${time} в игре <i></i> Последний запуск ${esc(profile.last)}</div>`:''}
      <div class="launch">
        <button class="play" ${href('play')}>${icon('play')}Играть</button>
        <button class="version" ${href('edit',profile.id)} title="Настроить версию игры">
          <span><small>Версия игры</small><strong>${profile.version} · ${profile.loader}</strong></span>${icon('chevron-down')}
        </button>
        ${tool('open','folder','Открыть папку этой сборки','','folder')}
      </div>
      ${data.worlds.length?btn('joinWorld','Продолжить · '+data.worlds[0].name,'play','continueWorld',data.worlds[0].name):''}
    </div>
    <section class="quick">
      <div class="quickTitle"><h2>Быстрый доступ</h2>${btn('theme',scenery[profile.theme]||'Пейзаж','palette','smallBtn sceneButton')}${tool('refresh','refresh-cw','Обновить содержимое')}</div>
      <div class="cards">
        ${shortcut('mods',0,'Моды',data.mods.length?plural(count,'мод включён','мода включено','модов включено'):'Добавить моды')}
        ${shortcut('worlds',1,'Миры',data.worlds.length?plural(data.worlds.length,'сохранение','сохранения','сохранений'):'Одиночная игра')}
        ${shortcut('shots',2,'Скриншоты',data.shots.length?plural(data.shots.length,'снимок','снимка','снимков'):'Галерея сборки')}
      </div>
    </section>`;
}
function heading(title,tools='',back='home') {
  return `<div class="crumb">${tool('nav','arrow-left','Назад',back)}<span>${esc(profile.name)}</span><i></i>${profile.loader} ${profile.version}</div>
    <div class="pageHead"><h1>${title}</h1><div>${tools}</div></div>`;
}
function empty(title,details,glyph,action='') {
  return `<section class="empty">${typeof glyph==='number'?imageItem(glyph):icon(glyph)}
      <h2>${esc(title)}</h2><p>${esc(details)}</p>${action}</section>`;
}
function vanilla() {
  return empty('Модам нужен загрузчик','Выберите сборку Fabric, Forge, NeoForge или Quilt в боковой панели либо создайте новую.',0,btn('create','Создать сборку','plus','primary'));
}
function mods() {
  const options=tool('refresh','refresh-cw','Обновить')+tool('open','folder','Открыть папку модов','mods')+
    (profile.loader==='Vanilla'?'':tool('checkUpdates','download','Обновить все моды')+btn('jars','Из файла','upload')+btn('nav','Каталог','compass','primary','catalog'));
  const head=heading('Мои моды',options);
  if(profile.loader==='Vanilla') return head+vanilla();
  if(!data.mods.length) return head+empty('Добавьте первый мод','В каталоге уже выбран ваш загрузчик и версия игры. Можно также добавить JAR-файлы с компьютера.',0,btn('nav','Перейти в каталог','compass','primary','catalog'));
  return head+`<p class="hint">Включено ${enabledMods()} из ${data.mods.length}. Изменения применятся при следующем запуске.</p><div class="rows">${data.mods.map(m=>`
    <article class="row"><span class="tile">${icon('puzzle')}</span>
      <div class="grow"><h3 title="${esc(m.title)}">${esc(m.title)}</h3><small title="${esc(m.file)}">${esc(m.file)}</small></div>
      ${m.project?tool('openProject','external-link','Страница на Modrinth',m.project):''}
      <button class="switch" ${href('toggle',m.file)} aria-label="${esc(m.title)}" role="switch" aria-checked="${m.enabled}"></button>
    </article>`).join('')}</div>`;
}
function catalog() {
  return heading('Каталог',btn('nav','Мои моды','puzzle','secondary','mods'))+
    contentTabs()+(profile.loader==='Vanilla' && contentKind==='mod'?vanilla():`<form id="searchbar" role="search">
      ${icon('search')}<input type="search" aria-label="Поиск модов" id="query" placeholder="Поиск на Modrinth" maxlength="90" value="${esc(catalogText)}" autocomplete="off">
      <button class="btn primary" type="submit">Найти</button></form>
      <div id="results" aria-live="polite"></div>`);
}
function catalogCard(item) {
  const cover=/^https:\/\/cdn\.modrinth\.com\/data\//.test(item.icon_url)?`<img loading="lazy" src="${esc(item.icon_url)}" alt="">`:icon('box');
  const present=data.mods.find(m=>m.project===item.project_id);
  const downloads=new Intl.NumberFormat('ru-RU',{notation:'compact',maximumFractionDigits:1}).format(item.downloads);
  return `<article class="catalogCard" data-project="${esc(item.project_id)}"><div class="row"><span class="cover">${cover}</span><div class="grow"><h3 title="${esc(item.title)}">${esc(item.title)}</h3>
      <small>${esc(item.author)}</small></div>${tool('details','info','Подробнее о проекте',item.project_id)}</div>
      <p title="${esc(item.description)}">${esc(item.description)}</p><footer>
        <small>${icon('download')}${downloads}</small>${present?btn('nav',present.enabled?'Установлен':'Отключён','check','subtle','mods'):btn('resolve','Установить','plus','smallBtn',item.project_id)}
      </footer></article>`;
}
async function loadCatalog() {
  if(profile.loader==='Vanilla' && contentKind==='mod')return;
  const epoch=++requestEpoch;
  const result=$('#results');
  result.innerHTML=`<div class="pending">${icon('loader-circle','spin')}Ищем совместимые моды…</div>`;
  try {
    const response=await call('search',{query:catalogText,number:catalogOffset,kind:contentKind});
    if (epoch!==requestEpoch) return;
    if(!response.hits.length) {
      result.innerHTML=empty('Ничего не найдено','Измените запрос или выберите другую сборку.','search',btn('resetSearch','Сбросить поиск','rotate-ccw'));
      return;
    }
    result.innerHTML=`<p class="hint">Modrinth · ${contentKind==='modpack'?'Все версии':(contentKind==='mod'?profile.loader+' · ':'')+'Minecraft '+esc(profile.version)}</p>
      <div class="catalogGrid">${response.hits.map(catalogCard).join('')}</div>
      <div class="pager">${catalogOffset?btn('previous','Назад','arrow-left'):''} <span>Страница ${1+catalogOffset/12}</span>
      ${response.total_hits>catalogOffset+12 && catalogOffset<9900?btn('next','Далее','arrow-right'):''}</div>`;
  } catch(err) {
    if(epoch===requestEpoch) result.innerHTML=empty('Каталог недоступен',err.message,'circle-alert',btn('retry','Повторить','refresh-cw'));
  }
}
function worlds() {
  const head=heading('Миры',tool('refresh','refresh-cw','Обновить')+btn('importWorld','Импорт мира','folder-input')+tool('open','folder','Папка миров','saves'));
  if(!data.worlds.length) return head+empty('Первый мир ждёт','Создайте мир в одиночной игре или скопируйте папку сохранения с файлом level.dat в папку миров.',1,btn('play','Играть','play','primary'));
  return head+`<div class="rows">${data.worlds.map(w=>`<article class="row">
      ${block('grass')}<div class="grow"><h3>${esc(w.name)}</h3><small>${esc(w.date)}</small></div>
      ${btn('joinWorld','Играть','play','secondary',w.name)}</article>`).join('')}</div>
      <p class="hint">Быстрый вход в мир доступен с версии 1.20. В старых версиях выберите мир в меню игры.</p>`;
}
function shots() {
  const head=heading('Скриншоты',tool('refresh','refresh-cw','Обновить')+btn('open','Папка снимков','folder','secondary','screenshots'));
  if(!data.shots.length) return head+empty('Снимки появятся здесь','Нажмите F2 в игре, чтобы сохранить свой первый скриншот.',2);
  return head+`<div class="gallery">${data.shots.map((s,i)=>`<button ${href('view',i)} title="${esc(s.name)}"><img alt="${esc(s.name)}" data-index="${i}"><span>${esc(s.date)}</span></button>`).join('')}</div>`;
}
let observer, currentShot;
function loadShots() {
  observer?.disconnect();
  observer=new IntersectionObserver(entries=>{
    for(const entry of entries) if(entry.isIntersecting) {
      const img=entry.target;
      observer.unobserve(img);
      call('picture',{file:data.shots[+img.dataset.index].name}).then(src=>img.src=src).catch(()=>img.alt='Снимок недоступен');
    }
  },{root:screen});
  document.querySelectorAll('.gallery img').forEach(img=>observer.observe(img));
}
async function viewShot(index) {
  currentShot=(index+data.shots.length)%data.shots.length;
  const item=data.shots[currentShot];
  showModal(item.name,'<div class="photo"><img alt="Просмотр скриншота"></div>',
    tool('shotPrev','chevron-left','Предыдущий')+`<span>${currentShot+1} / ${data.shots.length}</span>`+tool('shotNext','chevron-right','Следующий'),true);
  const img=$('.photo img');
  img.src=await call('picture',{file:item.name,full:true});
}
function servers() {
  const head=heading('Серверы',btn('newServer','Добавить сервер','plus','primary'));
  if(!config.servers.length) return head+empty('Сохраните адрес сервера','Выберите сборку слева и подключайтесь к серверу прямо из Luna. Адреса хранятся только в этой библиотеке.','server',btn('newServer','Добавить сервер','plus','secondary'));
  return head+`<div class="rows">${[...config.servers].sort((a,b)=>Number(config.favoriteServers.includes(b.address))-Number(config.favoriteServers.includes(a.address))).map(s=>`<article class="row">
    <span class="tile">${icon('server')}</span><div class="grow"><h3>${esc(s.name)}</h3><small>${esc(s.address)}</small><small class="serverStatus" aria-live="polite"></small></div>
    ${tool('status','network','Проверить пинг и онлайн',s.address)}${tool('favoriteServer','star','Избранное',s.address,config.favoriteServers.includes(s.address)?'lit':'')}${tool('removeServer','trash-2','Убрать сервер из списка',s.address)}${btn('join','Войти','play','secondary',s.address)}
    </article>`).join('')}</div>`;
}
