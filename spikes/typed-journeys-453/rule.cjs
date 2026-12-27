// What each form of the rule would have offered, over all typed pages: the readers' answer about a line is carried to every page with that line and place. node rule.cjs
const fs=require('fs'),d='.run/m453/',read=f=>Object.fromEntries(fs.readFileSync(d+f,'utf8').trim().split(/\r?\n/).map(l=>{const [n,l1,p]=l.split('\t').map(x=>x.trim());return [n,{l:l1,p}]}))
const a=read('read-1.tsv'),b=read('read-2.tsv'),it=JSON.parse(fs.readFileSync(d+'items.json','utf8'))
const typed=fs.readFileSync(d+'runs.jsonl','utf8').trim().split('\n').map(JSON.parse).filter(p=>!p.IsPress)
const same=(n,k)=>a[n][k]===b[n][k]?a[n][k]:'differ',line=new Map(),page=new Map()
for(const p of it){const l=same(p.n,'l'),k=p.Input+'|'+p.place.Id;line.set(k,line.has(k)&&line.get(k)!==l?'differ':l);page.set([p.Run,p.Story,p.Page,p.place.Id].join('|'),same(p.n,'p'))}
const rules={'all words':x=>x.How!=='some','whole name':x=>x.How==='whole','whole, not where they stand or stood':(x,p)=>x.How==='whole'&&!p.StandsIn.includes(x.Id)&&x.Name!==p.Here&&!p.GoesOn}
rules['the same, visited only']=(x,p)=>rules['whole, not where they stand or stood'](x,p)&&x.Visited
for(const [name,rule] of Object.entries(rules)){const l={},told={};let pages=0,many=0,journeys=0
 for(const p of typed){if(p.FightAfter)continue;const s=p.Shown.filter(x=>rule(x,p));if(!s.length)continue;pages++;if(s.length>1)many++;if(s.some(x=>x.IsJourney))journeys++
  const of=s.map(x=>line.get(p.Input+'|'+x.Id)||'unread'),best=['PARTY','ONE','differ','NOT','HERE','unread'].find(x=>of.includes(x));l[best]=(l[best]||0)+1
  if(best==='PARTY'){const t=s.map(x=>page.get([p.Run,p.Story,p.Page,x.Id].join('|'))).find(Boolean)||'page not read';told[t]=(told[t]||0)+1}}
 console.log(name+':',pages,'pages,',(100*pages/typed.length).toFixed(1),'in 100; two or more',many,'; journeys',journeys,l,'the page tells them, of PARTY',told)}
const both=typed.filter(p=>!p.FightAfter&&p.Shown.filter(x=>rules['whole, not where they stand or stood'](x,p)).length>1);console.log(both.map(p=>p.Shown.filter(x=>x.How==='whole').map(x=>x.Id).join(' / ')))
