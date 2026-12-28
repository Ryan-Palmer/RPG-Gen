const fs=require('fs');const d='spikes/rehearsal/readers/reading-4/';
const key=Object.fromEntries(JSON.parse(fs.readFileSync(d+'key.json')).map(k=>[k.Code,k]));
const by={};
for(const f of fs.readdirSync(d).filter(f=>/^[ABC]\d+\.txt$/.test(f)))for(const l of fs.readFileSync(d+f,'utf8').split('\n').filter(x=>x.trim())){const j=JSON.parse(l);(by[j.Story]??=[]).push([f[0],j.Standoffs])}
for(const g of ['New','Old']){let tot=0;for(const k of Object.values(key).filter(k=>k.Group===g)){const c={};console.log(`\n## ${g} ${k.Scenario} s${k.Seed} (${k.Code}) ${k.Run}`);
for(const [r,ss] of by[k.Code]){const s=new Set();for(const x of ss){console.log(`  ${r} p${x.From}-${x.To} ${x.What}`);for(let i=Math.max(1,x.From);i<=x.To;i++)s.add(i)}for(const p of s)c[p]=(c[p]||0)+1}
const n=Object.keys(c).filter(p=>c[p]>=2);tot+=n.length;console.log('  >=2: '+n.length+' : '+n.join(','))}console.log('TOTAL',g,tot)}
