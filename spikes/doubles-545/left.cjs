const fs=require("fs"),rl=require("readline");const slug=t=>t.toLowerCase().replace(/[^a-z0-9]+/g,"-").replace(/^-|-$/g,"");
(async()=>{let w=0,n=0,wo=0;for await(const l of rl.createInterface({input:fs.createReadStream(".run/545/new.jsonl")})){const r=JSON.parse(l);
 const ops=r.Ops.map(JSON.parse),items=ops.map(o=>o.CreateItem).filter(Boolean),people=ops.map(o=>o.CreateCharacter).filter(Boolean);
 const carried=people.flatMap(p=>p.Carrying.map(slug)),made=r.Made.map(m=>slug(m.split(/ x\d+ /)[0]));
 for(const s of new Set(items.map(i=>slug(i.Name))))if(carried.includes(s)){const is=items.filter(i=>slug(i.Name)===s),c=carried.filter(x=>x===s).length;if(made.filter(x=>x===s).length>Math.max(1,Math.min(c,is.reduce((a,i)=>a+i.Quantity,0))))console.log("DOUBLE",r.Run,r.Story,"p"+r.Page,r.Which,is.map(i=>`${i.Name} x${i.Quantity} -> ${i.Destination}${i.Description?"":" NODESC"}`).join(", "),"carriers",c)}
 const own={};for(const m of r.Made){const f=/^(.*) x\d+ \w+ with (.*?) \|/.exec(m);if(f)(own[slug(f[1])+" | "+f[2]]??=[]).push(m)}for(const k in own)if(own[k].length>1)console.log("OWN",r.Run,r.Story,"p"+r.Page,r.Which,own[k].join(" ; ").slice(0,260))}
})()
