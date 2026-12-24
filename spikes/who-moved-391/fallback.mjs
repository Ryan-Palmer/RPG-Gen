// Scores the fallbacks of #391 from a tuning run's saved answers, no model: node spikes/who-moved-391/fallback.mjs <run> ...
import fs from 'fs'
const fix=i=>({...i,movedTo:i.movedTo===i.here?null:i.movedTo});const S=Object.fromEntries(JSON.parse(fs.readFileSync('evals/labelled/who-tune.json')).items.map(i=>[i.id,fix(i)]))
const pc=(a,q)=>{a=[...a].sort((x,y)=>x-y);return a[Math.min(a.length-1,Math.ceil(q*a.length)-1)]}
for(const r of process.argv.slice(2)){
 const o=fs.readFileSync(`I:/Repos/RPGGen/evals/runs/${r}/outcomes.jsonl`,'utf8').trim().split('\n').map(JSON.parse)
 const full=(i,c)=>c==='STAY'?(i.movedTo&&!i.byQuestion?'M':'T'):c==='BACK'?'T':c.startsWith('ALONE ')?'A:'+c.slice(6):'M'
 const day=i=>i.movedTo?'M':'T', own=i=>i.movedTo&&!i.byQuestion
 const found=c=>c==='NEW'||c.startsWith('ENTER ')
 const V={
  'head (that day)':(i,c)=>day(i),
  'full design':full,
  'A no found moves, old question gone':(i,c)=>!own(i)&&found(c)?'T':full(i,c),
  'B A + old question kept':(i,c)=>own(i)?full(i,c):day(i)==='M'?'M':found(c)?'T':full(i,c),
  'C ask only when the answer moved, old question kept':(i,c)=>own(i)?full(i,c):day(i),
  'D as C, only one-hero moves taken out':(i,c)=>own(i)?(c==='BACK'?'M':full(i,c)):day(i),
 }
 console.log('\n##',r.slice(-6))
 for(const [n,f] of Object.entries(V)){
  const rows=o.map(x=>{const i=S[x.Item.Id];return{i,d:day(i),s:f(i,x.Check.Choice),t:i.who==='ALL'?'M':i.who==='NOBODY'?'T':'A:'+i.who}})
  const k=(sel,hit)=>{const q=rows.filter(sel);return q.filter(hit).length+'/'+q.length}
  console.log(n.padEnd(52),'W1',k(x=>x.t!=='M'&&x.d!=='M',x=>x.s==='M'),'W2',k(x=>x.t[0]!=='A',x=>x.s[0]==='A'),'W3',k(x=>x.t==='M'&&x.d==='M',x=>x.s!=='M'),'W4',k(x=>x.t==='M'&&x.d!=='M',x=>x.s==='M'),'W5',k(x=>x.t[0]==='A',x=>x.s===x.t),'W6',k(x=>x.t==='T'&&x.d==='M',x=>x.s==='T'),'right',k(()=>1,x=>x.s===x.t),'false moves left',k(x=>x.t!=='M',x=>x.s==='M'))
 }
 for(const [n,g] of [['moved',x=>own(S[x.Item.Id])],['not',x=>!own(S[x.Item.Id])]]){const q=o.filter(g).map(x=>x.Seconds);console.log('seconds',n,q.length,'p50',pc(q,.5).toFixed(2),'p95',pc(q,.95).toFixed(2))}
}
