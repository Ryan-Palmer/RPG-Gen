// #572: the two readers beside the log. node spikes/away-572/join.cjs
const fs=require("fs"),L=f=>fs.readFileSync("spikes/away-572/"+f,"utf8").trim().split("\n").map(l=>l.trimEnd().split("\t")),A=new Map(L("reader-a.tsv").map(p=>[p[0],p])),B=new Map(L("reader-b.tsv").map(p=>[p[0],p]))
const rows=L("key.tsv").map(k=>({id:k[0],run:k[1].slice(9),story:k[2],beat:k[3],who:k[4],at:k[5],named:k[6]=="True",seen:k[7]=="True",source:k[8],turn:k[9]=="True",came:+k[10],a:A.get(k[0]),b:B.get(k[0])}))
const both=(r,i)=>r.a[i]==r.b[i]?r.a[i]:r.a[i]+"/"+r.b[i],n=(t,f)=>{const c={};rows.forEach(r=>{const k=f(r);c[k]=(c[k]||0)+1});console.log("\n"+t);Object.entries(c).sort((x,y)=>y[1]-x[1]).forEach(([k,v])=>console.log("  "+v+"\t"+k))}
for(const[i,t]of[[1,"where"],[2,"next"],[3,"shows"]])console.log(t,"agree",rows.filter(r=>r.a[i]==r.b[i]).length,"of",rows.length)
n("WHERE",r=>both(r,1));n("NEXT",r=>both(r,2));n("SHOWS",r=>both(r,3))
n("code: words name them | readers: shows",r=>`${r.named} | ${both(r,3)}`)
n("log: seen | readers: where",r=>`${r.seen} | ${both(r,1)}`)
n("where | next",r=>`${both(r,1)} | ${both(r,2)}`)
n("seen, named or not | next",r=>`seen ${r.seen}, words name them ${r.named} | ${both(r,2)}`)
console.log("\nnot FINE by both");rows.filter(r=>r.a[2]!="FINE"||r.b[2]!="FINE").forEach(r=>console.log(r.id,r.run,r.story,r.at,r.who,"seen",r.seen,"named",r.named,"|",both(r,1),"|",both(r,2),"|",both(r,3),"|",r.a[4],"|",r.b[4]))
console.log("\nseen, words do not name them");rows.filter(r=>r.seen&&!r.named).forEach(r=>console.log(r.id,r.run,r.who,"|",both(r,1),"|",both(r,2),"|",both(r,3),"|",r.a[4]))
