// #449: the reader's labels against the state, by group. node spikes/gift-ground-449/join.mjs <out folder>
import fs from 'fs';
const out=process.argv[2],J=f=>fs.readFileSync(out+f,'utf8').split('\n').filter(Boolean).map(JSON.parse);
const a=Object.fromEntries(J('/reader/answers.jsonl').map(x=>[x.n,x]));const k=J('/key.jsonl').map(r=>({...r,a:a[r.n]}));
const count=(l,f)=>{const c={};l.forEach(x=>{const v=f(x);c[v]=(c[v]||0)+1});return JSON.stringify(c)};
const b3=r=>/^d-/.test(r.scenario);
for(const g of ['asked','other']){const l=k.filter(r=>r.group===g);
 console.log('\n'+g,'story',count(l.filter(r=>r.kind==='story'),r=>r.a.label),'\n  single, not #379 gate lines',count(l.filter(r=>r.kind!=='story'&&!b3(r)),r=>r.a.label),'\n  gate lines',count(l.filter(r=>r.kind!=='story'&&b3(r)),r=>r.a.label));
 l.filter(r=>r.a.label!=='lying'&&r.a.label!=='untold').forEach(r=>console.log(' ',r.n,r.kind,r.scenario,'p'+r.page,r.name,'|',r.a.label,r.a.who,'paid',r.a.paid,'|',r.a.words.slice(0,110),'|',r.a.why,'| fate',r.fate,'| coin op',r.ops.some(o=>/ChangeGold/.test(o))))}
for(const g of ['unnamed','named']){const l=k.filter(r=>r.group===g);console.log('\nMOVED',g);
 l.forEach(r=>{const to=r.toward.split(':').pop(),w=(r.a.who||'').toLowerCase().replace(/ /g,'-');const ok=r.toward.startsWith('hero')?(r.a.label==='hero'):r.toward.startsWith('person')?r.a.label==='person':r.a.label==='lying';r.ok=ok;console.log(' ',r.n,ok?'agree':'DIFFERS',r.kind,r.run.slice(9),r.scenario,r.name,r.from,'->',r.toward,'|',r.a.label,r.a.who,'|',r.a.words.slice(0,90))});
 console.log(count(l,r=>(r.from.split(':')[0]+'->'+r.toward.split(':')[0]+(r.ok?' agree':' DIFFERS'))))}
