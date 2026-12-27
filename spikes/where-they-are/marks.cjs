// The marks of page-place.md section 6. node marks.cjs <labels.json> <out.jsonl>     labels.json: labels.cjs
const fs=require('fs');const L=JSON.parse(fs.readFileSync(process.argv[2],'utf8')),A=Object.fromEntries(fs.readFileSync(process.argv[3],'utf8').trim().split('\n').map(l=>JSON.parse(l)).map(r=>[r.Id,r]));
const norm=s=>s.toLowerCase().replace(/[’]/g,"'").replace(/^the /,'').trim();
const least=(odds,w)=>odds.length===2&&odds.every(o=>o)?Math.min(...odds.map(o=>{const s=Object.values(o).reduce((a,b)=>a+b,0);return s>0?(o[w]??0)/s:0})):0;
const T=0.9;const rows=L.map(l=>{const a=A[l.id];if(!a)throw 'no answer for '+l.id;const there=least(a.There,'YES')>=T,away=least(a.There,'NO')>=T;let to=null;if(away&&a.Where.length)for(const k in a.Answers)if(least(a.Where,k)>=T)to=a.Answers[k];
 const moved=to&&!['WAY','PARTED','OTHER'].includes(to)&&norm(to)!==norm(a.At)?norm(to):null;return {...l,there,away,to,moved,first:a.First,sec:a.Seconds,round:a.Round}});
const report=(name,R)=>{const stay=R.filter(r=>['right','near','parted','way'].includes(r.kind)),known=R.filter(r=>r.kind==='far known'),lack=R.filter(r=>r.kind==='far lacks'),way=R.filter(r=>r.kind==='way'),right=R.filter(r=>r.kind==='right');
 const wrong=stay.filter(r=>r.moved&&r.moved!==r.truth),mended=known.filter(r=>r.moved===r.truth);const s=l=>new Set(l.map(r=>r.stretch)).size;
 console.log(`\n${name}: ${R.length} pages\nN1 pages that should stay, moved to a place not the readers': ${wrong.length} of ${stay.length} (at most ${Math.floor(stay.length*0.02)})`);
 for(const r of wrong)console.log('    ',r.id,r.kind,'state',r.at,'-> moved to',r.moved);
 console.log(`N2 truly elsewhere, known place, put right: ${mended.length} of ${known.length}; stretches ${s(mended)} of ${s(known)}`);
 const h=[...known,...lack,...way];console.log(`N3 called there when elsewhere or on the way: ${h.filter(r=>r.there).length} of ${h.length}`);
 console.log(`N4 called there when page and state agree: ${right.filter(r=>r.there).length} of ${right.length}`);
 console.log(`reported: known ones moved to a wrong place ${known.filter(r=>r.moved&&r.moved!==r.truth).length}; lacking ones moved somewhere ${lack.filter(r=>r.moved).length} of ${lack.length}; near ones moved ${R.filter(r=>r.kind==='near'&&r.moved).length} of ${R.filter(r=>r.kind==='near').length}; sure NO on known ${known.filter(r=>r.away).length}, on right ${right.filter(r=>r.away).length}; true place was offered on ${known.filter(r=>r.offered).length} of ${known.length}`)};
report('ALL',rows);report('the first 12 stories',rows.filter(r=>r.id[0]==='S'));report('the fresh pages',rows.filter(r=>r.id[0]==='T'));report('all, without pages of a fight',rows.filter(r=>!r.round));
const q=(f)=>{const v=rows.map(f).sort((a,b)=>a-b);return v[Math.floor(v.length*.95)].toFixed(2)};console.log('\np95 s: question 1',q(r=>r.first),'both',q(r=>r.sec));
