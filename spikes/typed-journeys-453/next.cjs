// The whole party set out by the words (both readers) and the state did not follow: what became of it on the next two pages. node next.cjs
const fs=require('fs'),d='.run/m453/',read=f=>Object.fromEntries(fs.readFileSync(d+f,'utf8').trim().split(/\r?\n/).map(l=>{const [n,l1,p]=l.split('\t').map(x=>x.trim());return [n,{l:l1,p}]}))
const a=read('read-1.tsv'),b=read('read-2.tsv'),it=JSON.parse(fs.readFileSync(d+'items.json','utf8')),r=fs.readFileSync(d+'runs.jsonl','utf8').trim().split('\n').map(JSON.parse)
const at=new Map();for(const p of r){const k=p.Run+'|'+p.Story+'|'+p.Page;at.set(k,[...(at.get(k)||[]),p])}
const offer=p=>!p.FightAfter&&p.Shown.some(x=>x.Id===p.place.Id&&x.How!=='some')
const inside=p=>p.Ends.startsWith(p.place.Id+'-')
const k=it.filter(p=>a[p.n].l==='PARTY'&&b[p.n].l==='PARTY'&&p.Ends!==p.place.Id&&offer(p))
const t={};let clash=0
for(const p of k){const next=[1,2].map(i=>at.get(p.Run+'|'+p.Story+'|'+(p.Page+i))||[]);if(next.some(n=>n.length>1))clash++
 const how=inside(p)?'inside it already':!next[0].length?'no next page saved':next[0][0].Ends===p.place.Id?'there on the next page':next[1][0]&&next[1][0].Ends===p.place.Id?'there on the page after':'not there in two pages'
 const told=a[p.n].p===b[p.n].p?a[p.n].p:'differ';(t[how]??={})[told]=(t[how][told]||0)+1}
console.log('offers on true set-outs',k.length,'two stories with one key',clash);console.log(t)
const all=it.filter(offer);console.log('offers read',all.length,'inside already, all',all.filter(inside).length)
const typed=r.filter(p=>!p.IsPress),sh=typed.filter(p=>!p.FightAfter&&p.Shown.some(x=>x.How!=='some'));
console.log('typed pages',typed.length,'offers',sh.length,'without inside',sh.filter(p=>p.Shown.some(x=>x.How!=='some'&&!p.Ends.startsWith(x.Id+'-'))).length,'whole only without inside',sh.filter(p=>p.Shown.some(x=>x.How==='whole'&&!p.Ends.startsWith(x.Id+'-'))).length)
const w=all.filter(p=>p.place.How==='whole'&&!inside(p)),c={};for(const p of w){const l=a[p.n].l===b[p.n].l?a[p.n].l:'differ';c[l]=(c[l]||0)+1};console.log('whole, not inside',w.length,c)
const v={};for(const p of w){const l=a[p.n].l===b[p.n].l?a[p.n].l:'differ';const q=p.place.Visited?'visited':'new';(v[q]??={})[l]=(v[q][l]||0)+1};console.log(v)
