// node spikes/missing-place-484/score.cjs
const fs=require('fs');const d=__dirname;const L=f=>Object.fromEntries(fs.readFileSync(d+'/'+f,'utf8').trim().split(/\r?\n/).map(l=>l.split('\t').map(x=>x.trim())).map(c=>[c[0],c]));
const a=L('page-1.tsv'),b=L('page-2.tsv');const j=(x,y)=>x===y?x:'?'+[x,y].sort().join('/');
const R=JSON.parse(fs.readFileSync(d+'/key.json')).map(k=>({...k,had:j(a[k.case][1],b[k.case][1]),told:j(a[k.case][2],b[k.case][2])}));
const t=(l,f)=>{const c={};l.forEach(x=>{const k=f(x);c[k]=(c[k]??0)+1});return Object.entries(c).sort((x,y)=>y[1]-x[1]).map(([k,v])=>`${k} ${v}`).join(', ')};
console.log('agree had',R.filter(r=>r.had[0]!=='?').length,'told',R.filter(r=>r.told[0]!=='?').length,'of',R.length);
for(const k of ['script','bot']){const l=R.filter(r=>r.kind===k);console.log('\n'+k,l.length,'had:',t(l,r=>r.had));for(const o of new Set(l.map(r=>r.outcome))){const m=l.filter(r=>r.outcome===o);console.log('  state',o,m.length,'| told:',t(m,r=>r.told))}
 for(const p of new Set(l.map(r=>r.place)))if(k==='script'){const m=l.filter(r=>r.place===p);for(const o of new Set(m.map(r=>r.outcome)))console.log('    ',p,o,'|',t(m.filter(r=>r.outcome===o),r=>r.told))}}
if(process.argv[2])for(const r of R)if(r.kind==='bot'?r.had!=='LISTED':r.outcome==='other'||r.told==='REFUSED')console.log(r.case,r.kind,r.place,r.outcome,r.movedTo??'',r.had,r.told,'|',a[r.case][3],'|',b[r.case][3]);
