import fs from 'fs';import crypto from 'crypto';
const h=s=>crypto.createHash('sha256').update(s).digest('hex');
const g={};for(const o of JSON.parse(fs.readFileSync('.run/549/shown.json')))(g[[o.run,o.n,o.what].join('|')]??=[]).push(o);
const seen=new Set();const all=Object.entries(g).map(([k,v])=>({k,what:v[0].what,q:v[0].q.split('\n\nThe planned event')[0],yes:v.length>1&&v.every(o=>+/YES ([\d.]+)/.exec(o.odds)[1]>=.9)}));
const yes=all.filter(a=>a.yes);const no=all.filter(a=>!a.yes&&!/hunt2/.test(a.k)).sort((a,b)=>h(a.k)<h(b.k)?-1:1).slice(0,14);
const cards=[...yes,...no].sort((a,b)=>h('x'+a.k)<h('x'+b.k)?-1:1);
fs.writeFileSync('.run/549/sheet.txt',cards.map((c,i)=>`##### CARD ${i+1}\nPLANNED EVENT: ${c.what}\n${c.q}\n`).join('\n'));
fs.writeFileSync('.run/549/key.tsv',cards.map((c,i)=>[i+1,c.yes?'yes':'no',c.k].join('\t')).join('\n'));console.log(cards.length,yes.length);
