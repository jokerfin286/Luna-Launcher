const {chromium}=require('playwright-core')
const fs=require('node:fs'),path=require('node:path')
const ui=path.resolve(__dirname,'../src/ui')
const out=path.resolve(__dirname,'../build/layout')
fs.mkdirSync(out,{recursive:true})
const profiles=['Выживание','Классика','Очень длинная сборка для игры с друзьями'].map((name,i)=>({
 name,id:String(i+1).padStart(32,'0'),version:'1.21.1',loader:['Fabric','Vanilla','Forge'][i],
 theme:['dusk','winter','forest'][i],icon:['grass','snow','lava'][i],installed:[],seconds:0
}))
const settings={still:false,profiles,current:profiles[0].id,accent:'violet',memory:4,servers:[],favorites:[],favoriteServers:[]}
const payload={library:{settings,memory:16,mods:[],shots:[],worlds:[],free:120.3,standard:true,root:'D:\\Games\\Luna Games'},user:null,integrations:{discordDisabled:false},accounts:[]}
;(async()=>{
 const b=await chromium.launch({channel:'msedge',headless:true})
 try {
  const page=await b.newPage({reducedMotion:'reduce'})
  page.setDefaultTimeout(4500)
  const errors=[]
  page.on('pageerror',err=>errors.push(err.message))
  page.on('console',m=>{if(m.type()==='error')errors.push(m.text())})
  await page.route('**/*',async r=>{
    const u=new URL(r.request().url())
    if(u.hostname!=='luna.invalid')return r.abort()
    const file=path.join(ui,u.pathname)
    if(!file.startsWith(ui+path.sep)|| !fs.existsSync(file))return r.abort()
    await r.fulfill({path:file})
  })
  await page.addInitScript(response=>{
   window.chrome.webview={addEventListener(_,fn){this.receive=fn},postMessage(msg){this.receive({data:{serial:msg.serial,result:msg.action==='journal'?[{id:response.library.settings.current,label:'play',date:new Date().getFullYear()+'-01-02 12:00:00',seconds:3600,version:'1.21.1',detail:'Выживание'}]:msg.action==='diagnose'?['Проверка']:msg.action==='search'?{hits:[{title:msg.query,author:'Fixture',project_id:msg.query}]}:msg.action==='versions'?['1.21.1','1.20.1']:response}})}}
  },payload)
  await page.goto('https://luna.invalid/index.html')
  await page.locator('.play').waitFor()
  await page.evaluate(()=>document.fonts.ready)
  for(const [width,height] of [[1920,1080],[1366,720],[1080,640],[1024,580],[854,544],[760,530],[1450,980]]){
    await page.setViewportSize({width,height})
    const bad=await page.evaluate(()=>[...document.querySelectorAll('.launch button,.shortcut,.shortcutText small,.quickTitle,#top,.windowTools,.nav,.profile,.choose strong,.sideFoot button,.importPack,.create')].filter(o=>{
      const r=o.getBoundingClientRect()
      return r.width>0&&(o.scrollWidth>o.clientWidth+1&&o.tagName!=='STRONG'||r.right>innerWidth+1||r.bottom>innerHeight+1||r.top<0)
    }).map(i=>i.tagName+':'+i.className+':'+i.scrollWidth+'>'+i.clientWidth))
    console.log(width,height,'layout violations',bad)
    if(bad.length)errors.push(width+':'+bad.join(','))
    if(width===1920||width===1024||bad.length)await page.screenshot({path:path.join(out,'luna-view'+width+'.png')})
    await page.keyboard.press('Control+n')
    await page.locator('dialog[open]').waitFor()
    if(!await page.locator('#name').evaluate(n=>n===document.activeElement))errors.push('Name focus')
    await page.evaluate(()=>{
      for(const field of document.querySelectorAll('input[name=texture]')){
        field.click()
        if(document.querySelector('.vHeader svg').outerHTML!==field.nextElementSibling.querySelector('svg').outerHTML)throw Error('wrong icon')
      }
    })
    await page.keyboard.press('Escape')
    await page.locator('dialog[open]').waitFor({state:'hidden'})
  }
  await page.locator('[data-action=settings]').click()
  const toggle=page.locator('#discordEnabled')
  await page.locator('summary').filter({hasText:'Discord'}).click()
  if(!await toggle.isChecked())throw Error('wrong Discord default')
  await toggle.uncheck()
  if(await toggle.isChecked())throw Error('Discord opt-out failed')
  console.log('PASS Discord switch')
  await page.keyboard.press('Escape')
  const click=async (action,value)=>page.locator('[data-action="'+action+'"]'+(value?'[data-value="'+value+'"]':'')).first().click({timeout:3000})
  if(await page.locator('.studioLink,#phase,.edition svg').count())throw Error('obsolete navigation')
  for(const [width,height] of [[1450,900],[1080,640],[760,530]]){
    await page.setViewportSize({width,height})
    await click('nav','wardrobe')
    await page.locator('.calendar .lit').waitFor()
    for(const mode of ['profile','skin','cape']){
      await click('wardrobeTab',mode)
      if(await page.locator('#page').evaluate(el=>el.scrollWidth>el.clientWidth+1))errors.push(mode+' overflow '+width)
      if(mode==='profile')await page.locator('.calendar .lit').waitFor()
      if(mode==='cape')await page.locator('#capeGrid button').first().waitFor()
      if(mode==='profile')await page.screenshot({path:path.join(out,'profile'+width+'.png')})
    }
    await click('nav','home')
    await click('theme')
    await page.locator('input[name=effect][value=rain]').check()
    if(width===1450)await page.screenshot({path:path.join(out,'effects.png')})
    await page.keyboard.press('Escape')
  }
  await page.locator('.version[data-action=edit]').click()
  await page.screenshot({path:path.join(out,'icons.png')})
  await page.setInputFiles('#iconFile',path.join(ui,'assets','dusk.png'))
  await page.locator('.vHeader img').waitFor()
  await page.keyboard.press('Escape')
  if(await page.locator('.choose img').count())throw Error('cancel saved icon')
  await page.locator('.version[data-action=edit]').click()
  await page.setInputFiles('#iconFile',path.join(ui,'assets','dusk.png'))
  await page.locator('.vHeader img').waitFor()
  await click('saveProfile')
  await page.locator('.choose img').waitFor()
  await page.locator('.version[data-action=edit]').click()
  await page.locator('input[name=texture]').first().check()
  await click('saveProfile')
  await page.locator('.choose img').waitFor({state:'detached'})
  if(!await page.locator('body.quiet').count())errors.push('motion')
  await page.emulateMedia({reducedMotion:'no-preference'})
  await page.waitForFunction(()=>!document.body.classList.contains('quiet'))
  await page.evaluate(()=>{browsing=true;showBusy('Тест',true);document.body.classList.add('opening')})
  await page.screenshot({path:path.join(out,'portal.png')})
  if(!await page.locator('#page.home').evaluate(n=>getComputedStyle(n,'::before').animationName==='portal'))throw Error('portal')
  await page.evaluate(()=>onEvent({eventName:'running'}))
  if(!await page.locator('body.quiet.playing:not(.opening)').count())throw Error('game did not stop animations')
  console.log('PASS profile, effects, icon, motion')
  console.log('Errors',errors)
  if(errors.length)process.exitCode=1
 } finally {await b.close()}
})().catch(err=>{console.error(err.message);process.exitCode=1})
