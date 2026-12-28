// node spikes/log-behind/kinds-draw.cjs <measures.tsv> <sample.json> <out>: the wrong rows after a move of the party, one per person and parting
const fs=require("fs"),[,,M,S,out]=process.argv,L=f=>fs.readFileSync(f,"utf8").trim().split(/\r?\n/).map(l=>l.split("\t")),D="spikes/log-behind/",m=f=>new Map(L(D+f).map(p=>[p[0],p]))
const by=new Map(L(M).map(r=>[r[0],r])),a=m("reader-a.tsv"),b=m("reader-b.tsv"),sample=JSON.parse(fs.readFileSync(S)),seen={},text=[],key=[]
for(const r of sample){if(a.get(r.N)[1]!="WITH"||b.get(r.N)[1]!="WITH")continue;const x=by.get(r.Hash);if(!/^party/.test(x[6]))continue;const since=+x[16],k=[r.Run,r.Story,r.Id,since].join(" ");const id=seen[k];if(id){key.push([id,r.N,since,r.Page].join("\t"));continue}
const n="k"+(Object.keys(seen).length+1);seen[k]=n;key.push([n,r.N,since,r.Page].join("\t"));const[sc,sd]=r.Story.split("/"),all=fs.readFileSync(`I:/Repos/RPGGen/evals/runs/${r.Run}/pages.jsonl`,"utf8").trim().split("\n").map(l=>JSON.parse(l)).filter(p=>p.Scenario==sc&&String(p.Seed)==sd).map(p=>p.Page)
let want=[];for(let i=since-1;i<=r.Page;i++)want.push(i);if(want.length>7)want=[...want.slice(0,4),...want.slice(-3)]
const h=(all[0].Summary.match(/ with (.*)\.$/)||["","?"])[1].split(". ")[0];let last=want[0]-1
text.push(`######## ${n}\nHEROES: ${h}\nPERSON: ${r.Who}\n`+want.map(i=>{const p=all.find(p=>p.Number==i),gap=i!=last+1?"(some pages left out)\n":"";last=i;return p?`${gap}-- page ${i}${i==since?" GOING":""}${p.Input?`\n[player] ${p.Input}`:""}\n${p.Narration}\n`:""}).join(""))}
for(const w of["ka","kb"]){fs.mkdirSync(out+"/"+w,{recursive:true});fs.writeFileSync(`${out}/${w}/scenes.txt`,text.join("\n"));fs.copyFileSync(D+"kinds.md",`${out}/${w}/brief.md`)}
fs.writeFileSync(D+"kinds-key.tsv",key.join("\n")+"\n");console.log("scenes",text.length,"rows",key.length,"characters",text.join("").length)
