// The candidate: the party left a place, the page that tells it names the person outside speech, and so does the next page,
// on which the party stays: then code moves the person to the party. node spikes/log-behind/rule.cjs <measures.tsv>
const fs=require("fs"),L=f=>fs.readFileSync(f,"utf8").trim().split(/\r?\n/).map(l=>l.split("\t")),D="spikes/log-behind/",m=f=>new Map(L(D+f).map(p=>[p[0],p]))
const all=L(process.argv[2]),at=new Map(all.map(r=>[[r[2],r[3],r[5],r[4]].join(" "),r])),a=m("reader-a.tsv"),b=m("reader-b.tsv"),lab=new Map(L(D+"key.tsv").map(k=>[k[6],[a.get(k[0])[1],b.get(k[0])[1],a.get(k[0])[3],b.get(k[0])[3]]]))
const prev=(r,n)=>at.get([r[2],r[3],r[5],+r[4]-n].join(" ")),out=r=>r&&r[17]=="True"
const rules={
 "A. left on the page before, named on both":r=>r[1]=="AWAY"&&+r[16]==+r[4]-1&&out(r)&&out(prev(r,1)),
 "B. apart since any time, named on two pages running":r=>r[1]=="AWAY"&&+r[16]<+r[4]&&out(r)&&out(prev(r,1))&&/^party/.test(r[6]),
 "C. as B, and also on three":r=>r[1]=="AWAY"&&+r[16]<+r[4]-1&&out(r)&&out(prev(r,1))&&out(prev(r,2))&&/^party/.test(r[6]),
 "D. named on this page only, party stayed":r=>r[1]=="AWAY"&&+r[16]<+r[4]&&out(r)&&!out(prev(r,1))&&/^party/.test(r[6])}
for(const[n,f]of Object.entries(rules)){const s=all.filter(f),t=s.filter(r=>lab.has(r[0])),w=t.map(r=>lab.get(r[0])).map(l=>l[0]==l[1]?l[0]:"split"),c={};w.forEach(x=>c[x]=(c[x]||0)+1);console.log(n,"| rows",s.length,"persons and partings",new Set(s.map(r=>[r[2],r[3],r[5],r[16]].join())).size,"| read",t.length,c)}
const mv=all.filter(r=>r[1]=="MOVE"&&out(r));console.log("MOVE rows named outside speech",mv.length)
