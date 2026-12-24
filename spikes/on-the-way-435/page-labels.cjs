// The root design of #435, offline: where two readers have the party as a move page ends, and as the next page ends (labels of
// #336, spikes/events-336/next-page/ at 0ff5dd6b), and the two readers' answers against each other.
// node spikes/on-the-way-435/page-labels.cjs <folder with a1.tsv a2.tsv b1.tsv b2.tsv> <next.json>
const fs=require('fs');const [d,nj]=process.argv.slice(2);
const L=f=>fs.readFileSync(`${d}/${f}.tsv`,'utf8').trim().split('\n').map(l=>l.split('\t').map(x=>x.trim()));
const one=Object.fromEntries([...L('a1'),...L('b1')].map(c=>[c[0],c])),two=Object.fromEntries([...L('a2'),...L('b2')].map(c=>[c[0],c]));
const rows=JSON.parse(fs.readFileSync(nj,'utf8')).sort((a,b)=>a.id<b.id?-1:1);
const R=rows.map((r,i)=>({...r,m1:one[i][1],m2:two[i][1],n1:one[i][2],n2:two[i][2]}));
const t=(l,f)=>{const c={};l.forEach(x=>{const k=f(x);c[k]=(c[k]??0)+1});return Object.entries(c).sort((a,b)=>b[1]-a[1]).map(([k,v])=>`${k} ${v}`).join(', ')};
const agree=R.filter(r=>r.m1===r.m2);
console.log('cases',R.length,'lines',new Set(R.map(r=>r.nextInput+r.id&&r.nextInput)).size,'| same word from both readers',agree.length);
console.log('disagree:',t(R.filter(r=>r.m1!==r.m2),r=>[r.m1,r.m2].sort().join('/')));
for(const k of ['AT','ONWAY','ELSE','SPLIT','UNCLEAR']){const l=agree.filter(r=>r.m1===k);console.log(`\nmove page ${k}: ${l.length}; the state moved on at once ${l.filter(r=>r.leftAtOnce).length}\n   next page (state unchanged): ${t(l.filter(r=>!r.leftAtOnce),r=>r.n1===r.n2?r.n1:'differ '+[r.n1,r.n2].sort().join('/'))}\n   label from the beat: ${t(l,r=>['ALL','NOBODY'].includes(r.who)?r.who:'one')}`)}

// Was the player's next line written beforehand (a scenario file) or by a player who had read the page (the player-bot)?
const script=new Set();const walk=p=>fs.statSync(p).isDirectory()?fs.readdirSync(p).forEach(f=>walk(p+'/'+f)):script.add(fs.readFileSync(p,'utf8'));walk('evals/scenarios');
const text=[...script].join('\n');const isScript=s=>text.includes(JSON.stringify(s).slice(1,-1));
const there=(a,b)=>a==='AT'&&b==='AT'?1:a!=='AT'&&b!=='AT'?0:null;const stay=R.filter(r=>!r.leftAtOnce);
const sum=(n,l)=>{const m=l.filter(r=>there(r.m1,r.m2)===0);const x=v=>m.filter(r=>there(r.n1,r.n2)===v).length;const right=l.filter(r=>there(r.m1,r.m2)===1).length;console.log(`${n}: ${l.length} moves, there ${right}, not there ${m.length} -> next page there ${x(1)}, not ${x(0)}, readers differ ${x(null)}; next page overall there ${l.filter(r=>there(r.n1,r.n2)===1).length}, not ${l.filter(r=>there(r.n1,r.n2)===0).length}`)};
console.log('');sum('all, state unchanged',stay);sum('next line from a script',stay.filter(r=>isScript(r.nextInput)));sum('next line from a player who read the page',stay.filter(r=>!isScript(r.nextInput)));
const gon=r=>/gondola to the customs/.test(JSON.stringify(input[r.id]));const input=Object.fromEntries(['who-gate','who-gate-more'].flatMap(f=>JSON.parse(fs.readFileSync(`evals/labelled/${f}.json`)).items).map(i=>[i.id,i.input]));
sum('the gondola line',stay.filter(gon));sum('without the gondola line',stay.filter(r=>!gon(r)));
