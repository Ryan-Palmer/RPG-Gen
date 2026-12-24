// #418. Paths are those of the working copy it ran in; the labels it led to are in labels.json.
import fs from 'fs'
const D='I:/Repos/RPGGen/.claude/worktrees/facts-394-f37a92/',W=D+'.run/lasting-418/',J=f=>JSON.parse(fs.readFileSync(f,'utf8'))
const K=J(W+'key.json'),A=J(W+'answers-A.json'),B=J(W+'answers-B.json'),cache={},tune=J(D+'evals/facts/tune.json')
const load=k=>{const [r,s,m]=k.split(' ');cache[r]??=fs.readFileSync('I:/Repos/RPGGen/evals/runs/'+r+'/pages.jsonl','utf8').split('\n').filter(l=>l.trim()).map(l=>JSON.parse(l)).filter(x=>x.Page);return cache[r].filter(x=>x.Scenario==s&&x.Seed==m).map(x=>x.Page).sort((a,b)=>a.Number-b.Number)}
for(const cap of [999,16,8,4]){let all=0,kept=0,stale=0,staleKept=0,stalelines=0
 K.forEach((o,i)=>{const now=A[i+1].kind=='now'&&B[i+1].kind=='now',P=load(o.k),last=P.at(-1).Number
  const mv=P.find(p=>p.Number>o.page&&p.Events.some(e=>e.PartyMoved&&e.PartyMoved.toward!=o.at))?.Number??1e9
  const key=o.line.split(' = ')[0];const rep=P.find(p=>p.Number>o.page&&p.Events.some(e=>e.FactSet&&o.line.startsWith(e.FactSet.key+' = ')))?.Number??1e9
  const l=tune.find(s=>s.Story==o.story)?.Lines.find(l=>(l.Fact?`${l.Fact} = ${l.Text}`:l.Text)==o.line&&l.Told==o.page)
  for(let q=o.page+1;q<=last&&q<=rep;q++){const shown=!now||(q<=mv&&q<=o.page+cap);if(q>=31){all+=o.line.length;kept+=shown?o.line.length:0}
   if(l?.Scored&&l.EndedBy!=null&&q>l.EndedBy){stale++;staleKept+=shown}}})
 console.log(cap==999?'on leaving only':`on leaving or after ${cap} pages`,'| late-page record shorter by',(100*(1-kept/all)).toFixed(0)+'%','| page-showings of an ended line',stale,'->',staleKept)}
