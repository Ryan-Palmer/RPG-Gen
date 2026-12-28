// The two readers beside what the game did. node tally.cjs [--list]   (repo root, after sheets.cjs)
const fs=require('fs'),d='.run/m453/',read=f=>Object.fromEntries(fs.readFileSync(d+f,'utf8').trim().split(/\r?\n/).map(l=>l.split('\t').map(x=>x.trim())).map(([n,l,p])=>[n,{l,p}]))
const a=read('read-1.tsv'),b=read('read-2.tsv'),items=JSON.parse(fs.readFileSync(d+'items.json','utf8'))
const tab=(k,f)=>k.reduce((s,x)=>(s[f(x)]=(s[f(x)]||0)+1,s),{})
console.log('items',items.length,'read',Object.keys(a).length,Object.keys(b).length,'| line agreed',items.filter(p=>a[p.n].l===b[p.n].l).length,'page agreed',items.filter(p=>a[p.n].p===b[p.n].p).length)
const line=p=>a[p.n].l===b[p.n].l?a[p.n].l:'differ',page=p=>a[p.n].p===b[p.n].p?a[p.n].p:'differ'
const did=p=>p.Ends===p.place.Id?'state there':p.Moved?'state elsewhere':'state stayed'
const offer=p=>!p.FightAfter&&p.Shown.some(x=>x.Id===p.place.Id&&x.How!=='some')
for(const l of ['PARTY','ONE','NOT','HERE','differ']){const k=items.filter(p=>line(p)===l);console.log(`\n${l}: ${k.length} pages, ${new Set(k.map(p=>p.Input)).size} lines`,tab(k,did),'| offer would show',k.filter(offer).length,'where the page tells them',tab(k.filter(offer),page))}
const shown=items.filter(offer);console.log('\noffers in all',shown.length,tab(shown,line));console.log('by whole name only',tab(shown.filter(p=>p.place.How==='whole'),line),'| by all words, other order',tab(shown.filter(p=>p.place.How==='every'),line))
if(process.argv[2])for(const p of items.filter(p=>line(p)==='PARTY'))console.log(p.n,did(p),offer(p)?'OFFER':'-',page(p),'|',p.Input.slice(0,140),'=>',p.place.Name,'(',p.Here,')',p.Run.slice(9,40))
