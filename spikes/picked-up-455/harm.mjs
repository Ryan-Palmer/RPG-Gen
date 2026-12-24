// #455: over every thing left on the ground, each later page where the player names it: still there, in a hero's hands, or left behind; and copies made later.
// Writes harm.md: the pages to read, one for each distinct player's line.
//   node spikes/picked-up-455/harm.mjs <out folder>
import fs from 'fs';
const out=process.argv[2];
const all=fs.readFileSync(out+'/rows.jsonl','utf8').split('\n').filter(Boolean).map(JSON.parse).filter(r=>r.At==='here');
const seen=new Set(),rows=all.filter(r=>{const k=r.Name+r.Narration;return !seen.has(k)&&seen.add(k)});
const words=s=>s.toLowerCase().split(/[^a-z]+/).filter(w=>w.length>3);
// All the words of the name, so that "crate" alone is not "Oily Crate"; `Asked` (the app's own match) is the wide count.
const full=(text,name)=>{const t=words(text);return words(name).length>0&&words(name).every(w=>t.some(x=>x===w||x===w+'s'))};
const last=(text,name)=>{const w=words(name).at(-1);return !!w&&words(text).some(x=>x===w||x===w+'s')};
const before=(r,l)=>{const i=r.Later.indexOf(l);return i?r.Later[i-1].At:'here'};
const at=(r,l)=>before(r,l)==='hero'?'hero':before(r,l)==='here'?'still here':before(r,l)==='elsewhere'?'left behind':before(r,l);
const count={},cases=[];
for(const r of rows)for(const l of r.Later)if(l.Asked){const where=at(r,l);const c=count[where]??={pages:0,things:new Set(),noun:0,impossible:0,refused:0,copy:0,toHero:0};
 c.pages++;c.things.add(r);if(last(l.Input,r.Name))c.noun++;if(l.Impossible)c.impossible++;if(l.RefusedOp)c.refused++;if(l.MadeAgain.length)c.copy++;if(where!=='hero'&&l.At==='hero')c.toHero++;
 if(where==='left behind'&&last(l.Input,r.Name))cases.push([r,l])}
console.log('things',rows.length,'of',all.length,'| with later pages',rows.filter(r=>r.Later.length).length,'| left behind at the end',rows.filter(r=>r.Later.length&&r.Later.at(-1).At==='elsewhere').length,'| a hero gets it later',rows.filter(r=>r.Later.some(l=>l.At==='hero')).length);
console.table(Object.fromEntries(Object.entries(count).map(([k,c])=>[k,{...c,things:c.things.size}])));
const lines=new Set(),pick=cases.filter(([r,l])=>{const k=r.Name+l.Input;return !lines.has(k)&&lines.add(k)});
fs.writeFileSync(out+'/harm.json',JSON.stringify(pick));
fs.writeFileSync(out+'/harm.md',pick.map(([r,l],i)=>`## ${i+1} ${r.Name}\nFIRST PAGE: ${r.Narration}\n\nLATER, PLAYER: ${l.Input}\nLATER, PLAN: ${l.Beat}\nLATER, PAGE: ${l.Narration}\nimpossible ${l.Impossible}, copy ${l.MadeAgain}\n`).join('\n'));
console.log('left behind, named by its noun:',cases.length,'pages,',new Set(cases.map(c=>c[0])).size,'things; distinct lines',pick.length);
pick.forEach(([r,l],i)=>console.log(i+1,r.Name,'| p'+r.Page+'->'+l.Page,'|',l.Impossible?'IMP':'',l.MadeAgain.join(','),'|',l.Input.slice(0,210)));
