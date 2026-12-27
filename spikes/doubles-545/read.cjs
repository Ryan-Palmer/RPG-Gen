const fs=require("fs");const rows=fs.readFileSync(".run/545/changed.jsonl","utf8").trim().split("\n").map(JSON.parse);
const slug=t=>t.toLowerCase().replace(/[^a-z0-9]+/g,"-").replace(/^-|-$/g,"");
const name=l=>l.split(/ x\d+ /)[0];const at=l=>/ (with .*? \[.*?\]|lies at .*?|in .*?) \|/.exec(l.replace(name(l),""))?.[1];
let toCarrier=0,stay=[],own=0,inW=0,other=[];
for(const {old,now} of rows){const c=new Set([...old.Made,...now.Made].map(l=>slug(name(l))));let cls=[];
 for(const s of c){const a=old.Made.filter(l=>slug(name(l))===s),b=now.Made.filter(l=>slug(name(l))===s);if(JSON.stringify(a)===JSON.stringify(b))continue;
  if(b.length<a.length){const loose=b.some(l=>/ lies at /.test(l)&&!/ \| $/.test(l));if(loose&&!a.every(l=>/ lies at/.test(l)))stay.push([now,s,a,b]),cls.push("stay");else if(a.every(l=>/ \| $/.test(l)||/ Gear| Weapon| Armor/.test(l))&&a.filter(l=>/ \| .+/.test(l)).length===0)own++,cls.push("own");else toCarrier++,cls.push("carrier")}
  else {inW++;cls.push("in")}}
 if(!cls.length)other.push(now)}
console.log({toCarrier,stay:stay.length,own,insideWeapon:inW,movedOnly:other.length});
const seen=new Set();console.log("== STAYS LYING");for(const [n,s,a,b] of stay){const k=n.Story.split("/")[0]+n.Page+s+n.Beat;if(seen.has(k))continue;seen.add(k);const w=s.split("-").at(-1).slice(0,5);console.log(n.Run,n.Story,"p"+n.Page,b.join(" ; ").slice(0,150),"\n    ",(n.Beat+" || "+n.Narration).split(/(?<=[.!?”"]) +|\n+/).filter(x=>x.toLowerCase().includes(w)).slice(0,3).join(" ").slice(0,330))}
