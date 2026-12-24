// Moves of the state on pages played by the player-bot, which reads the page before it writes (stories "-long" and the soak
// ones). Packet for blind readers. node spikes/state-place-435/packet.cjs <moves.json> <out folder>
const fs=require('fs');const [mj,out]=process.argv.slice(2);const seen=new Set();
const l=JSON.parse(fs.readFileSync(mj)).filter(m=>(m.Step==='MoveParty'||m.Step==='Entered')&&/-(long|cooperative|adversarial|chaotic)\//.test(m.Story)&&m.NextNarration&&!seen.has(m.Input+m.Beat)&&seen.add(m.Input+m.Beat)).sort((a,b)=>a.Id<b.Id?-1:1);
fs.mkdirSync(out,{recursive:true});
fs.writeFileSync(out+'/key.json',JSON.stringify(l.map((m,i)=>({case:i,id:m.Id,run:m.Run,story:m.Story,page:m.Page,here:m.Here,movedTo:m.MovedTo,nextMovedTo:m.NextMovedTo??null,nextFight:!!m.NextFight}))));
fs.writeFileSync(out+'/packet.md',l.map((m,i)=>`## Case ${i}\nTHE PARTY WAS AT: ${m.Here}\nPLACE: ${m.MovedTo}\nTHE PLAYER WROTE: ${m.Input}\nPAGE A:\n${m.Narration}\n\nTHE PLAYER THEN WROTE: ${m.NextInput}\nPAGE B:\n${m.NextNarration}\n`).join('\n'));
console.log(l.length,'cases;',l.filter(m=>m.NextMovedTo).length,'moved on at once;',new Set(l.map(m=>m.Run+m.Story)).size,'stories;',fs.statSync(out+'/packet.md').size,'bytes');
