// #418. Paths are those of the working copy it ran in; the labels it led to are in labels.json.
import fs from 'fs'
const D='I:/Repos/RPGGen/.claude/worktrees/facts-394-f37a92/',W=D+'.run/lasting-418/',J=f=>JSON.parse(fs.readFileSync(f,'utf8'))
const K=J(W+'key.json'),A=J(W+'answers-A.json'),B=J(W+'answers-B.json'),cache={}
let ag=0,both=0,na=0,nb=0,sureN=0,sureAg=0;const dis=[]
K.forEach((o,i)=>{const a=A[i+1],b=B[i+1];na+=a.kind=='now';nb+=b.kind=='now';if(a.kind==b.kind){ag++;both+=a.kind=='now'}else dis.push([i+1,a.kind,b.kind,a.sure,b.sure,o.line]);if(a.sure&&b.sure){sureN++;sureAg+=a.kind==b.kind}})
const n=150,po=ag/n,pe=(na/n)*(nb/n)+(1-na/n)*(1-nb/n)
console.log('agree',ag,po.toFixed(3),'kappa',((po-pe)/(1-pe)).toFixed(2),'both now',both,(both/n).toFixed(2),'both sure',sureN,'agree',sureAg)
dis.forEach(d=>console.log(d.join(' | ').slice(0,230)))
const load=k=>{const [r,s,m]=k.split(' ');cache[r]??=fs.readFileSync('I:/Repos/RPGGen/evals/runs/'+r+'/pages.jsonl','utf8').split('\n').filter(l=>l.trim()).map(l=>JSON.parse(l)).filter(x=>x.Page);return cache[r].filter(x=>x.Scenario==s&&x.Seed==m).map(x=>x.Page).sort((a,b)=>a.Number-b.Number)}
const tune=J(D+'evals/facts/tune.json');const c={};let all=0,hid=0
K.forEach((o,i)=>{const now=A[i+1].kind=='now'&&B[i+1].kind=='now';const P=load(o.k);const mv=P.find(p=>p.Number>o.page&&p.Events.some(e=>e.PartyMoved&&e.PartyMoved.toward!=o.at))?.Number
 const last=P.at(-1).Number;for(let q=31;q<=last;q++)if(q>o.page){all+=o.line.length;if(now&&mv&&q>=mv)hid+=o.line.length}
 const s=tune.find(s=>s.Story==o.story);if(!s)return;const l=s.Lines.find(l=>(l.Fact?`${l.Fact} = ${l.Text}`:l.Text)==o.line&&l.Told==o.page);if(!l?.Scored)return
 const st=l.EndedFrom!=null?'ended':'never',r=!now?'stays':!mv?'now, never left':l.EndedFrom==null?'hidden':mv<l.EndedFrom?'hidden early':mv<=l.EndedBy+3?'hidden in time':'hidden late';c[st+': '+r]=(c[st+': '+r]??0)+1
 if(st=='never'&&r=='hidden')console.log('HIDDEN though never ended:',o.story,o.page,'left',mv,o.line)
 if(st=='ended'&&!now)console.log('ENDED though not now:',o.story,l.EndedFrom,o.line)})
console.log(c,'late-page tokens hidden (sampled lines, replacements ignored)',(100*hid/all).toFixed(0)+'%')
console.log('NOW by both, risky words:');K.forEach((o,i)=>{if(A[i+1].kind=='now'&&B[i+1].kind=='now'&&/dead|died|lost|wound|injur|promis|owe|broken|agreed/i.test(o.line))console.log(' ',o.line)})
