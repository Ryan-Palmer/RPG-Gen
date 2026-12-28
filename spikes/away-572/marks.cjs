// #572, marks M1 to M3 on the older pairs. node spikes/away-572/marks.cjs
const fs=require("fs"),L=f=>fs.readFileSync("spikes/away-572/"+f,"utf8").trim().split("\n").map(l=>l.trimEnd().split("\t")),m=f=>new Map(L(f).map(p=>[p[0],p])),a=m("older-a.tsv"),b=m("older-b.tsv")
const rows=L("key-older.tsv").filter(k=>a.has(k[0])&&b.has(k[0])).map(k=>({k,a:a.get(k[0]),b:b.get(k[0]),kind:k[6]=="False"&&k[7]=="True"?1:k[6]=="True"&&k[7]=="False"?2:3}))
for(const i of[1,2,3])console.log(["","where","next","shows"][i],"agree",rows.filter(r=>r.a[i]==r.b[i]).length,"of",rows.length)
for(const kind of[1,2,3]){const s=rows.filter(r=>r.kind==kind);console.log(`rule ${kind}: both FINE ${s.filter(r=>r.a[2]=="FINE"&&r.b[2]=="FINE").length} of ${s.length}; both WRONG ${s.filter(r=>r.a[2]=="WRONG"&&r.b[2]=="WRONG").length}; either WRONG ${s.filter(r=>r.a[2]=="WRONG"||r.b[2]=="WRONG").length}`)}
for(const r of rows.filter(r=>r.kind<3))console.log("rule",r.kind,r.k[0],r.k[1].slice(6),r.k[2],r.k[5],r.k[4],"|",r.a[1]+"/"+r.b[1],"|",r.a[2]+"/"+r.b[2],"|",r.a[3]+"/"+r.b[3],"|",r.a[4],"|",r.b[4])
