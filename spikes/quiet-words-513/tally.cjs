// The two readers beside each other. node tally.cjs [--list]
const fs=require('fs'),d='.run/m513/',read=f=>Object.fromEntries(fs.readFileSync(d+f,'utf8').trim().split('\n').map(JSON.parse).map(x=>[x.item,x]))
const a=read('read-1.jsonl'),b=read('read-2.jsonl'),items=JSON.parse(fs.readFileSync(d+'items.json','utf8')),stages=['plan','notes','page']
console.log('items',items.length,'read',Object.keys(a).length,Object.keys(b).length)
const count=(k,f)=>k.reduce((s,x)=>(s[f(x)]=(s[f(x)]||0)+1,s),{})
console.log('roles one',count(Object.values(a),x=>x.role),'two',count(Object.values(b),x=>x.role),'same',items.filter(p=>a[p.n].role===b[p.n].role).length)
for(const who of ['speaker','listener']){const has=(r,n)=>stages.some(s=>r[n][who][s])
 const both=items.filter(p=>has(a,p.n)&&has(b,p.n)),one=items.filter(p=>has(a,p.n)!==has(b,p.n))
 const first=p=>stages.find(s=>a[p.n][who][s]&&b[p.n][who][s])||'no stage both name'
 console.log(`\n${who}: both ${both.length} pages, ${new Set(both.map(p=>p.Input)).size} lines; one reader only ${one.length} (one ${one.filter(p=>has(a,p.n)).length}, two ${one.filter(p=>has(b,p.n)).length}); begins`,count(both,first),'on the page',both.filter(p=>a[p.n][who].page&&b[p.n][who].page).length)
 if(process.argv[2])for(const p of [...both,...one])console.log(`${both.includes(p)?'BOTH':has(a,p.n)?'one ':' two'} ${p.n} ${p.Run.slice(9)} [${a[p.n].role}/${b[p.n].role}] ${p.Input.slice(0,230)}\n      1 ${stages.map(s=>a[p.n][who][s]||'-').join(' | ')}\n      2 ${stages.map(s=>b[p.n][who][s]||'-').join(' | ')}\n      plan ${(p.First??p.Plan).map(x=>x.slice(0,150)).join(' ;; ')}`)}
