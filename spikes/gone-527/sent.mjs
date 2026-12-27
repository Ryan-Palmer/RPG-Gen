// #527: player's lines that tell somebody to go away, or let them go, with what the log did. No model; the words are a net, each hit is read.
import fs from "fs"; import readline from "readline";
const root=process.argv[2];
const net=/\b(go home|go away|leave us|sends? (him|her|them|the \w+|\w+) (away|home|off|back)|lets? (him|her|them|the [\w ]{2,20}) (go|leave)|tells? [\w' ]{2,30} to (go|leave|run|flee|return|head|get out|get away|get to safety|find safety)|(orders?|urges?|asks?|begs?|warns?|commands?|tell|bids?|persuades?|convinces?) [\w' ]{2,30} to (leave|go (home|away|back)|run|flee|return home|get (out|away))|dismiss\w*|farewell|says? goodbye|part ways|scares? [\w' ]{2,30} (off|away)|chases? [\w' ]{2,30} (off|away)|shoos?|begone|be gone|run home|get out of here|set\w* [\w ]{2,20} free|releases? (him|her|them|the \w+))\b/i;
const seen=new Set(); let lines=0; const hits=new Map();
for(const run of fs.readdirSync(root).filter(r=>/^2026122[2-5]/.test(r))){ const f=`${root}/${run}/pages.jsonl`; if(!fs.existsSync(f)) continue;
  for await(const l of readline.createInterface({input:fs.createReadStream(f)})){ if(!l.includes('"Page":{'))continue; let x;try{x=JSON.parse(l)}catch{continue}
    const p=x.Page; if(!p.Number||p.Round) continue; const k=p.Input+(p.Beat||""); if(seen.has(k)) continue; seen.add(k); lines++;
    if(!net.test(p.Input)) continue; const moved=(p.Events||[]).filter(e=>e.CharacterMoved).map(e=>e.CharacterMoved.who+">"+e.CharacterMoved.toward);
    if(!hits.has(p.Input)) hits.set(p.Input,[]); hits.get(p.Input).push({run,n:p.Number,moved,beat:p.Beat}); }}
console.log(lines,"pages;",hits.size,"different lines;",[...hits.values()].flat().length,"pages");
for(const [i,h] of hits) console.log(`\n* ${i.slice(0,260)}\n  x${h.length} moved:${h.filter(x=>x.moved.length).length} ${h[0].run}/${h[0].n} ${h[0].moved}\n  ${(h[0].beat||"").slice(0,420)}`);
