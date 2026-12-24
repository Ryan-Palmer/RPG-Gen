// #455, #450: the reader's answers against the state.   node join.mjs <folder> [--show]
import fs from 'fs';
const d=process.argv[2],L=f=>fs.readFileSync(d+'/'+f,'utf8').trim().split('\n').map(JSON.parse);
const a=[...L('answers-1.jsonl'),...L('answers-2.jsonl')],k=L('key.jsonl');
const j=k.map((r,i)=>{if(a[i].n!==i+1)throw i;return{...r,...a[i],after:r.At.split(':')[0],kind:r.Kind==='put'?'held before':r.Kind==='take'?'lay here':'new, left here'}});
const c={};j.forEach(r=>{const g=`${r.kind} | asked ${r.asked} | plan ${r.plan} | page ${r.page} | state ${r.after}`;(c[g]??=[0,0])[0]++;c[g][1]+=r.n1=r.n});
const t={};j.forEach(r=>{const g=`${r.kind} | asked ${r.asked} | plan ${r.plan} | page ${r.page} | state ${r.after}`;t[g]=(t[g]||0)+1});
Object.entries(t).sort().forEach(([g,n])=>console.log(String(n).padStart(3),g));
const ground=x=>['here','container','elsewhere'].includes(x);
const wrong=j.filter(r=>r.kind==='held before'?r.asked==='down'&&r.after==='hero'&&[r.plan,r.page].some(x=>['place','person','spent'].includes(x)):ground(r.after)&&(r.plan==='hero'||r.page==='hero'));
if(process.argv.includes('--show'))wrong.forEach(r=>console.log(`\n${r.n} ${r.kind} [${r.Name}] asked ${r.asked} plan ${r.plan} page ${r.page} | ${r.Run} ${r.Scenario} s${r.Seed} p${r.Page} | ${r.words}\n  IN ${r.Input.slice(0,230)}\n  BEAT ${r.Beat.slice(0,330)}\n  ROLLS ${r.Rolls.join(' ').replace(/\s+/g,' ').slice(0,160)}\n  ALL ${r.All.join(' ').slice(0,300)}\n  REF ${r.Refused.join(' ').slice(0,160)}`));
