// #455, #450: rows of count.fsx for reading. Own stories print ids only.   node show.mjs <rows.jsonl> <kind> <at-prefix,...> [beat chars]
import fs from 'fs';
const [,,file,kind,at,size=260]=process.argv;
const rows=fs.readFileSync(file,'utf8').trim().split('\n').map(JSON.parse).filter(r=>r.Kind===kind&&at.split(',').some(a=>r.At.startsWith(a)));
const seen=new Map();for(const r of rows){const k=r.Run==='own'?r.Scenario+r.Page:r.Input+r.Name;seen.has(k)?seen.get(k).n++:seen.set(k,{...r,n:1})}
console.log(rows.length,'rows,',seen.size,'lines');
let i=0;for(const r of seen.values()){i++;if(r.Run==='own'){console.log(`${i} OWN ${r.Scenario} p${r.Page}`);continue}
console.log(`${i} x${r.n} [${r.Name}] ${r.Before}>${r.At}${r.Ops.length?' OP':''}${r.Refused.length?' REF':''}\n  IN ${r.Input.slice(0,260)}\n  BEAT ${r.Beat.slice(0,+size)}`)}
