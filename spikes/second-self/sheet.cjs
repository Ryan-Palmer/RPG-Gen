// The blind readers' sheet: node spikes/second-self/sheet.cjs <cases.json> <folder> <parts>
const fs=require("fs"),cr=require("crypto"),[,,from,out,parts]=process.argv
const h=x=>cr.createHash("md5").update(x).digest("hex"),cut=(s,n)=>s.length>n?s.slice(0,n)+"...":s
const all=JSON.parse(fs.readFileSync(from,"utf8"))
const some=all.filter(x=>x.Known.length&&(x.ByPage||x.Made.Plans)).sort((a,b)=>h(a.Now.Narration+a.Made.Name)<h(b.Now.Narration+b.Made.Name)?-1:1)
some.forEach((x,i)=>x.N="s"+(i+1))
const text=x=>{const shown=[...x.Before.slice(-1),x.Now,...x.After].map(p=>p.Input+" "+p.Narration).join(" ")
 const near=k=>k.Page>0||k.Plans||k.Place==x.Here||shown.includes(k.Name)
 const line=k=>`  - ${k.Name} (${k.Life=="Alive"?"":k.Life+", "}at ${k.Place}, since page ${k.Page}): ${cut(k.Concept,110)}. ${cut(k.Look,170)}`
 const far=x.Known.filter(k=>!near(k)).map(k=>k.Name)
 const page=(m,p)=>`${m} (page ${p.Number}) The player: ${cut(p.Input,260)}\n  ${p.Narration.replace(/\s+/g," ")}`
 return [`## ${x.N}`,`NEW: ${x.Made.Name} (at ${x.Made.Place}; the party is at ${x.Here}): ${cut(x.Made.Concept,110)}. ${cut(x.Made.Look,200)}`,"KNOWN:",...x.Known.filter(near).map(line),...(far.length?["  - elsewhere, not on these pages: "+far.join(", ")]:[]),
  ...x.Before.slice(-1).map(p=>page("BEFORE",p)),page("NOW",x.Now),...x.After.map(p=>page("AFTER",p))].join("\n")}
fs.mkdirSync(out,{recursive:true})
const size=Math.ceil(some.length/parts)
for(let i=0;i<parts;i++){const t=some.slice(i*size,(i+1)*size).map(text).join("\n\n");fs.writeFileSync(`${out}/part${i+1}.txt`,t);console.log(`part${i+1}`,Math.min(size,some.length-i*size),"scenes",some[i*size].N,t.length,"characters")}
fs.writeFileSync(from.replace(".json","-numbered.json"),JSON.stringify(some));fs.copyFileSync("spikes/second-self/reader.md",out+"/brief.md");console.log(some.length)
