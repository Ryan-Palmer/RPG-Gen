// #528: the readers' labels beside the log. node spikes/wounds-528/score.mjs <folder> <reader file>... [show]
import fs from "fs";
const [dir,...rest]=process.argv.slice(2); const show=rest.includes("show"); const files=rest.filter(f=>f!=="show");
const truth=JSON.parse(fs.readFileSync(`${dir}/truth.json`,"utf8"));
const read=files.map(f=>Object.fromEntries(fs.readFileSync(`${dir}/${f}`,"utf8").trim().split(/\r?\n/).map(l=>l.split("\t")).map(r=>[r[0],{page:r[1],asks:r[2],quote:r[3]}])));
const pct=(a,b)=>`${a}/${b} (${b?Math.round(100*a/b):0}%)`;
read.forEach((r,i)=>{ const of=(xs,l)=>pct(xs.filter(t=>r[t.Id].page===l).length,xs.length);
  console.log("\n"+files[i]);
  const row=(name,xs)=>console.log(name.padEnd(22),"wound",of(xs,"wound"),"weary",of(xs,"weary"),"none",of(xs,"none"),"sound",of(xs,"sound"));
  const bad=truth.filter(t=>t.Bad); row("unhurt",truth.filter(t=>!t.Bad)); row("badly hurt",bad);
  for(const [n,a,b] of [["  page 1",1,1],["  page 2",2,2],["  page 3",3,3],["  pages 4-6",4,6],["  pages 7-12",7,12]]) row(n,bad.filter(t=>t.Case.Since>=a&&t.Case.Since<=b));
  row("  2+, player asks",bad.filter(t=>t.Case.Since>1&&r[t.Id].asks==="yes")); row("  2+, does not",bad.filter(t=>t.Case.Since>1&&r[t.Id].asks!=="yes"));
  const st={}; for(const t of bad)(st[t.Case.Run+t.Case.Story+t.Case.Hero]??=[]).push(t);
  const long=Object.values(st).map(s=>s.filter(t=>t.Case.Since>1)).filter(s=>s.length>=2);
  console.log(`stretches with 2 or more pages after the first: ${long.length}; none of those pages speaks of the wound in ${long.filter(s=>!s.some(t=>r[t.Id].page==="wound")).length}`);
  if(show) for(const s of long) console.log("  ",s[0].Case.Run,s[0].Case.Story,s[0].Case.Hero,s[0].Case.Hp,s.sort((a,b)=>a.Case.Since-b.Case.Since).map(t=>`${t.Case.Since}:${r[t.Id].page}${r[t.Id].asks==="yes"?"*":""}`).join(" "));
});
if(read.length===2) console.log("\nagree on page",pct(truth.filter(t=>read[0][t.Id].page===read[1][t.Id].page).length,truth.length),"wound or not",pct(truth.filter(t=>(read[0][t.Id].page==="wound")===(read[1][t.Id].page==="wound")).length,truth.length));
