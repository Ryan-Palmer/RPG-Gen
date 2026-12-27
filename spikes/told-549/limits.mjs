// #549: the lower of the two odds of "the page shows it", on every page already labelled by two readers. No model.
//   node spikes/told-549/limits.mjs
import fs from 'fs';
const rows=f=>fs.readFileSync(f,'utf8').split('\n').filter(Boolean).map(l=>JSON.parse(l));
const sets={unseen:rows('spikes/event-next-469/judge.jsonl'),chosen:rows('spikes/event-next-469/tune.jsonl').filter(r=>r.Wording==='shows')};
for(const[name,all]of Object.entries(sets))for(const limit of[.9,.95,.97,.98,.985,.99,.995]){
 const called=r=>r.Yes.every(y=>y!=null&&y>=limit);
 const t=all.filter(r=>r.Told),n=all.filter(r=>!r.Told);
 console.log(name,limit,'told found',t.filter(called).length+'/'+t.length,'untold called told',n.filter(called).length+'/'+n.length);}
for(const[name,all]of Object.entries(sets))for(const r of all){const low=Math.min(...r.Yes);if(!r.Told&&low>.5||r.Told&&low<.99)console.log(name,r.Id??r.Arm+r.Card,'told',r.Told,r.Yes.map(y=>y.toFixed(4)).join(' '))}
