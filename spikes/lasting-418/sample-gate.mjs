// #418: the gate set. 150 random lines from the 22 stories of #395's fresh list that the first sample did not take, and 50
// whose words tell of a death, an injury, a promise or a debt, one a story, from other eval stories. Never #394's gate stories.
//   node sample-gate.mjs <runs folder> <fresh.txt> <study stories.txt> <labels.json> <out folder>
import fs from 'fs'
const [R,freshList,study,seen,out]=process.argv.slice(2),cache={}
const read=r=>cache[r]??=fs.readFileSync(`${R}/${r}/pages.jsonl`,'utf8').split('\n').filter(l=>l.trim()).flatMap(l=>{try{const x=JSON.parse(l);return x.Page&&x.Scenario?[x]:[]}catch{return[]}})
const lines=k=>{const [r,s,n]=k.split(' '),P=read(r).filter(x=>x.Scenario==s&&x.Seed==n).map(x=>x.Page).sort((a,b)=>a.Number-b.Number),got=[],names={};let at
 for(const p of P)for(const e of p.Events??[]){if(e.StoryBegan)at=e.StoryBegan.start;if(e.LocationCreated){const l=e.LocationCreated.location??e.LocationCreated;names[l.Id]=l.Name}if(e.PartyMoved)at=e.PartyMoved.toward
  const t=e.FactSet?`${e.FactSet.key} = ${e.FactSet.value}`:e.LoreAdded?.text;if(t&&!got.some(o=>o.line==t))got.push({k,page:p.Number,at,place:names[at]??at,line:t,beat:p.Beat,input:p.Input})}return got}
let x=4181;const rnd=()=>(x=(x*1103515245+12345)%2147483648)/2147483648,take=(a,n)=>{const g=[];while(g.length<n&&a.length)g.push(a.splice(Math.floor(rnd()*a.length),1)[0]);return g}
const list=f=>fs.readFileSync(f,'utf8').trim().split(/\r?\n/).map(l=>l.trim())
const old=new Set(JSON.parse(fs.readFileSync(seen,'utf8')).map(o=>o.line)),fresh=list(freshList),not=new Set([...fresh,...list(study)])
const random=take(fresh.flatMap(lines).filter(o=>!old.has(o.line)),150),used=new Set([...old,...random.map(o=>o.line)])
const words=/\b(dead|died|dies|killed|slain|corpse|wound\w*|injur\w*|maimed|scar\w*|promise\w*|swor[en]|vow\w*|owes?|owed|debt\w*|agreed|oath)\b/i
const rich=[]
for(const r of fs.readdirSync(R).sort()){if(!/^2026/.test(r)||/395/.test(r)||!fs.existsSync(`${R}/${r}/pages.jsonl`))continue
 for(const k of new Set(read(r).map(x=>`${r} ${x.Scenario} ${x.Seed}`))){if(not.has(k)||!/ (compass|bell|greyhollow)/.test(k))continue
  const hit=lines(k).filter(o=>words.test(o.line)&&!used.has(o.line));if(hit.length){const one=take(hit,1)[0];if(!rich.some(q=>q.line==one.line))rich.push(one)}}delete cache[r]}
console.log('stories with such a line',rich.length)
const all=[...random.map(o=>({...o,why:'random'})),...take(rich,50).map(o=>({...o,why:'words'}))];const mixed=take(all,all.length)
fs.writeFileSync(`${out}/key.json`,JSON.stringify(mixed,null,1))
fs.writeFileSync(`${out}/items.md`,mixed.map((o,i)=>`## ${i+1}\nPlace: ${o.place}\nThe player wrote: ${o.input}\nWhat happened: ${o.beat}\nTHE LINE: ${o.line}\n`).join('\n'))
console.log(mixed.length)
