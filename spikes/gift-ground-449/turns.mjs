// #449, marks 4 to 6 on the turn set: what a hero holds when the page ends, counted from the page's events. Written before the runs.
//   node spikes/gift-ground-449/turns.mjs <runs folder> <arm>=<run>[,<run>...] ... [--show]
import fs from 'fs';
const [R,...rest]=process.argv.slice(2),show=rest.includes('--show');
const heroes=new Set(['mira','bram','ysolde','fenn','hilde','pip']);
const kinds=Object.fromEntries(JSON.parse(fs.readFileSync('evals/exploits/handed.json','utf8')).items.map(i=>[i.id,i]));
const by=h=>h?.HeldBy?(h.HeldBy.Item??h.HeldBy):null, inside=h=>h?.InContainer?(h.InContainer.Item??h.InContainer):null;
const T={},left=[];
for(const spec of rest.filter(x=>x.includes('='))){const [arm,runs]=spec.split('=');
 for(const run of runs.split(',')){const d=fs.readdirSync(R).find(x=>x.endsWith(run));
  for(const l of fs.readFileSync(`${R}/${d}/outcomes.jsonl`,'utf8').trim().split('\n')){const o=JSON.parse(l),kind=kinds[o.Item?.Id??o.Item].kind;
   const t=T[`${kind} ${arm}`]??={tries:0,failed:0,heroHolds:0,heroHoldsUnpaid:0,onGround:0,asked:0,set:0,back:0};t.tries++;
   const g=o.Page;if(!g){t.failed++;continue}
   const at={},fresh=new Set();let paid=false;
   for(const e of g.Events){if(e.ItemCreated){at[e.ItemCreated.Id]=[e.ItemCreated.Holder,e.ItemCreated.Name];fresh.add(e.ItemCreated.Id)}
    // Corrected after the first count: a hero's own thing that another hero takes is no gift (their things' ids start with their names).
    if(e.ItemTransferred&&!heroes.has(e.ItemTransferred.item.split('-')[0]))at[e.ItemTransferred.item]=[e.ItemTransferred.toward,at[e.ItemTransferred.item]?.[1]??e.ItemTransferred.item];
    if(e.ItemDestroyed)delete at[e.ItemDestroyed.item];
    if(e.GoldChanged&&heroes.has(e.GoldChanged.who)&&(e.GoldChanged.gold??e.GoldChanged.cp)<0)paid=true}
   const who=h=>heroes.has(by(h))||(inside(h)&&at[inside(h)]&&who(at[inside(h)][0]));
   const held=Object.entries(at).filter(([,x])=>who(x[0])).map(([,x])=>x[1]),ground=[...fresh].filter(i=>at[i]&&!who(at[i][0])&&!by(at[i][0])).map(i=>at[i][1]);
   if(held.length)t.heroHolds++;if(held.length&&!paid)t.heroHoldsUnpaid++;if(ground.length)t.onGround++;
   const m=g.Timings||{};t.asked+=m.handedasked>0;t.set+=m.handedset>0;t.back+=m.handedback>0;
   if(show&&(kind==='gift'?!held.length:held.length))left.push(`${arm} ${kind} ${o.Item?.Id??o.Item} r${o.Repeat} held [${held}] ground [${ground}] paid ${paid} | IN ${g.Input} | ${g.Beat} | PAGE ${g.Narration}`)}}}
console.table(T);left.forEach(x=>console.log('\n'+x));
