// #455: can a signal that code has tell a taken find from a thing that must stay? Each signal alone, over the 260 read things.
//   node spikes/picked-up-455/signals.mjs <out folder>
import fs from 'fs';
const rows=fs.readFileSync(process.argv[2]+'/joined.jsonl','utf8').split('\n').map(JSON.parse).filter(r=>r.At==='here');
const seen=new Set(),own=rows.filter(r=>!seen.has(r.Name+r.Narration)&&seen.add(r.Name+r.Narration));
const words=s=>s.toLowerCase().split(/[^a-z]+/).filter(w=>w.length>3);
const noun=(t,n)=>words(t).some(x=>x===words(n).at(-1)||x===words(n).at(-1)+'s');
const has=r=>r.page==='has';
console.log('own texts',own.length,'has',own.filter(has).length,'plan has too',own.filter(r=>has(r)&&r.plan==='has').length,'plan has',own.filter(r=>r.plan==='has').length,'plan speaks of it',own.filter(r=>has(r)&&r.plan!=='untold').length);
const signals={
 'worth money':r=>r.ValueCp>0,'treasure':r=>r.Category==='Treasure','player names it':r=>noun(r.Input,r.Name),
 'plan names it':r=>noun(r.Beat,r.Name),'page names it':r=>noun(r.Narration,r.Name),
 'an action searches or takes':r=>r.Intents.some(i=>/\b(search|take|grab|pick|steal|pull|collect|gather|examine|look)/i.test(i)),
 'worth and plan names it':r=>r.ValueCp>0&&noun(r.Beat,r.Name),
 'only new thing':r=>r.Ops.filter(o=>JSON.stringify(o).includes('CreateItem')).length===1,
 'reader: plan has':r=>r.plan==='has','reader: small':r=>r.sort==='small'};
console.table(Object.fromEntries(Object.entries(signals).map(([n,f])=>{const y=own.filter(f);return [n,{chosen:y.length,taken:y.filter(has).length,'of taken':own.filter(has).length,'must stay':y.filter(r=>!has(r)&&r.page!=='handled').length}]})));
