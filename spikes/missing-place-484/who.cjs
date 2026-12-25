// Adds who wrote each line (script, bot: any line in no scenario file, played). node spikes/missing-place-484/who.cjs
const fs=require('fs');const p=JSON.parse(fs.readFileSync('.run/mp/pages.json'));
const T=[];const walk=d=>fs.statSync(d).isDirectory()?fs.readdirSync(d).forEach(f=>walk(d+'/'+f)):T.push(fs.readFileSync(d,'utf8'));walk('evals/scenarios');const t=T.join('\n');const S=new Map();const script=s=>{if(!S.has(s))S.set(s,t.includes(JSON.stringify(s).slice(1,-1)));return S.get(s)};
for(const x of p)x.Who=x.Source==='played'?'played':/-(long|chaotic|cooperative|adversarial)\//.test(x.Story)||!script(x.Input)?'bot':'script';
const c={};for(const x of p){(c[x.Who]??={pages:0,lines:new Set()}).pages++;c[x.Who].lines.add(x.Input)}for(const k in c)console.log(k,c[k].pages,c[k].lines.size);
fs.writeFileSync('.run/mp/pages2.json',JSON.stringify(p));
