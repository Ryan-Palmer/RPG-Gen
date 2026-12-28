// The unread cases the question would be asked on, for two blind readers: node spikes/log-behind/reserve-draw.cjs <measures.tsv> <rows.json> <out>
// Asked: named outside speech, not hostile, not moved by an order on this page.
const fs=require("fs"),[,,M,R,out]=process.argv,L=f=>fs.readFileSync(f,"utf8").trim().split(/\r?\n/).map(l=>l.split("\t")),D="spikes/log-behind/"
const by=new Map(L(M).map(r=>[[r[1],r[2],r[3],r[4],r[5]].join(),r])),raw=new Map(JSON.parse(fs.readFileSync(R)).map(r=>[r.Hash,r]))
const asked=x=>x[17]=="True"&&!raw.get(x[0]).Hostile&&!raw.get(x[0]).Op,cache={}
const pages=(run,st)=>{const[sc,sd]=st.split("/");return cache[run+st]??=fs.readFileSync(`I:/Repos/RPGGen/evals/runs/${run}/pages.jsonl`,"utf8").trim().split("\n").map(l=>JSON.parse(l)).filter(p=>p.Scenario==sc&&String(p.Seed)==sd).map(p=>p.Page)}
const item=(x,n)=>{const r=raw.get(x[0]),all=pages(r.Run,r.Story),s=all[0].Summary.match(/ with (.*)\.$/),h=s?s[1].split(". ")[0]:"?",p=i=>all.find(q=>q.Number==i)||null,cut=q=>q&&{Number:q.Number,Input:q.Input,Narration:q.Narration};return{Id:n,Hash:x[0],Kind:x[1],Run:r.Run,Story:r.Story,Page:r.Page,Who:r.Who,Heroes:h,Before:cut(p(r.Page-1)),This:cut(p(r.Page)),After:cut(p(r.Page+1))}}
const show=(q,t)=>q?`-- ${t}${q.Input?`\n[player] ${q.Input}`:""}\n${q.Narration}\n`:`-- ${t}: none\n`
const packet=i=>`######## ${i.Id}\nHEROES: ${i.Heroes}\nPERSON: ${i.Who}\n${show(i.Before,"the page before")}${show(i.This,"THE PAGE")}${show(i.After,"the page after")}`
const res=L(D+"reserve.tsv").map(r=>by.get(r.join())).filter(asked).sort((a,b)=>a[0].slice(9)<b[0].slice(9)?-1:1).map((x,i)=>item(x,"r"+(i+1)))
const read=L(D+"key.tsv").filter(k=>["MOVE","AWAY"].includes(k[1])).map(k=>[by.get([k[1],k[2],k[3],k[4],k[5]].join()),k[0]]).filter(([x])=>asked(x)).map(([x,n])=>item(x,n))
const known=new Set([...res,...read].map(i=>i.Hash)),rest=[...by.values()].filter(x=>["MOVE","AWAY"].includes(x[1])&&asked(x)&&!known.has(x[0])).map((x,i)=>item(x,"o"+(i+1)))
fs.writeFileSync(out+"/set-read.json",JSON.stringify(read));fs.writeFileSync(out+"/set-unread.json",JSON.stringify(res));fs.writeFileSync(out+"/set-rest.json",JSON.stringify(rest))
for(const w of["ra","rb"]){fs.mkdirSync(`${out}/${w}`,{recursive:true});fs.writeFileSync(`${out}/${w}/scenes.txt`,res.map(packet).join("\n"));fs.copyFileSync(D+"reader.md",`${out}/${w}/brief.md`)}
fs.writeFileSync(D+"unread-key.tsv",res.map(i=>[i.Id,i.Kind,i.Run,i.Story,i.Page,i.Hash].join("\t")).join("\n")+"\n")
console.log("read",read.length,"unread",res.length,"rest",rest.length)
