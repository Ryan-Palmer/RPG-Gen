// Mark 3: of the saved cases nobody has read, 20 that the question would move and 16 that it would not, mixed, for two blind readers.
// node spikes/log-behind/moves-draw.cjs <out folder with set-*.json>
const fs=require("fs"),out=process.argv[2],D="spikes/log-behind/",J=f=>fs.readFileSync(D+f,"utf8").trim().split(/\r?\n/).map(l=>JSON.parse(l)),low=r=>Math.min(...r.odds.map(o=>{if(!o)return 0;const s=o.with+o.apart+o.told;return s<.5?0:o.with/s}))
const moved=new Set,sets={read:"tuned.jsonl",unread:"unread.jsonl",rest:"rest.jsonl"},pages=new Set,stories=new Set,asked=new Set,all={};let n=0
for(const s in sets){const items=new Map(JSON.parse(fs.readFileSync(`${out}/set-${s}.json`)).map(i=>[i.Id,i]));let m=0;for(const r of J(sets[s])){const i=items.get(r.id),k=[i.Run,i.Story,i.Page].join();asked.add(k);n++;if(low(r)>=.95){m++;pages.add(k);stories.add(i.Run+i.Story);moved.add(i.Id)}}console.log(s,"asked",items.size,"moved",m);all[s]=[...items.values()]}
console.log("asked",n,"on",asked.size,"pages; would move somebody on",pages.size,"pages in",stories.size,"stories")
const byHash=(a,b)=>a.Hash.slice(20)<b.Hash.slice(20)?-1:1,per={},take=(want,yes)=>all.rest.filter(i=>moved.has(i.Id)==yes).sort(byHash).filter(i=>{const k=i.Run+i.Story+yes;per[k]=(per[k]||0)+1;return per[k]<=1}).slice(0,want)
const pick=[...take(20,true),...take(16,false)].sort((a,b)=>a.Hash.slice(30)<b.Hash.slice(30)?-1:1)
const show=(q,t)=>q?`-- ${t}${q.Input?`\n[player] ${q.Input}`:""}\n${q.Narration}\n`:`-- ${t}: none\n`
const text=pick.map((i,x)=>`######## m${x+1}\nHEROES: ${i.Heroes}\nPERSON: ${i.Who}\n${show(i.Before,"the page before")}${show(i.This,"THE PAGE")}${show(i.After,"the page after")}`).join("\n")
for(const w of["ma","mb"]){fs.mkdirSync(`${out}/${w}`,{recursive:true});fs.writeFileSync(`${out}/${w}/scenes.txt`,text);fs.copyFileSync(D+"reader.md",`${out}/${w}/brief.md`)}
fs.writeFileSync(D+"moves-key.tsv",pick.map((i,x)=>["m"+(x+1),moved.has(i.Id)?"moved":"kept",i.Id,i.Run,i.Story,i.Page].join("\t")).join("\n")+"\n");console.log("for the readers",pick.length,"moved",pick.filter(i=>moved.has(i.Id)).length)
