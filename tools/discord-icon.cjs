const {chromium}=require('playwright-core'),fs=require('fs');
(async()=>{const b=await chromium.launch({channel:'msedge',headless:true});
try{const page=await b.newPage({viewport:{width:1024,height:1024}});
await page.setContent('<style>body{margin:0;display:grid;place-items:center;height:100vh;background:radial-gradient(circle at 30% 14%,#352753,#100f20 85%)}svg{width:78%}</style>'+fs.readFileSync(__dirname+'/../src/ui/assets/luna.svg','utf8'));
await page.screenshot({path:__dirname+'/../docs/images/Discord-Luna.png'});}finally{await b.close()}})()
