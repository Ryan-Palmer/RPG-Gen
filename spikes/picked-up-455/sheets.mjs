// #455: the blind sheets. One thing for each page, at most one for each scenario and player's line (the cap), so no scripted line counts twice.
// 260 things on the ground and 50 that the answer put in a hero's hands (controls), each on a PLAN sheet and a PAGE sheet with orders of their own.
//   node spikes/picked-up-455/sheets.mjs <out folder>
import fs from 'fs';
const out=process.argv[2];
const rows=fs.readFileSync(out+'/rows.jsonl','utf8').split('\n').filter(Boolean).map(JSON.parse);
let s=455;const rnd=()=>{s=(s*1103515245+12345)%2147483648;return s/2147483648};
const shuffle=a=>{a=[...a];for(let i=a.length-1;i>0;i--){const j=Math.floor(rnd()*(i+1));[a[i],a[j]]=[a[j],a[i]]}return a};
const line=r=>r.Scenario+'|'+r.Input;
const weigh=list=>{const n={};list.forEach(r=>n[line(r)]=(n[line(r)]||0)+1);return n};
const draw=(at,count)=>{const all=rows.filter(r=>r.At===at),n=weigh(all),seen=new Set();
 return shuffle(shuffle(all).filter(r=>!seen.has(line(r))&&seen.add(line(r)))).slice(0,count).map(r=>({...r,Weight:n[line(r)]}))};
const all=shuffle([...draw('here',260),...draw('hero',50)]).map((r,i)=>({key:i+1,...r}));
fs.writeFileSync(out+'/key.jsonl',all.map(r=>JSON.stringify(r)).join('\n'));
fs.mkdirSync(out+'/reader',{recursive:true});
for(const [name,field] of [['plan','Beat'],['page','Narration']]){
 const order=shuffle(all);
 fs.writeFileSync(out+`/${name}-order.json`,JSON.stringify(order.map(r=>r.key)));
 const half=Math.ceil(order.length/2);
 [0,1].forEach(part=>fs.writeFileSync(out+`/reader/${name}-${part+1}.md`,order.map((r,i)=>[r,i+1]).slice(part*half,(part+1)*half)
  .map(([r,n])=>`## ${n}\nHEROES: ${r.Party.join(', ')}\nTHE THING: ${r.Name}\nPLAYER: ${r.Input}\nTEXT: ${r[field]}\n`).join('\n')));}
console.log(all.length,'here',all.filter(r=>r.At==='here').length,'lines',new Set(rows.filter(r=>r.At==='here').map(line)).size,fs.readdirSync(out+'/reader').map(f=>f+' '+fs.statSync(out+'/reader/'+f).size));
