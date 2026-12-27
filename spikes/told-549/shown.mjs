import fs from 'fs';import path from 'path';
const root='I:/Repos/RPGGen/evals/runs';
const out=[];
for(const run of fs.readdirSync(root)){ if(run<'20261225')continue;
 const s=path.join(root,run,'stories'); if(!fs.existsSync(s))continue;
 for(const st of fs.readdirSync(s)){const f=path.join(s,st,'calls.jsonl'); if(!fs.existsSync(f))continue;
  for(const l of fs.readFileSync(f,'utf8').split('\n')){ if(!l.includes('Does this page show the planned event'))continue;
   const c=JSON.parse(l); out.push({run,st,n:c.Number,odds:c.Odds,what:/The planned event: (.*)/.exec(c.Question)[1],q:c.Question}); } } }
fs.writeFileSync('.run/549/shown.json',JSON.stringify(out));
const g={};for(const o of out){const k=[o.run,o.st,o.n,o.what].join('|');(g[k]??=[]).push(o.odds)}
let yes=0;const rows=[];for(const[k,v]of Object.entries(g)){const m=v.map(x=>+/YES ([\d.]+)/.exec(x)?.[1]);const y=m.length>1&&m.every(x=>x>=.9);if(y)yes++;rows.push([y,k,m.join(',')])}
console.log(Object.keys(g).length,'asked',yes,'yes');for(const r of rows)if(r[0])console.log(r.join(' ').slice(0,260));
