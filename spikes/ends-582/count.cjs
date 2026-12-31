const fs=require("fs"),path=require("path");const R="I:/Repos/RPGGen/evals/runs/";
const files=[];const walk=(d,n)=>{for(const e of fs.readdirSync(d,{withFileTypes:true})){const p=d+"/"+e.name;if(e.isDirectory()){if(n<5&&e.name!="tape")walk(p,n+1)}else if(e.name.endsWith(".jsonl")&&!/^(calls|notebook|drawn|pictures|voice|drafts|chronicle)/.test(e.name))files.push(p)}};
for(const d of fs.readdirSync(R)){if(!/^2026122[2-9]|^2026123/.test(d)||/blind|sheet-2|sheet2/.test(d))continue;const s=fs.statSync(R+d);if(s.isDirectory())walk(R+d,0)}
let pages=0;const seen=new Set(),ends=[],sales=[];
for(const f of files){let t;try{t=fs.readFileSync(f,"utf8")}catch{continue}for(const l of t.split("\n")){if(!l.includes('"Requested"'))continue;let o;try{o=JSON.parse(l)}catch{continue}
 const p=o.Requested?o:o.Page&&o.Page.Requested?o.Page:null;if(!p||!p.Events||p.Number===0)continue;const k=p.Input+"|"+(p.Narration||"").slice(0,200);if(seen.has(k))continue;seen.add(k);pages++;
 const run=f.slice(R.length);const E=p.Events;const q=E.filter(e=>e.QuestEnded&&JSON.stringify(e.QuestEnded).includes("Completed"));
 if(q.length){const asked=p.Requested.some(x=>x.CompleteQuest);ends.push({run,n:p.Number,input:p.Input,fight:p.Round!=null,asked,quest:q.map(e=>e.QuestEnded.quest).join(),paid:E.filter(e=>e.PromiseKept).length,gold:E.filter(e=>e.PromisePaid).reduce((a,e)=>a+e.PromisePaid.gold,0),said:p.Summary})}
 if(p.Round==null){const g=E.filter(e=>e.GoldChanged).map(e=>e.GoldChanged);sales.push({run,input:p.Input,g,made:E.filter(e=>e.ItemCreated).map(e=>[e.ItemCreated.Name,JSON.stringify(e.ItemCreated.Holder)]),moved:E.filter(e=>e.ItemTransferred).map(e=>e.ItemTransferred),req:p.Requested.filter(x=>x.ChangeGold||x.CreateItem||x.TransferItem),promise:E.some(e=>e.PromisePaid||e.PromiseKept),lore:p.Summary})}
}}
console.log("files",files.length,"pages",pages,"ends",ends.length,"with a promise kept",ends.filter(e=>e.paid).length);
fs.writeFileSync(__dirname+"/ends.json",JSON.stringify(ends));fs.writeFileSync(__dirname+"/sales.json",JSON.stringify(sales));
