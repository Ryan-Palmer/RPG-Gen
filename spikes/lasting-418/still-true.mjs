// #418: "for now" lines that the age limit alone hides (the party is still there) while they are still true, on #394's tuning
// stories, whose readers gave the page each line ended.   node still-true.mjs <runs folder> <tune.json> <labels.json>
import fs from 'fs'
const [R,tuneFile,labels]=process.argv.slice(2),J=f=>JSON.parse(fs.readFileSync(f,'utf8')),L=J(labels),cache={}
const load=(r,s,m)=>{cache[r]??=fs.readFileSync(`${R}/${r}/pages.jsonl`,'utf8').split('\n').filter(l=>l.trim()).map(l=>JSON.parse(l)).filter(x=>x.Page);return cache[r].filter(x=>x.Scenario==s&&x.Seed==m).map(x=>x.Page).sort((a,b)=>a.Number-b.Number)}
for(const cap of [4,8,16]){let hid=0,ended=0,un=0,showings=0;const still=[]
 for(const s of J(tuneFile)){const P=load(s.Run,s.Scenario,s.Seed),last=P.at(-1).Number
  for(const l of s.Lines){const line=l.Fact?`${l.Fact} = ${l.Text}`:l.Text,o=L.find(o=>o.run==`${s.Run} ${s.Scenario} ${s.Seed}`&&o.line==line);if(!o||o.a.kind!='now'||o.b.kind!='now')continue
   const mv=P.find(p=>p.Number>l.Told&&p.Events.some(e=>e.PartyMoved&&e.PartyMoved.toward!=o.place))?.Number??last+1
   const rep=l.Replaced??last+1,off=l.Told+cap+1,end=Math.min(mv,rep,last+1);if(off>=end)continue;hid++
   if(!l.Scored){un++;continue}if(l.EndedFrom!=null&&l.EndedFrom<=off){ended++;continue}
   const until=Math.min(end,l.EndedFrom??last+1)-off;showings+=until;still.push(`${s.Story} told ${l.Told}, hidden ${until} pages while true: ${line}`)}}
 console.log(`after ${cap} pages: hidden by age alone ${hid}: already ended ${ended}, not scored ${un}, still true ${still.length} (${showings} page-showings)`);if(cap==8)still.forEach(x=>console.log('   '+x))}
