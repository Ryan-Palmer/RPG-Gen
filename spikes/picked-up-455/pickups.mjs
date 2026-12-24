// #455: a thing on the ground that the player plainly picks up on a later page: does the state give it to a hero? The verbs only choose pages to read.
//   node spikes/picked-up-455/pickups.mjs <out folder>
import fs from 'fs';
const all=fs.readFileSync(process.argv[2]+'/rows.jsonl','utf8').split('\n').filter(Boolean).map(JSON.parse).filter(r=>r.At==='here');
const words=s=>s.toLowerCase().split(/[^a-z]+/).filter(w=>w.length>3);
const take=/\b(pockets?|picks? up|takes?|tucks?|grabs?|stows?|gathers?|collects?|retrieves?|pulls? out|snatch(es)?|steals?)\b([^.,;]{0,45})/gi;
const seen=new Set(),got=[],not=[];
for(const r of all)r.Later.forEach((l,i)=>{const before=i?r.Later[i-1].At:'here';if(!['here','elsewhere'].includes(before))return;
 const noun=words(r.Name).at(-1);if(!noun)return;
 if(![...l.Input.matchAll(take)].some(m=>words(m[3]).some(x=>x===noun||x===noun+'s')))return;
 const k=r.Name+l.Input;if(seen.has(k))return;seen.add(k);(l.At==='hero'?got:not).push([r,l,before])});
console.log('plain pick-ups',got.length+not.length,'| reached a hero',got.length,'| not',not.length);
not.forEach(([r,l,b])=>console.log('-',r.Name,'|',b,'->',l.At,l.Impossible?'IMP':'','| made:',l.MadeAgain.join(','),'\n   in:',l.Input.slice(0,220),'\n   plan:',l.Beat.slice(0,330)));
