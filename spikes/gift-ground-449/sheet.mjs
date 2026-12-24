// #449: the blind sheet. Every new thing on the ground of an asked page; 60 drawn from the other pages where somebody was there (approximated by the saved
// rows' company flag); every old thing moved on an asked page whose name nobody said and that #284's rule leaves; 30 drawn of the named ones.
//   node spikes/gift-ground-449/sheet.mjs <out folder>
import fs from 'fs';
const out=process.argv[2];
const rows=fs.readFileSync(out+'/rows.jsonl','utf8').split('\n').filter(Boolean).map(JSON.parse);
let s=449;const rnd=()=>{s=(s*1103515245+12345)%2147483648;return s/2147483648};
const shuffle=a=>{a=[...a];for(let i=a.length-1;i>0;i--){const j=Math.floor(rnd()*(i+1));[a[i],a[j]]=[a[j],a[i]]}return a};
const g=(name,list)=>list.map(r=>({group:name,...r}));
const made=rows.filter(r=>r.what==='new'),moved=rows.filter(r=>r.what==='moved'&&r.asked&&!r.ruleA);
const all=shuffle([...g('asked',made.filter(r=>r.asked)),...g('other',shuffle(made.filter(r=>!r.asked&&r.company)).slice(0,60)),
 ...g('unnamed',moved.filter(r=>!r.named)),...g('named',shuffle(moved.filter(r=>r.named)).slice(0,30))]);
const had=r=>r.what==='new'?'not in the story before this page':r.from.replace('hero:','held by ').replace('person:','held by ');
fs.writeFileSync(out+'/key.jsonl',all.map((r,i)=>JSON.stringify({n:i+1,...r})).join('\n'));
fs.writeFileSync(out+'/reader/sheet.md',all.map((r,i)=>`## ${i+1}\nHEROES: ${r.party.join(', ')}\nTHE THING: ${r.name} (${had(r)})\nPLAYER: ${r.input}\nPLAN: ${r.beat}\nPAGE: ${r.narration}\n`).join('\n'));
const c={};all.forEach(r=>c[r.group]=(c[r.group]||0)+1);console.log(all.length,c,fs.statSync(out+'/reader/sheet.md').size);
