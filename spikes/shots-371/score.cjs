// node score.cjs <key> <A> <B>: each run's marks 1 and 2 by both readers, and the pages that are not clean.
const fs=require('fs');const [k,A,B]=process.argv.slice(2).map(f=>JSON.parse(fs.readFileSync(f,'utf8')));
for(const run of [...new Set(k.map(x=>x.run))]){const r=k.filter(x=>x.run===run).map(x=>({...x,a:A.find(y=>y.n===x.n),b:B.find(y=>y.n===x.n)}));
const c=(q,t)=>r.filter(t(q)).length,both=q=>x=>x.a[q]==='Y'&&x.b[q]==='Y',split=q=>x=>x.a[q]!==x.b[q];
console.log('\n#####',run,r.length,'act both',c('act',both),'| passive both',c('passive',both),'split',c('passive',split),'| untold both',c('untold',both),'split',c('untold',split));
if(run.includes('tune3')||run.includes('gate')||run.includes('tune4')||run.includes('371-4'))for(const x of r)if(!both('act')(x)||x.a.passive+x.b.passive+x.a.untold+x.b.untold!=='NNNN')console.log(`${x.n} ${x.s} p${x.p}${x.round?'R':''} act ${x.a.act}${x.b.act} passive ${x.a.passive}${x.b.passive} untold ${x.a.untold}${x.b.untold}\n   ${x.line}\n   A: ${x.a.why}\n   B: ${x.b.why}`)}
