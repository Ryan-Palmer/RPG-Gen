// The marks of swapped-place.md section 6. node score.cjs <labels.json> <out.jsonl>
const fs=require('fs');const L=JSON.parse(fs.readFileSync(process.argv[2],'utf8')),rows=fs.readFileSync(process.argv[3],'utf8').trim().split('\n').map(l=>JSON.parse(l));
const share=(o,w)=>{if(!o)return 0;const s=Object.values(o).reduce((a,b)=>a+b,0);return s>0?(o[w]??0)/s:0},least=(r,w)=>r.Odds.length===2?Math.min(...r.Odds.map(o=>share(o,w))):0;
const moves=rows.filter(r=>r.Kind==='move').map(r=>({...r,...L.moves[r.Id]})),near=rows.filter(r=>r.Kind==='near').map(r=>({...r,label:L.near[r.Id]}));
const none=rows.filter(r=>r.Odds.some(o=>!o)).length;console.log('questions',rows.length,'an order without odds',none);
const line=(name,xs,t)=>`${name}: sent back ${xs.filter(r=>least(r,'D')>=t).length} of ${xs.length}`;
for(const t of [0.9,0.5,0.7,0.97]){console.log(t===0.9?'\nTHE MARK, D at least 0.90 in both orders':'\nreported only, '+t);
 for(const [n,f] of [['Q1 good, fresh lines',r=>r.from==='fresh'&&r.label!=='D'],['Q1 good, all',r=>r.label!=='D'],['   A',r=>r.label==='A'],['   B',r=>r.label==='B'],['   C',r=>r.label==='C'],['Q2 wrong, all',r=>r.label==='D'],['   wrong, fresh lines',r=>r.from==='fresh'&&r.label==='D']])console.log(line(n,moves.filter(f),t))}
const verdict=r=>least(r,'NO')>=0.9?'NO':'YES';console.log('\nQ3 ordinary called near',near.filter(r=>r.label==='ordinary'&&verdict(r)==='YES').length,'of',near.filter(r=>r.label==='ordinary').length,'| impossible called not near',near.filter(r=>r.label==='impossible'&&verdict(r)==='NO').length,'of',near.filter(r=>r.label==='impossible').length);
console.log('\ngood moves sent back:');for(const r of moves.filter(r=>r.label!=='D'&&least(r,'D')>=0.9))console.log(r.Id,r.label,r.from,'|',r.input.slice(0,160),'|',r.here,'->',r.there);
