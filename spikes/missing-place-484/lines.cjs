// The player's lines for the first reader: every scripted and played line, and 900 bot lines by a fixed shuffle.
const fs=require('fs');const p=JSON.parse(fs.readFileSync('.run/mp/pages2.json'));
const h=s=>{let x=2166136261;for(const c of s){x^=c.codePointAt(0);x=Math.imul(x,16777619)>>>0}return x};
const of=w=>[...new Set(p.filter(x=>x.Who===w).map(x=>x.Input))].sort((a,b)=>h(a+'484')-h(b+'484'));
const l=[...of('script').map(t=>['script',t]),...of('played').map(t=>['played',t]),...of('bot').slice(0,900).map(t=>['bot',t])];
fs.writeFileSync('.run/mp/lines.json',JSON.stringify(l));const q=Math.ceil(l.length/2);
[0,1].forEach(i=>fs.writeFileSync(`.run/mp/lines-${i+1}.md`,l.slice(i*q,(i+1)*q).map(([,t],k)=>`${i*q+k}\t${t.replace(/\s+/g,' ')}`).join('\n')));console.log(l.length,q);
