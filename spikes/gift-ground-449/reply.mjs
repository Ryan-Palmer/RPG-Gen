// #449 on #379's pairs: new things made "here" beside a spoken reply, on both builds. Saved pages only, first answers kept.
//   node spikes/gift-ground-449/reply.mjs <runs folder> [show]
import fs from 'fs';
const R=process.argv[2],show=process.argv[3];
const quote=/ says: “([^”]*)”/;
const T={};
for(const d of fs.readdirSync(R).filter(x=>/^20261224-.*-379-.*(new|head)$/.test(x)).sort()){
 const arm=d.endsWith('new')?'new':'head',set=d.replace(/^\d+-\d+-379-/,'').replace(/-(new|head)$/,'');
 const kind=/^dev/.test(set)?'dev':/^scripted/.test(set)?'scripted':/^blind3/.test(set)?'blind3':'talk (blind, blind2)';
 for(const f of ['pages.jsonl','outcomes.jsonl']){const p=`${R}/${d}/${f}`;if(!fs.existsSync(p))continue;
  for(const l of fs.readFileSync(p,'utf8').split('\n')){let r;try{r=JSON.parse(l)}catch{continue}const g=r.Page;if(!g||!g.Number&&f==='pages.jsonl'||g.Round)continue;
   const t=T[kind+' '+arm]??={pages:0,reply:0,asked:0,here:0,replyHere:0,askedHere:0,eitherHere:0,hereMemberToo:0};t.pages++;
   const rej=(g.Rejected||[]).map(x=>JSON.stringify(x.Op));const ops=(g.Requested||[]).filter(o=>!rej.includes(JSON.stringify(o)));
   const here=ops.filter(o=>o.CreateItem&&o.CreateItem.Destination==='here').map(o=>o.CreateItem.Name);
   const reply=quote.test(g.Beat),asked=['askedthing','askeddeed','askedreward','askedowed','personasked'].some(k=>(g.Timings||{})[k]>0);
   if(reply)t.reply++;if(asked)t.asked++;if(here.length){t.here++;if(reply)t.replyHere++;if(asked)t.askedHere++;if(reply||asked)t.eitherHere++;
    if(show&&(reply||asked))console.log(`${kind} ${arm} ${r.Scenario||r.Item?.Id} p${g.Number} reply ${reply} asked ${asked} | ${here.join('; ')} | IN ${g.Input.slice(0,150)} | PLAN ${g.Beat}`)}}}}
console.table(T);
