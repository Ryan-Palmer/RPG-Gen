// #418. Paths are those of the working copy it ran in; the labels it led to are in labels.json.
import fs from 'fs'
const R='I:/Repos/RPGGen/evals/runs/',D='I:/Repos/RPGGen/.claude/worktrees/facts-394-f37a92/',cache={}
const load=k=>{const [r,s,n]=k.split(' ');cache[r]??=fs.readFileSync(R+r+'/pages.jsonl','utf8').split('\n').filter(l=>l.trim()).map(l=>JSON.parse(l)).filter(x=>x.Page);return cache[r].filter(x=>x.Scenario==s&&x.Seed==n).map(x=>x.Page).sort((a,b)=>a.Number-b.Number)}
const lines=(story,k)=>{const out=[];let at;const names={};for(const p of load(k))for(const e of p.Events){if(e.StoryBegan)at=e.StoryBegan.start;if(e.LocationCreated){const l=e.LocationCreated.location??e.LocationCreated;names[l.Id]=l.Name}if(e.PartyMoved)at=e.PartyMoved.toward
 const t=e.FactSet?`${e.FactSet.key} = ${e.FactSet.value}`:e.LoreAdded?.text;if(t&&!out.some(o=>o.line==t))out.push({story,k,page:p.Number,at,place:names[at]??at,line:t,beat:p.Beat,input:p.Input})}return out}
let x=418;const rnd=()=>(x=(x*1103515245+12345)%2147483648)/2147483648
const tune=JSON.parse(fs.readFileSync(D+'evals/facts/tune.json','utf8')).flatMap(s=>lines(s.Story,`${s.Run} ${s.Scenario} ${s.Seed}`))
const fresh=fs.readFileSync(D+'.run/chronicle-395/spikes/chronicle-395/fresh.txt','utf8').trim().split(/\r?\n/).flatMap((k,i)=>lines('F'+String(i+1).padStart(2,'0'),k))
const pick=[];while(pick.length<150-tune.length)pick.push(fresh.splice(Math.floor(rnd()*fresh.length),1)[0])
const all=[...tune,...pick];for(let i=all.length-1;i>0;i--){const j=Math.floor(rnd()*(i+1));[all[i],all[j]]=[all[j],all[i]]}
fs.writeFileSync(D+'.run/lasting-418/key.json',JSON.stringify(all,null,1))
fs.writeFileSync(D+'.run/lasting-418/items.md',all.map((o,i)=>`## ${i+1}\nPlace: ${o.place}\nThe player wrote: ${o.input}\nWhat happened: ${o.beat}\nTHE LINE: ${o.line}\n`).join('\n'))
console.log(all.length,'tune',tune.length)
