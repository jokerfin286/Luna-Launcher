const fs = require('fs')
const names='house compass server layers-3 settings plus ellipsis-vertical folder-open folder chevron-down chevron-right chevron-left chevron-up user-round x minus square copy play clock-3 pencil trash-2 check refresh-cw search image puzzle boxes box arrow-up-right arrow-right arrow-left download upload cloud-download circle-help book-open hard-drive cpu power monitor external-link eye eye-off circle-alert circle-check package package-plus globe earth images list-filter file-archive archive link globe-2 camera palette maximize-2 play-circle logs log-out pause wrench badge-check toggle-right star timer save loader-circle sparkles info rotate-ccw circle-plus database list folder-input network gamepad-2 package-open hard-drive-download layout-grid sliders-horizontal panels-top-left'.split(' ')
const root=__dirname+'/node_modules/lucide-static/icons'
const sprite=names.map(n=>{
  if(!fs.existsSync(root+'/'+n+'.svg')) { console.log(n);return '' }
  const glyph=fs.readFileSync(root+'/'+n+'.svg','utf8').split(/<svg[^>]*>/)[1].split('</svg>')[0]
  return '<symbol id="i-'+n+'" viewBox="0 0 24 24">'+glyph+'</symbol>'
}).join('\n')
fs.writeFileSync(__dirname+'/../src/ui/assets/icons.svg','<svg xmlns="http://www.w3.org/2000/svg">'+sprite+'</svg>')

const html=__dirname+'/../src/ui/index.html'
const current=fs.readFileSync(html,'utf8')
const pattern=/<svg [^>]*id="symbols"[^>]*>[\s\S]*?<\/svg>/
if(!pattern.test(current))throw Error('Missing inline icon sprite')
fs.writeFileSync(html,current.replace(pattern,'<svg width="0" height="0" aria-hidden="true" id="symbols" xmlns="http://www.w3.org/2000/svg">'+sprite+'</svg>'))
