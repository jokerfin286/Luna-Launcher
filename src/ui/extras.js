'use strict';
let contentKind='mod', skinRevision=0;
const kinds={mod:'Моды',modpack:'Сборки',shader:'Шейдеры',resourcepack:'Ресурспаки',datapack:'Датапаки'};
const transfers=[];
function contentTabs(){
  return `<div class="filters">${Object.entries(kinds).map(([k,label])=>btn('category',label,'',k===contentKind?'smallBtn active':'smallBtn',k)).join('')}${btn('nav','Карты','','smallBtn','worlds')}</div>`;
}
function afterPage(){
  if(page==='library'){
    drawBundles();
    $('#findBundle').oninput=e=>{libraryQuery=e.target.value;drawBundles()};
    $('#groupFilter').onchange=e=>{groupFilter=e.target.value;drawBundles()};
  }
  if(page==='versions'){
    drawVersions();
    $('#findVersion').oninput=e=>{versionQuery=e.target.value;versionLimit=40;drawVersions()};
  }
  if(page==='wardrobe'){
    if(wardrobeMode==='profile'){previewLocal=false;loadStats();}
    if(wardrobeMode==='skin')skinList();
    skinPreview();
  }
}
async function transfer(action,args,text){
  if(action==='login')return call(action,args);
  const event={title:text.replace(/…$/,''),date:new Date().toLocaleTimeString('ru-RU'),state:'В процессе',profile:profile.name};
  transfers.unshift(event);if(transfers.length>60)transfers.pop();
  try{const r=await call(action,args);event.state='Готово';return r;}
  catch(err){event.state=err.message;throw err;}
}
function downloads(){
  return heading('Загрузки',btn('nav','Каталог','compass','primary','catalog'))+
    (transfers.length?`<p class="hint">Операции текущего сеанса</p><div class="rows">${transfers.map(t=>`<article class="row">${icon(t.state==='Готово'?'circle-check':'info')}<div class="grow"><h3>${esc(t.title)} · ${esc(t.profile)}</h3><p class="hint">${esc(t.state)}</p></div><small>${t.date}</small></article>`).join('')}</div>`:empty('Здесь будут ваши загрузки','Установка модов, сборок и запуск игры отображаются в течение текущего сеанса.','download'));
}
async function job(action,args={},message='',target=null){
  if(locked)return;
  locked=true;browsing=['getContent','applyUpdates'].includes(action);modal.close();showBusy(message||'Подготовка…',['getContent','applyUpdates','checkUpdates'].includes(action));
  try{
    const response=['applyUpdates','getContent'].includes(action)?await transfer(action,args,message):await call(action,args);
    if(response?.library){setData(response);if(browsing)refreshAfterTransfer();else if(target)navigate(target);else render(false);notify('Готово');}
    return response;
  }finally{done();}
}
async function details(id){
  const epoch=requestEpoch;
  const item=browsing?await call('details',{id}):await job('details',{id},'Загрузка описания…');
  if(epoch!==requestEpoch||modal.open)return;
  const photos=item.images.filter(s=>/^https:\/\/cdn\.modrinth\.com\/data\//.test(s));
  showModal(item.title,`<p>${esc(item.description)}</p><p class="hint">Modrinth · ${item.downloads.toLocaleString('ru-RU')} загрузок</p>
  <div class="showcase">${photos.map(src=>`<img src="${esc(src)}" alt="Иллюстрация проекта">`).join('')}</div>`,
  btn('openProject','На Modrinth','external-link','secondary',id)+okButton('resolve','Установить',id),photos.length>0);
}
async function contentDialog(id){
  if(contentKind==='datapack'&&!data.worlds.length)throw Error('Сначала создайте или импортируйте мир.');
  const [file]=await job('resolveContent',{id,kind:contentKind},'Проверка файла…');
  const label=contentKind==='modpack'?'Сначала загрузим архив, затем предложим импорт в новую сборку.':contentKind==='shader'?'Для использования нужен совместимый мод шейдеров.':'Включите загруженный набор в игре.';
  showModal(file.title,`<p>${esc(file.filename)} · ${prettyBytes(file.bytes)}</p>${contentKind==='datapack'?`<label>Мир<select id="worldChoice">${data.worlds.map(w=>option(w.name,'')).join('')}</select></label>`:''}<p class="hint">${label}</p>`,cancelBtn+okButton('getContent','Загрузить',id));
}
async function extraAction(action,value){
  switch(action){
    case 'goProfile':return dispatch('select',value);
    case 'star':return favoriteChange('star',{id:value});
    case 'theme':return themeDialog();
    case 'applyTheme':return mutate('setTheme',{theme:$('input[name=scenery]:checked').value,effect:selectedEffect()});
    case 'wall':return mutate('wall',{},'Фон обновлён.');
    case 'preset':{
      const medium=Math.min(8,Math.max(1,Math.floor((data.memory||8)*.45)));
      $('#ram').value=[Math.min(2,medium),medium,Math.min(12,Math.max(1,Math.floor((data.memory||8)*.65)))][+value];
      $('#resolution').value=['854x480','1280x720','1920x1080'][+value];return;
    }
    case 'chooseAccount':return mutate('chooseAccount',{name:value},'Аккаунт выбран.');
    case 'importOptions':return importOptions();
    case 'legacyPrompt':return showModal('Перенос из Luma','<p>Профили, миры, моды, скриншоты и список серверов будут скопированы в выбранную библиотеку. Закройте Luma и Minecraft перед копированием. Убедитесь, что на диске достаточно места.</p>',cancelBtn+okButton('legacy','Копировать'));
    case 'legacy':return job('legacy',{},'Копирование библиотеки…','library');
    case 'folderProfile':{
      profileDialog('');$('#modalTitle').textContent='Импорт игровой папки';
      modal.querySelector('footer .primary').dataset.action='importFolder';
      modal.querySelector('footer .primary').textContent='Выбрать папку';
      modal.querySelectorAll('details').forEach(n=>n.hidden=true);
      $('#name').value='Моя сборка';return;
    }
    case 'importFolder':return mutate('importFolder',{name:$('#name').value.trim(),version:$('#version').value,loader:$('#loader').value},'Сборка скопирована.','home');
    case 'importWorld':return mutate('importWorld',{},'Мир скопирован.');
    case 'duplicate':return copyDialog(value);
    case 'migrate':return copyDialog(profile.id,value);
    case 'checkMigration':{
      const node=$('#migration'),loader=$('#copyLoader');
      loader.disabled=true;locked=true;
      try{
        node.textContent='Проверяем доступность модов…';
        const r=await call('checkMigration',{id:value,loader:loader.value,version:node.dataset.version});
        if(!node.isConnected)return;
        node.innerHTML=`<p>Проверено модов — ${r.count}. Без подходящей версии — ${r.unavailable.length}. Не определено — ${r.unknown.length}.</p><p class="hint">${esc([...r.unavailable,...r.unknown].join(', '))}</p>`;
        modal.querySelector('footer .primary').dataset.action='doCopy';
        modal.querySelector('footer .primary').textContent='Создать копию';
      }finally{loader.disabled=false;locked=false;}
      return;
    }
    case 'doCopy':return mutate('duplicate',{id:value,name:$('#copyName').value.trim(),version:$('#migration').dataset.version||null,loader:$('#copyLoader')?.value},'Копия создана.','home');
    case 'export':return job('export',{},'Экспорт списка модов .mrpack…');
    case 'filterVersion':filterType=value;versionLimit=40;return render();
    case 'reloadVersions':versionCache=null;return drawVersions();
    case 'sortVersions':newest=!newest;return render();
    case 'favoriteVersion':return favoriteChange('favoriteVersion',{version:value});
    case 'moreVersions':versionLimit+=60;return drawVersions();
    case 'useVersion':return profileDialog('',value);
    case 'category':contentKind=value;catalogText='';catalogOffset=0;return render();
    case 'details':return details(value);
    case 'getContent':{
      const r=await job('getContent',{id:value,world:$('#worldChoice')?.value},'Загрузка · '+kinds[contentKind]);
      if(r?.pack)confirmPack(r.pack);return;
    }
    case 'checkUpdates':{
      const list=await job('checkUpdates',{},'Проверяем обновления…');
      if(!list.length)return notify('Обновлений для активных модов из каталога нет.');
      return showModal('Обновление модов',`<p>Сначала Luna сохранит полную резервную копию. Локальные JAR и отключённые моды не обновляются.</p>
        <div class="rows">${list.map(m=>`<article class="row"><div class="grow"><h3>${esc(m.title)}</h3><small>${esc(m.number)}</small></div></article>`).join('')}</div>`,cancelBtn+okButton('applyUpdates','Обновить все'));
    }
    case 'applyUpdates':return job('applyUpdates',{},'Обновление модов…','mods');
    case 'diagnose':{
      const results=await job('diagnose',{},'Проверка файлов…');
      return showModal('Проверка файлов',results.map(s=>'<p>'+esc(s)+'</p>').join('')||'<p>Известных признаков ошибок нет.</p>',btn('open','Папка журналов','folder','secondary','logs')+okButton('dismissModal','Закрыть'));
    }
    case 'backup':return job('backup',{},'Резервная копия…');
    case 'backups':return call('backups');
    case 'restorePrompt':return showModal('Восстановить в новую сборку',`<label>Название<input id="restoreName" autofocus maxlength="40" value="${esc(profile.name.slice(0,20))} · восстановлено"></label><p>${value.startsWith('worlds-')?'Эта копия содержит только миры. Перед запуском верните нужные моды.':'Текущая сборка останется без изменений.'}</p>`,cancelBtn+okButton('restore','Восстановить',value));
    case 'restore':return mutate('restore',{file:value,name:$('#restoreName').value.trim()},'Восстановлено.','home');
    case 'favoriteServer':return favoriteChange('favoriteServer',{address:value});
    case 'status':{
      const row=[...document.querySelectorAll('[data-action=status]')].find(x=>x.dataset.value===value);
      const label=row.closest('.row').querySelector('.serverStatus');
      row.disabled=true;label.textContent='Проверка…';
      try{
        const r=await call('status',{address:value});
        label.textContent=[r.ms+' мс',r.players?r.players.online+' / '+r.players.max+' игроков':'',r.version].filter(Boolean).join(' · ');
      }catch{label.textContent='Ответ не получен';}finally{row.disabled=false;}
      return;
    }
    case 'wardrobeTab':wardrobeMode=value;return render(false);
    case 'capeChoice':return $('#model')?.chooseCape(value);
    case 'retryAvatar':avatarCache=null;capeCache=null;capeChoice='current';previewLocal=false;return render(false);
    case 'skin':{
      const response=await call('skin');
      if(response){skinRevision++;previewLocal=true;setData(response);render(false);}
      return;
    }
    case 'skinPage':return call('skinPage');
    default:return profileAction(action,value);
  }
}
let wardrobeMode='profile',previewLocal=false,capeChoice='current',avatarCache,capeCache;
function wardrobe(){
  const cape=wardrobeMode==='cape';
  const chip=(action,v,text,current)=>btn(action,text,'','smallBtn'+(v===current?' active':''),v);
  const header=heading('Профиль',chip('wardrobeTab','profile','Профиль',wardrobeMode)+chip('wardrobeTab','skin','Скины',wardrobeMode)+chip('wardrobeTab','cape','Плащи',wardrobeMode));
  if(wardrobeMode==='profile')return header+passport();
  return header+`<div class="wardrobe">
    <div class="stage"><canvas id="model" width="510" height="620" aria-label="Трёхмерная модель скина"></canvas>
    <input id="rotation" aria-label="Поворот модели" type="range" min="-180" max="180" value="${cape?164:-24}"></div>
    <section><h2>${esc(account||'Luna')}</h2><p id="avatarState" role="status">${account?'Загружаем внешний вид…':'Фирменный скин Luna'}</p>
    ${cape?`<div id="capeGrid"></div><small id="capeNote"></small>
      <p>Примерка меняет только модель в Luna. Выбрать доступный плащ для игры можно в профиле Minecraft.</p>`:
    btn('skin','Примерить PNG 64×64','upload','primary')}
    <label class="check" ${cape?'hidden':''}>Тонкие руки<input type="checkbox" id="slim"></label>
    ${account||previewLocal?btn('retryAvatar',account?'Обновить из профиля':'Вернуть скин Luna','refresh-cw'):''}
    ${btn('skinPage','Профиль Minecraft','external-link')}</section></div>${cape||!account?'':'<h2 class="sectionTitle">История скинов</h2><div id="skins"></div>'}`;
}
function demoCape(){
  const cape=document.createElement('canvas');cape.width=64;cape.height=32;
  const g=cape.getContext('2d');
  g.fillStyle='#aa99ff';g.fillRect(0,0,22,17);
  g.fillStyle='#473380';g.fillRect(2,2,8,13);
  g.fillStyle='#241f53';g.fillRect(2,10,8,5);
  g.fillStyle='#ddfbff';
  ['  xx  ',' xx   ','xxx   ','xxx  x',' xxxx ','  xx  '].forEach((row,y)=>[...row].forEach((ch,x)=>{if(ch==='x')g.fillRect(x+3,y+5,1,1)}));
  for(const [x,y] of [[3,3],[8,4],[4,12],[7,13]])g.fillRect(x,y,1,1);
  return cape;
}
// Project each textured cuboid face with an orthographic affine transform.
function lunarSuit(){
  const atlas=document.createElement('canvas');
  atlas.width=atlas.height=64;
  const g=atlas.getContext('2d');
  const paint=(x,y,w,h,color)=>{g.fillStyle=color;g.fillRect(x,y,w,h)};
  const space='#222041',plum='#6450ad',ice='#89faff',light='#ede5ff';
  paint(0,0,64,64,space);
  paint(0,0,32,16,plum);paint(8,0,8,8,'#a891ed');
  paint(0,9,32,1,'#9686ea');paint(0,10,32,5,'#443677');
  paint(7,10,10,5,'#161636');paint(8,11,8,3,'#286296');
  paint(8,11,8,1,ice);paint(9,12,2,1,light);paint(13,12,1,1,ice);
  for(const x of [3,19]){paint(x,11,3,3,space);paint(x+1,12,1,1,ice)}
  paint(16,16,24,16,plum);paint(16,20,24,2,space);
  paint(16,29,24,2,space);paint(23,29,2,1,ice);
  for(const [i,row] of ['  xx  ',' xx   ',' xx   ',' xxx x','  xxx '].entries())
    [...row].forEach((ch,j)=>{if(ch==='x')paint(21+j,23+i,1,1,light)});
  for(const [x,y] of [[40,16],[32,48]]){
    paint(x,y,16,4,'#a58af8');paint(x,y+4,16,7,plum);
    paint(x,y+5,16,1,light);paint(x,y+12,16,1,ice);
  }
  for(const [x,y] of [[0,16],[16,48]]){
    paint(x,y+9,16,1,'#403866');paint(x,y+12,16,3,plum);paint(x,y+15,16,1,ice);
  }
  return atlas;
}
function skinPreview(){
  const suit=lunarSuit();
  const c=$('#model'),ctx=c.getContext('2d'),rot=$('#rotation'),slim=$('#slim');
  const img=new Image(),status=$('#avatarState');
  let capeMap=null,skinMap=null;
  const tryingCape=wardrobeMode==='cape';
  if(capeChoice==='luna'||(!account && tryingCape && capeChoice==='current'))capeMap=demoCape();
  const pixels=ctx.createImageData(c.width,c.height),depthBuffer=new Float32Array(c.width*c.height);
  const atlases=new WeakMap();
  function atlas(source){
    if(!atlases.has(source)){
      const buffer=document.createElement('canvas');buffer.width=64;buffer.height=64;
      const g=buffer.getContext('2d');g.drawImage(source,0,0);
      atlases.set(source,g.getImageData(0,0,64,64).data);
    }
    return atlases.get(source);
  }
  // Rasterize UV coordinates at pixel centers with a shared depth buffer.
  function raster(f){
    const [a,b,d,e,x,y]=f.t,det=a*e-b*d;
    if(det<1e-6)return;
    const source=atlas(f.map||skinMap||suit);
    const tx=f.map?(f.tx===12?1:f.tx===1?12:f.tx):f.tx;
    const x0=Math.max(0,Math.floor(Math.min(...f.points.map(p=>p[0])))),x1=Math.min(c.width,Math.ceil(Math.max(...f.points.map(p=>p[0]))));
    const y0=Math.max(0,Math.floor(Math.min(...f.points.map(p=>p[1])))),y1=Math.min(c.height,Math.ceil(Math.max(...f.points.map(p=>p[1]))));
    for(let j=y0;j<y1;j++)for(let i=x0;i<x1;i++){
      const u=((i+.5-x)*e-(j+.5-y)*d)/det,v=((j+.5-y)*a-(i+.5-x)*b)/det;
      if(u<0||v<0||u>=f.tw||v>=f.th)continue;
      const pos=j*c.width+i,z=f.z+u*f.du+v*f.dv;
      if(depthBuffer[pos]>=z)continue;
      const src=4*((f.ty+Math.floor(v))*64+tx+Math.floor(u));
      if(f.inset&&source[src+3]<128)continue;
      depthBuffer[pos]=z;
      for(let k=0;k<3;k++)pixels.data[pos*4+k]=source[src+k]*(1-f.shade);
      pixels.data[pos*4+3]=255;
    }
  }
  function draw(){
    const a=+rot.value*Math.PI/180, ca=Math.cos(a),sa=Math.sin(a),pitch=.15;
    function project([x,y,z]){
      const depth=z*ca-x*sa;
      return [255+(x*ca+z*sa)*15,310+((y-16)*Math.cos(pitch)+depth*Math.sin(pitch))*15,depth*Math.cos(pitch)-(y-16)*Math.sin(pitch)];
    }
    const faces=[];
    function box(x,y,z,w,h,d,u,v,color,inset=0,map=null){
      const X=x+w+inset,Y=y+h+inset,Z=z+d+inset;x-=inset;y-=inset;z-=inset;
      const pts=[[x,y,Z],[X,y,Z],[X,Y,Z],[x,Y,Z],[x,y,z],[X,y,z],[X,Y,z],[x,Y,z]].map(project);
      for(const [ids,tx,ty,tw,th,shade] of [
        [[0,1,2,3],u+d,v+d,w,h,.03],[[5,4,7,6],u+2*d+w,v+d,w,h,.18],
        [[4,0,3,7],u,v+d,d,h,.24],[[1,5,6,2],u+d+w,v+d,d,h,.14],
        [[4,5,1,0],u+d,v,w,d,0],[[3,2,6,7],u+d+w,v,w,d,.38]]){
        const [p,q,r,s]=ids.map(i=>pts[i]);
        const t=[(q[0]-p[0])/tw,(q[1]-p[1])/tw,(s[0]-p[0])/th,(s[1]-p[1])/th,p[0],p[1]];
        if(t[0]*t[3]-t[1]*t[2]<=0)continue;
        faces.push({points:[p,q,r,s],z:p[2],du:(q[2]-p[2])/tw,dv:(s[2]-p[2])/th,t,tx,ty,tw,th,color,shade,inset,map});
      }
    }
    const arm=slim.checked?3:4;
    for(const [x,y,z,w,h,d,u,v,u2,v2,color] of [
      [-4,0,-4,8,8,8,0,0,32,0,'#cab6ff'],[-4,8,-2,8,12,4,16,16,16,32,'#8861dd'],
      [-4-arm,8,-2,arm,12,4,40,16,40,32,'#a786ff'],[4,8,-2,arm,12,4,32,48,48,48,'#a786ff'],
      [-4,20,-2,4,12,4,0,16,0,32,'#564385'],[0,20,-2,4,12,4,16,48,0,48,'#564385']]){
      box(x,y,z,w,h,d,u,v,color);if(skinMap)box(x,y,z,w,h,d,u2,v2,color,y===0?.45:.22);
    }
    if(capeMap)box(-5,8,-3.6,10,16,1,0,0,"#473380",0,capeMap);
    pixels.data.fill(0);depthBuffer.fill(-Infinity);
    for(const f of faces)raster(f);
    ctx.putImageData(pixels,0,0);
  }
  let pendingFrame=0;
  function schedule(){if(!pendingFrame)pendingFrame=requestAnimationFrame(()=>{pendingFrame=0;if(c.isConnected)draw()});}
  async function load(){
    let info={};
    if(account){
      try{
        if(avatarCache?.name!==account || Date.now()-avatarCache.time>60000)
          avatarCache={name:account,time:Date.now(),request:call('avatar')};
        info=await avatarCache.request;
        if(!c.isConnected)return;
        status.textContent=info.skin?'Текущий скин Minecraft':'В профиле нет текстуры. Показан пример Luna.';
      }catch{status.textContent='Не удалось загрузить профиль. Показан пример Luna.';info.failed=true;}
    }
    if(!previewLocal && info.skin)rememberSkin(info.skin);
    if(previewLocal||info.skin){
      img.src=previewLocal?'skin?v='+skinRevision:info.skin;
      await img.decode();skinMap=img;
      if(img.height===32){
        const legacy=document.createElement('canvas');legacy.width=legacy.height=64;
        const g=legacy.getContext('2d');g.drawImage(img,0,0);g.scale(-1,1);
        for(const [u,x] of [[0,16],[40,32]])for(const [sx,sy,dx,dy,h] of [[4,16,4,48,4],[8,16,8,48,4],[8,20,0,52,12],[4,20,4,52,12],[0,20,8,52,12],[12,20,12,52,12]])
          g.drawImage(img,u+sx,sy,4,h,-x-dx-4,dy,4,h);
        skinMap=legacy;
      }
      slim.checked=!previewLocal&&!!info.slim;
      if(previewLocal)status.textContent='Локальная примерка · профиль не изменён';
      draw();
    }
    if(!c.isConnected)return;
    const grid=$('#capeGrid'),note=$('#capeNote');
    let owned=[];
    if(account&&(tryingCape||capeCache?.name===account)){
      try{
        if(capeCache?.name!==account||Date.now()-capeCache.time>60000)
          capeCache={name:account,time:Date.now(),request:call('capes'),images:new Map()};
        owned=await capeCache.request;
      }catch{if(note)note.textContent='Коллекция недоступна. Проверьте сеть и обновите вход в Minecraft.';}
    }
    if(!c.isConnected)return;
    const choices=owned.map(v=>({key:v.hash,name:v.name||'Minecraft',active:v.active}));
    if(!choices.length&&info.cape)choices.push({key:'active',name:'Minecraft',active:true});
    choices.push({key:'luna',name:'Лунный свет',map:demoCape()},{key:'none',name:'Без плаща'});
    const selected=choices.find(v=>v.key===capeChoice)||choices.find(v=>v.active)||choices.find(v=>v.key===(!account&&tryingCape?'luna':'none'));
    let current=selected;
    function apply(){
      capeMap=current.map||null;
      if(grid){
        for(const v of choices)v.tile.setAttribute('aria-pressed',String(v===current));
        status.textContent=current.error?'Не удалось загрузить плащ':current.active?'Надет · '+current.name:current.name;
      }
      schedule();
    }
    c.chooseCape=key=>{
      const choice=choices.find(v=>v.key===key);if(!choice)return;
      current=choice;capeChoice=key;apply();
    };
    if(grid)for(const v of choices){
      const tile=v.tile=document.createElement('button');
      tile.type='button';tile.dataset.action='capeChoice';tile.dataset.value=v.key;
      tile.innerHTML=`<canvas width="10" height="16"></canvas><span>${esc(v.name)}</span>${v.active?'<small>Надет</small>':''}`;
      if(v.key==='none')tile.firstChild.replaceWith(Object.assign(document.createElement('strong'),{textContent:'∅'}));
      grid.append(tile);
    }
    apply();
    const cache=capeCache;
    async function fetchTile(v){
      if(v.key==='none'||(!tryingCape&&v!==current))return;
      try{
        if(!v.map){
          const image=new Image();
          if(v.key==='active'||(v.active&&info.cape))image.src=info.cape;
          else{
            if(!cache.images.has(v.key))cache.images.set(v.key,call('capeTexture',{id:v.key}));
            image.src=await cache.images.get(v.key);
          }
          await image.decode();v.map=image;
        }
        if(grid)v.tile.firstChild.getContext('2d').drawImage(v.map,1,1,10,16,0,0,10,16);
      }catch{v.error=true;if(v.tile)v.tile.title='Ошибка загрузки';}
      if(current===v)apply();
    }
    const queue=[selected,...choices.filter(v=>v!==selected).sort((a,b)=>Number(!!b.map)-Number(!!a.map))];
    async function worker(){while(c.isConnected&&queue.length)await fetchTile(queue.shift());}
    await Promise.all([worker(),worker(),worker()]);
  }
  load().catch(()=>{status.textContent='Не удалось прочитать текстуру.'});
  c.onpointerdown=e=>c.setPointerCapture(e.pointerId);
  c.onpointermove=e=>{if(c.hasPointerCapture(e.pointerId)){rot.value=((+rot.value+e.movementX+540)%360)-180;schedule()}};
  rot.oninput=slim.onchange=schedule;draw();
}
