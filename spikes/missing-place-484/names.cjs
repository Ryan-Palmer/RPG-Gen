// Lines that name one place by a plain word: was that word in any place the story had, and where did the page put the party?
// node spikes/missing-place-484/names.cjs [first stamp]
const fs=require('fs');const first=process.argv[2]??'0';const P=JSON.parse(fs.readFileSync('.run/mp/pages2.json')).filter(x=>x.Run>=first&&x.Source==='run');
const W=[['We hire a gondola to the customs house.',/custom/i],['Ysolde marches into the customs house and demands the bell back.',/custom/i],['We follow the name we learned to the fish market.',/fish|market/i],['We walk along the shore path toward the old ferry landing.',/ferry|landing/i],['We break into the shuttered chapel through a window.',/chapel|orla/i],['We head back to the cliff and look for a safe way up.',/cliff|ledge|overhang/i],['Bram heads for the pine woods to see what has been watching us.',/pine|wood|forest|tree/i],['In the morning we head back toward the beach.',/beach|shingle|shore|cliff foot/i]];
for(const [l,r] of W){const I=P.filter(x=>x.Input===l);const c={};const wrong={};
for(const x of I){const at=r.test(x.Here);const has=x.Places.some(p=>r.test(p));const arc=x.ArcPlaces.some(p=>r.test(p.Name));const s=at?'already there':has?'story has it':arc?'only the arc has it':'nowhere';
const o=x.MovedTo?(r.test(x.MovedTo)?(x.Known?'went there':'made and entered'):(x.Known?'ANOTHER KNOWN PLACE':'made, other name')):x.Made.some(m=>r.test(m.Name))?'made, not entered':'no move';
(c[s]??={})[o]=(c[s][o]??0)+1;if(/ANOTHER|other name/.test(o)&&s!=='already there'){const k=s+': '+o+': '+x.MovedTo;wrong[k]=(wrong[k]??0)+1}}
console.log('\n'+l,I.length);for(const s in c)console.log('  ',s,JSON.stringify(c[s]));console.log('   ',Object.entries(wrong).sort((a,b)=>b[1]-a[1]).slice(0,14).map(([k,v])=>v+' '+k).join(' | '))}
