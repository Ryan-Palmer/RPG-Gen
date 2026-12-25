// The 150 fresh pages (page-place.md section 6): 25 of each soak story, by turn, before anybody read them. In the first 12
// stories turns 1-12 went wrong on 21% of pages and turns 13-24 on 43%, so late turns are drawn about twice as thickly.
// Not a page of a fight. node draw.cjs <state.json> > fresh.json
const fs=require('fs');const S=JSON.parse(fs.readFileSync(process.argv[2],'utf8'));let seed=391;const rnd=()=>(seed=(seed*1103515245+12345)%2147483648)/2147483648;
const bands=[[1,12,3],[13,24,6],[25,36,5],[37,48,5],[49,60,6]],out=[];
for(const st of [...new Set(S.map(s=>s.Story))])for(const [a,b,n] of bands){const l=S.filter(s=>s.Story===st&&s.Page>=a&&s.Page<=b&&!s.Fight).map(s=>[rnd(),s.Page]).sort((x,y)=>x[0]-y[0]).slice(0,n).map(x=>x[1]).sort((x,y)=>x-y);out.push(...l.map(p=>st+'/'+p))}
console.log(JSON.stringify(out));
