// The readers' sheets: every different page of the lines in which one hero speaks to another. node sheets.cjs (from the repo root, after gather.fsx and the sorting)
const fs=require('fs'),d='.run/m513/'
const pages=fs.readFileSync(d+'runs.jsonl','utf8').trim().split('\n').map(JSON.parse)
const lines=[...new Set(pages.map(p=>p.Input))]
const keep=new Set([...fs.readFileSync(d+'sorted.txt','utf8').trim().split(/\s+/).map(Number),319].map(n=>lines[n-1]))
const flat=t=>String(t).replace(/\s+/g,' ').trim()
const rolls=p=>p.Rolls.map(r=>/"Success":true|"Won":true/.test(r)?'won':/"Success":false|"Won":false/.test(r)?'lost':'').filter(Boolean).join(', ')
const items=pages.filter(p=>keep.has(p.Input)).map((p,i)=>({n:i+1,...p}))
fs.writeFileSync(d+'items.json',JSON.stringify(items))
const text=items.map(p=>`## ${p.n}\nHEROES: ${p.Party.join(', ')}\nLINE: ${flat(p.Input)}\nPLAN:\n${(p.First??p.Plan).map(a=>'- '+flat(a)).join('\n')}\nNOTES: ${flat(p.Beat)}\nPAGE: ${flat(p.Text)}\n`)
const third=Math.ceil(items.length/3)
for(const k of [0,1,2])fs.writeFileSync(`${d}sheet-${k+1}.md`,text.slice(k*third,(k+1)*third).join('\n'))
console.log(items.length,'items',third,'a sheet; samples of rolls:',items[0].Rolls[0])
