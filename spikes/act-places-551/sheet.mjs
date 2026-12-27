// #551: the blind sheet of the rule by words. Needs .run/551/words.jsonl (words.fsx). node spikes/act-places-551/sheet.mjs
import fs from 'fs';import crypto from 'crypto';
const h=s=>crypto.createHash('sha256').update(s).digest('hex');const b=s=>s.replace(/^the /i,'').toLowerCase();
const rows=fs.readFileSync('.run/551/words.jsonl','utf8').trim().split('\n').map(JSON.parse).filter(r=>!r.Plan&&r.Words&&r.Run<'20261227').sort((x,y)=>h(x.What)<h(y.What)?-1:1);
const named=r=>r.Places.filter(p=>!r.What.toLowerCase().includes(b(p))&&b(p)!==b(r.Words));
const real=rows.slice(0,30).map(r=>({...r,place:r.Words,kind:'rule'}));
const other=rows.slice(30).filter(r=>named(r).length).slice(0,12).map(r=>({...r,place:named(r).sort((x,y)=>h(x+r.What)<h(y+r.What)?-1:1)[0],kind:'changed'}));
const cards=[...real,...other].sort((x,y)=>h('s'+x.What)<h('s'+y.What)?-1:1);
fs.writeFileSync('.run/551/sheet.txt',cards.map((c,i)=>`##### CARD ${i+1}\nSTORY: ${c.Story}\nSTART: ${c.Here}\nOTHER PLACES: ${c.Places.filter(p=>p!==c.Here).join(', ')}\nEVENT: ${c.What}\nTHE PLACE: ${c.place}\n`).join('\n'));
fs.writeFileSync('.run/551/key.tsv',cards.map((c,i)=>[i+1,c.kind,c.place,c.What].join('\t')).join('\n'));
console.log(rows.length,real.length,other.length);
