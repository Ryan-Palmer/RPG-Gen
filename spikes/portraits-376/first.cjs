// A look back, not a mark (docs/design/portraits.md section 2d): does the arm win whose first portrait is the person the shot line names first? Needs the two drawn runs in evals/runs. Run from the repo root.
const fs=require('fs');const R='I:/Repos/RPGGen/evals/runs/',S='spikes/portraits-376/';
const rows=f=>fs.readFileSync(f,'utf8').trim().split('\n').map(JSON.parse);
for(const [kf,mf,h,n,fields] of [['check-key.json','check.jsonl','20261224-084111-378-check-head','20261224-084403-378-check-new',['moment','actor']],['key.json','pages.jsonl','20261224-073934-376-head-pages','20261224-074733-376-x0-pages',['moment']]]){
 const k=JSON.parse(fs.readFileSync(S+kf)),m=rows(S+mf),d={head:rows(R+h+'/drawn.jsonl'),new:rows(R+n+'/drawn.jsonl')};const t={};
 for(const r of k){const at=a=>d[a].find(x=>x.Scenario===r.Scenario&&x.Page===r.Page);const p=at('head').Prompt.split(/Mood:/)[0].toLowerCase();
  const heads=at('head').Cast,news=at('new').Cast;const pos=heads.map(c=>[p.indexOf(c.split('-').pop()),c]).filter(x=>x[0]>=0).sort((a,b)=>a[0]-b[0]);const first=pos[0]?.[1];
  const v=a=>m.filter(x=>x.Id===r.Id&&x.Picture===(r.One===a?1:2)).reduce((s,x)=>s+fields.reduce((q,f)=>q+x[f],0),0);
  if(heads.join()===news.join()||!first)continue;const lead=heads[0]===first?'head':news[0]===first?'new':'neither';const g=v('new')-v('head');
  if(kf==='check-key.json'&&g)console.log(r.Id,r.Scenario,r.Page,'first named',first,'| leads in',lead,'| gap',g,'|',p.slice(0,130));
  const o=lead==='neither'?'neither':g===0?'tie':(g>0)===(lead==='head')?'named-first wins':'named-first loses';t[o]=(t[o]??0)+1}
 console.log(kf,t)}
