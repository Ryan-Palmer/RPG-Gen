// Counts the state's moves in player-bot stories of runs before 21 December, which nobody has labelled. Prints no text.
const fs=require('fs');const R='I:/Repos/RPGGen/evals/runs/';let tot=0,st=0;const byDay={};const lines=new Set();
for(const x of fs.readdirSync(R).sort()){if(x>='20261221')continue;const f=R+x+'/pages.jsonl';if(!fs.existsSync(f))continue;
 const S={};for(const l of fs.readFileSync(f,'utf8').split('\n')){if(!l.trim())continue;const r=JSON.parse(l);if(/-(long|chaotic|cooperative|adversarial)$/.test(r.Scenario??''))(S[r.Scenario+'/'+r.Seed]??=[]).push(r.Page??r)}
 for(const [k,p] of Object.entries(S)){st++;const by=p.filter(q=>JSON.stringify(q.Events??[]).includes('"PartyMoved"')&&q.Number>0);for(const q of by){const n=p.find(z=>z.Number===q.Number+1);const key=q.Input+(q.Beat??'');if(n&&!lines.has(key)){lines.add(key);tot++;const d=x.slice(0,8);byDay[d]=(byDay[d]??0)+1}}}}
console.log('stories',st,'moves with a next page',tot,byDay);
