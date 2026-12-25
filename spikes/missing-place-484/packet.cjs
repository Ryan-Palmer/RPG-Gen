// Cases for two blind readers: pages since 23 December where a script names a place the state does not have, and every bot line
// the first reader marked. The arc's places and the state's own move are left out, so they do not lead the reader.
const fs=require('fs');const P=JSON.parse(fs.readFileSync('.run/mp/pages2.json'));const L=JSON.parse(fs.readFileSync('.run/mp/lines.json'));
const at=new Map(P.map(x=>[x.Run+x.Story+x.Page,x]));const h=s=>{let x=2166136261;for(const c of s){x^=c.codePointAt(0);x=Math.imul(x,16777619)>>>0}return x};
const W=[['We hire a gondola to the customs house.',/custom/i,'the customs house'],['Ysolde marches into the customs house and demands the bell back.',/custom/i,'the customs house'],['We follow the name we learned to the fish market.',/fish|market/i,'the fish market'],['We walk along the shore path toward the old ferry landing.',/ferry|landing/i,'the old ferry landing'],['Bram heads for the pine woods to see what has been watching us.',/pine|wood|forest|tree/i,'the pine woods']];
const C=[];for(const [l,r,place] of W){const I=P.filter(x=>x.Run>='20261223'&&x.Input===l&&!r.test(x.Here)&&!x.Places.some(p=>r.test(p)));const g={};
I.forEach(x=>{const o=x.MovedTo?(r.test(x.MovedTo)?'made':'other'):'none';(g[o]??=[]).push(x)});
for(const o in g)g[o].sort((a,b)=>h(a.Run+a.Story)-h(b.Run+b.Story)).slice(0,o==='other'?99:9).forEach(x=>C.push({kind:'script',place,o,x}))}
for(const i of [1,2])for(const l of fs.readFileSync(`.run/mp/r/dest-${i}.tsv`,'utf8').trim().split(/\r?\n/)){const [n,place]=l.split('\t');const [who,t]=L[+n];if(who!=='bot'||/^We go (back )?to /.test(t))continue;const x=P.find(y=>y.Input===t&&y.Who==='bot');C.push({kind:'bot',place,o:x.MovedTo?(x.Known?'known':'new'):'none',x})}
C.sort((a,b)=>h(a.x.Beat+'q')-h(b.x.Beat+'q'));
fs.writeFileSync('spikes/missing-place-484/key.json',JSON.stringify(C.map((c,i)=>({case:i,kind:c.kind,place:c.place,outcome:c.o,movedTo:c.x.MovedTo??null,run:c.x.Run,story:c.x.Story,page:c.x.Page,arc:c.x.ArcPlaces.map(a=>a.Name)}))));
fs.writeFileSync('.run/mp/packet.md',C.map((c,i)=>{const x=c.x,b=at.get(x.Run+x.Story+(x.Page-1));return `## Case ${i}\nNAMED PLACE: ${c.place}\nTHE PARTY IS AT: ${x.Here}. ${x.HereIs}\nWAYS OUT: ${x.Exits.join('; ')||'none'}\nOTHER PLACES THE STORY HAS: ${x.Places.join('; ')||'none'}\nTHE PAGE BEFORE:\n${b?b.Narration:'(not kept)'}\n\nTHE PLAYER WROTE: ${x.Input}\nTHE PAGE:\n${x.Narration}\n`}).join('\n'));
console.log(C.length,fs.statSync('.run/mp/packet.md').size,C.reduce((a,c)=>(a[c.kind+' '+c.o]=(a[c.kind+' '+c.o]??0)+1,a),{}));
