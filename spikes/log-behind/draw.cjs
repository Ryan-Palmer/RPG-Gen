// The sample for the readers. node spikes/log-behind/draw.cjs <rows.json> <out folder>
const fs=require("fs"),[,,from,out]=process.argv,want={MOVE:90,AWAY:80,STAY:70,SENT:4},rows=JSON.parse(fs.readFileSync(from,"utf8")).sort((a,b)=>a.Hash<b.Hash?-1:1),pick=[]
for(const kind in want){const per={};for(const r of rows){if(r.Kind!=kind)continue;const s=r.Run+r.Story;if((per[s]||0)>=2||pick.filter(x=>x.Kind==kind).length>=want[kind])continue;per[s]=(per[s]||0)+1;pick.push(r)}}
pick.sort((a,b)=>a.Hash.slice(9)<b.Hash.slice(9)?-1:1)
const cache={},pages=r=>{const[sc,sd]=r.Story.split("/");return cache[r.Run+r.Story]??=fs.readFileSync(`I:/Repos/RPGGen/evals/runs/${r.Run}/pages.jsonl`,"utf8").trim().split("\n").map(l=>JSON.parse(l)).filter(p=>p.Scenario==sc&&String(p.Seed)==sd).map(p=>p.Page)}
const heroes=r=>{const s=pages(r)[0].Summary.match(/ with (.*)\.$/);return s?s[1].split(". ")[0]:"?"}
const text=pick.map((r,i)=>{r.N="p"+(i+1);const all=pages(r),show=(n,t)=>{const p=all.find(p=>p.Number==n);return p?`-- ${t}${p.Input?`\n[player] ${p.Input}`:""}\n${p.Narration}\n`:`-- ${t}: none\n`};return `######## ${r.N}\nHEROES: ${heroes(r)}\nPERSON: ${r.Who}\n${show(r.Page-1,"the page before")}${show(r.Page,"THE PAGE")}${show(r.Page+1,"the page after")}`})
fs.writeFileSync(out+"/sample.json",JSON.stringify(pick));const n=Math.ceil(text.length/3)
for(const who of["a","b"])for(let i=0;i<3;i++){const d=`${out}/${who}${i+1}`;fs.mkdirSync(d,{recursive:true});fs.writeFileSync(d+"/scenes.txt",text.slice(i*n,(i+1)*n).join("\n"));fs.copyFileSync("spikes/log-behind/reader.md",d+"/brief.md")}
const c={};pick.forEach(r=>c[r.Kind]=(c[r.Kind]||0)+1);console.log(c,"stories",new Set(pick.map(r=>r.Run+r.Story)).size,"scenes",text.length,"characters",text.join("").length,"heroes unknown",pick.filter(r=>heroes(r)=="?").length)
