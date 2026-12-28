// Could code tell? Each stranger without a name of their own whom a page made while a person of the plan had not yet been named to the players.
//   node spikes/second-self/rule.cjs <cases-numbered.json>
const fs=require("fs"),c=JSON.parse(fs.readFileSync(process.argv[2],"utf8")),R=f=>new Map(fs.readFileSync("spikes/second-self/"+f,"utf8").trim().split("\n").map(l=>l.split("\t")).map(p=>[p[0].trim(),p])),a=R("reader-a.tsv"),b=R("reader-b.tsv")
const cache={},pages=x=>{const k=x.Run+x.Story;if(!cache[k]){const[sc,sd]=x.Story.split("/");cache[k]=fs.readFileSync(`I:/Repos/RPGGen/evals/runs/${x.Run}/pages.jsonl`,"utf8").trim().split("\n").map(l=>JSON.parse(l)).filter(p=>p.Scenario==sc&&String(p.Seed)==sd).map(p=>p.Page)}return cache[k]}
const stop=new Set("with that their from into like eyes wearing holding figure dark heavy human young small large clutching looking".split(" "))
const words=t=>new Set((t.toLowerCase().match(/[a-z]{4,}/g)||[]).filter(w=>!stop.has(w)))
let asked=0
for(const x of c){const role=/^(the |an? )?[a-z' -]*$/i.test(x.Made.Name);const told=pages(x).filter(p=>p.Number<=x.Page).map(p=>p.Narration).join(" ")
 if(!x.ByPage||x.Made.Plans)continue
 for(const k of x.Known){if(!k.Plans||k.Life!="Alive"||told.includes(k.Name))continue
  const one=words(k.Concept+" "+k.Look+" "+k.Plans),two=words(x.Made.Name+" "+x.Made.Concept+" "+x.Made.Look),both=[...one].filter(w=>two.has(w)),la=a.get(x.N),lb=b.get(x.N)
  const same=la[1]=="same"&&lb[1]=="same"&&(la[2]==k.Name||lb[2]==k.Name)
  asked++;console.log(`${same?"SAME":la[1]+"/"+lb[1]} ${x.N} ${x.Made.Name} [${x.Made.Block}] ? ${k.Name} [${k.Block}] ${k.Place==x.Made.Place?"SAME PLACE":""} shared: ${both.join(",")} | plan: ${k.Plans.slice(0,140)} | made: ${x.Made.Concept.slice(0,80)}`)}}
console.log("pairs",asked)
