import fs from 'fs';
const lines=f=>fs.readFileSync(f,'utf8').split('\n').filter(Boolean);
const items=JSON.parse(fs.readFileSync('.run/549/judge-items.json'));const odds=Object.fromEntries(lines('spikes/event-next-469/judge.jsonl').map(l=>JSON.parse(l)).map(r=>[r.Id,r]));
const set=items.map(i=>({id:i.Id,what:i.What,text:i.Text,told:i.Told,yes:odds[i.Id].Called}));
const t=lines('spikes/event-next-469/tune.jsonl').map(l=>JSON.parse(l)).filter(r=>r.Wording==='shows');
const out=Object.fromEntries(lines('spikes/event-next-469/out.jsonl').map(l=>JSON.parse(l)).map(r=>[r.Card,r]));
for(const r of t){const o=out[r.Card];set.push({id:r.Arm+r.Card,what:o.What,text:(o.Line??'')+'\n'+(o[r.Arm]?.Page??o[r.Arm+'Page']??o[r.Arm]??''),told:r.Told,yes:r.Yes.every(y=>y>=.9)})}
const shown=JSON.parse(fs.readFileSync('.run/549/shown.json'));const g={};for(const o of shown)(g[[o.run,o.n,o.what].join('|')]??=[]).push(o);
const wrong=['way-new3-bell-1|8','again-head-bell-1|5','again-new-bell-3|5'];
for(const[k,v]of Object.entries(g))if(v.length>1&&v.every(o=>+/YES ([\d.]+)/.exec(o.odds)[1]>=.9))set.push({id:'play '+k.slice(16,45),what:v[0].what,text:v[0].q.split('\n\nThe planned event')[0],told:!wrong.some(w=>k.includes(w+'|')),yes:true});
// names: capitalised words not first in the sentence, or first and capitalised twice; place words left in
const names=w=>[...w.matchAll(/(?<!^)(?<![.!?]\s)\b(?:[A-Z][a-z']+(?:[ -][A-Z][a-z']+)*)|^(?:The |A |An )?((?:[A-Z][a-z']+)(?:[ -][A-Z][a-z']+)*)/g)].map(m=>(m[1]??m[0]).replace(/'s$/,'')).filter(n=>!/^(A|An|The)$/.test(n));
console.log('empty texts',set.filter(s=>s.text.length<200).length);
const yes=set.filter(s=>s.yes);console.log('yes',yes.length,'told',yes.filter(s=>s.told).length,'wrong',yes.filter(s=>!s.told).length);
for(const s of yes){const low=s.text.toLowerCase();s.gone=names(s.what).filter(n=>!n.toLowerCase().split(/[ -]/).some(p=>p.length>3&&low.includes(p.replace(/s$/,''))));}
console.log('told, a name missing',yes.filter(s=>s.told&&s.gone.length).length,'wrong, a name missing',yes.filter(s=>!s.told&&s.gone.length).length);
for(const s of yes)if(!s.told||s.gone.length)console.log(s.told?'TOLD ':'WRONG',s.id,'| gone:',s.gone.join(', '),'|',s.what);
