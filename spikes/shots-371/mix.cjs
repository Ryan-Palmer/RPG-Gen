// node mix.cjs <out> <key> <run> [<run>...]: the lines of several runs in one pack, mixed; the key says which is which.
const fs=require("fs"),c=require("crypto");const[,,out,key,...runs]=process.argv;
const all=runs.flatMap(r=>fs.readFileSync(r+"/lines.jsonl","utf8").trim().split("\n").map(l=>{const o=JSON.parse(l);return{run:r,o,h:c.createHash("md5").update(r+o.Scenario+o.Seed+"/"+o.Page).digest("hex")}})).sort((a,b)=>a.h<b.h?-1:1);
fs.writeFileSync(out,all.map(({o},i)=>`## ${i+1}\nPAGE: ${o.Narration.replace(/\s+/g," ").trim()}\nLINE: ${o.New?o.New.Shot:"(none)"}\n`).join("\n"));
fs.writeFileSync(key,JSON.stringify(all.map(({run,o},i)=>({n:i+1,run,s:o.Scenario,seed:o.Seed,p:o.Page,round:o.Round,line:o.New?.Shot}))));console.log(all.length);
