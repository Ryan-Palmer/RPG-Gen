// The readers' sheets: every different line that names an offered place by all its name, at most two pages of each. node sheets.cjs (repo root, after named.fsx)
const fs=require('fs'),d='.run/m453/',r=fs.readFileSync(d+'runs.jsonl','utf8').trim().split('\n').map(JSON.parse)
const full=x=>x.How!=='some',flat=t=>String(t).replace(/\s+/g,' ').trim(),seen={},items=[]
for(const p of r)if(!p.IsPress)for(const place of [...new Map([...p.Named,...p.Shown].filter(full).map(x=>[x.Id,x])).values()]){const k=p.Input+place.Id;seen[k]=(seen[k]||0)+1;if(seen[k]<=2)items.push({n:items.length+1,place,...p})}
fs.writeFileSync(d+'items.json',JSON.stringify(items))
const text=items.map(p=>`## ${p.n}\nHERE: ${p.Here}\nPAGE BEFORE, its end: ${flat(p.Before).slice(-350)}\nLINE: ${flat(p.Input)}\nPLACE: ${p.place.Name}\nPAGE: ${flat(p.Text)}\n`)
const half=Math.ceil(items.length/2);fs.writeFileSync(d+'sheet-1.md',text.slice(0,half).join('\n'));fs.writeFileSync(d+'sheet-2.md',text.slice(half).join('\n'))
console.log(items.length,'items',new Set(items.map(p=>p.Input)).size,'lines; pages in all',Object.values(seen).reduce((a,b)=>a+b,0))
