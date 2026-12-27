// Scores the field's gate (#552): node spikes/walk-stays-552/ends-score.cjs [readers]
const fs=require("fs"),d="I:/Repos/RPGGen/evals/runs/20261227-552-ends/"
const load=f=>fs.readFileSync(d+f,"utf8").trim().split("\n").map(x=>JSON.parse(x))
const gate=load("gate.jsonl"),head=load("head.jsonl"),ids=new Set(head.map(x=>x.Id)),mine=gate.filter(x=>ids.has(x.Id))
const p=(a,q)=>{a=[...a].sort((x,y)=>x-y);return a[Math.min(a.length-1,Math.floor(a.length*q))]}
const name=o=>typeof o=="string"?o:Object.keys(o)[0]
const row=(what,f)=>console.log(what.padEnd(34),String(f(head)).padStart(10),String(f(mine)).padStart(10))
if(!process.argv[2]){
 console.log("same pages:",head.length,"".padEnd(12),"v2","field".padStart(12))
 row("moved pages that move (F3)",r=>r.filter(x=>x.Kind=="moved"&&x.MovedTo).length)
 row("near pages that move",r=>r.filter(x=>x.Kind=="near"&&x.MovedTo).length)
 row("plain pages that move",r=>r.filter(x=>x.Kind=="plain"&&x.MovedTo).length)
 row("Resolver call, median s (F4)",r=>p(r.map(x=>x.Resolve),.5).toFixed(2))
 row("Resolver call, p95 s",r=>p(r.map(x=>x.Resolve),.95).toFixed(2))
 row("output tokens, median",r=>p(r.map(x=>x.Tokens),.5))
 row("output tokens a second",r=>(r.reduce((s,x)=>s+x.Tokens,0)/r.reduce((s,x)=>s+x.Resolve,0)).toFixed(1))
 row("repaired pages",r=>r.filter(x=>x.Repaired).length)
 row("pages with a refused op",r=>r.filter(x=>x.Rejected>0).length)
 row("ops a page",r=>(r.reduce((s,x)=>s+x.Answer.Ops.length,0)/r.length).toFixed(2))
 for(const o of["CreateCharacter","CreateItem","CreateLocation"])row(o,r=>r.reduce((s,x)=>s+x.Answer.Ops.filter(y=>name(y)==o).length,0))
 row("words of the beat, mean",r=>(r.reduce((s,x)=>s+x.Answer.Beat.split(/\s+/).length,0)/r.length).toFixed(1))
 row("#182 questions asked",r=>r.reduce((s,x)=>s+x.MoveChecks,0))
 console.log("gate: moved by the field",gate.filter(x=>x.Reached).length,"apart",gate.filter(x=>x.Apart).length)
}else{
 const read=f=>new Map(fs.readFileSync("evals/arrivals/"+f,"utf8").trim().split(/\r?\n/).map(l=>l.split("\t").map(s=>s.trim())))
 const a=read("ends-gate-a.tsv"),b=read("ends-gate-b.tsv");let agree=0;const bad=[]
 for(const x of gate){const u=a.get(x.Id),v=b.get(x.Id);for(const w of[u,v])if(!["here","way","else","unsure"].includes(w)&&!x.Near.includes(w))bad.push(x.Id+":"+w);if(u==v)agree++;x.Read=u==v?u:"unsure"}
 console.log("readers agree",agree,"of",gate.length,"bad answers",bad.join(" "))
 const at=x=>!["here","way","else","unsure"].includes(x.Read)
 for(const kinds of[["near","moved"],["plain"]]){const g=gate.filter(x=>kinds.includes(x.Kind)),not=g.filter(x=>["here","way","else"].includes(x.Read)),there=g.filter(at)
  const own=there.filter(x=>x.MovedTo&&!x.Reached),miss=there.filter(x=>!x.MovedTo||x.Reached)
  console.log("\n"+kinds.join("+"),"pages",g.length,"| at a near place",there.length,"not",not.length,"unsure",g.filter(x=>x.Read=="unsure").length)
  console.log(" F1 not there, moved by the field:",not.filter(x=>x.Reached).map(x=>x.Id+"="+x.Read).join(" ")||"none","| allowed",kinds[0]=="plain"?0:Math.floor(not.length*3/141))
  console.log(" there, moved to another place by the field:",there.filter(x=>x.Reached&&x.MovedTo!=x.Read).map(x=>x.Id).join(" ")||"none")
  console.log(" F2 there and no op:",miss.length,"| moved there by the field",miss.filter(x=>x.Reached&&x.MovedTo==x.Read).length,"| left:",miss.filter(x=>!x.Reached).map(x=>x.Id+"("+x.Answer.EndsAt+")").join(" "))
  console.log(" there, by the storyteller's own op",own.length,"| not there, moved by an op",not.filter(x=>x.MovedTo&&!x.Reached).length,"| unsure, moved by the field",g.filter(x=>x.Read=="unsure"&&x.Reached).map(x=>x.Id).join(" "))}
}
