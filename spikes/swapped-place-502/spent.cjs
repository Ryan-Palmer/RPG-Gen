// #502 step 1, offline: the moves on #484's two runs (spent lines) that the check would ask about, as cases; then one packet for the blind readers.
// Needs places.json (places.fsx) in the out folder. node spent.cjs <run1 folder> <run2 folder> <runs folder> <cases.json> <out folder>
const fs=require('fs'),c=require('crypto');const [,,R1,R2,runs,fresh,out]=process.argv;
const small=new Set('the and for our his her their its this that some any with from into onto over off out there here both together old great black'.split(' '));
const words=s=>new Set(s.toLowerCase().replace(/['’]/g,'').split(/[^a-z0-9]+/).filter(w=>w.length>2&&!small.has(w)).map(w=>w.replace(/s+$/,'')));
const shares=(x,y)=>{const t=words(y);return [...words(x)].some(w=>t.has(w))};
const src=fs.readFileSync('src/RPGGen.Engine/Samples.fs','utf8');const near=n=>{const m=src.match(new RegExp(`"${n}"\\s*\\r?\\n\\s*"([^"]+)"`));return m&&m[1]};
const places=JSON.parse(fs.readFileSync(`${out}/places.json`,'utf8'));const cache=new Map(),story=t=>{const k=t.Run+t.Story;if(!cache.has(k)){const i=t.Story.lastIndexOf('/');cache.set(k,fs.readFileSync(`${runs}/${t.Run}/pages.jsonl`,'utf8').trim().split('\n').map(l=>JSON.parse(l)).filter(o=>o.Scenario===t.Story.slice(0,i)&&String(o.Seed)===t.Story.slice(i+1)&&o.Page.Number<t.Page).map(o=>o.Page))}return cache.get(k)};
const seen=new Set(),rows=[];let none=0;
for(const [R,name] of [[R1,'run1'],[R2,'run2']])for(const arm of ['head','new'])fs.readFileSync(`${R}/${arm}.jsonl`,'utf8').trim().split('\n').map(JSON.parse).forEach((r,i)=>{if(!r.Page||r.To===r.From||shares(r.Turn.Input,r.To))return;const k=r.Turn.Input+'|'+r.To;if(seen.has(k))return;seen.add(k);
 const text=n=>{let d;for(const p of [...story(r.Turn),r.Page])for(const e of p.Events)if(e.LocationCreated?.Name===n)d=e.LocationCreated.Description;return d??places[`${r.Turn.Run}|${r.Turn.Story}|${r.Turn.Page}|${n}`]??near(n)};
 if(!text(r.To))none++;rows.push({Id:c.createHash('md5').update(`502 ${name}${arm}${i}`).digest('hex').slice(0,6),Run:name+'-'+arm,Story:r.Turn.Story,Page:r.Turn.Page,Input:r.Turn.Input,Here:r.From,HereIs:text(r.From)??'',There:r.To,ThereIs:text(r.To)??'',Known:(r.Had??[]).includes(r.To),Narration:r.Page.Narration})});
fs.writeFileSync(`${out}/spent.json`,JSON.stringify(rows));const all=[...JSON.parse(fs.readFileSync(fresh,'utf8')),...rows].sort((a,b)=>a.Id<b.Id?-1:1);
if(new Set(all.map(x=>x.Id)).size!==all.length)throw 'two ids alike';
fs.mkdirSync(`${out}/blind`,{recursive:true});fs.writeFileSync(`${out}/blind/packet.md`,all.map(x=>`## ${x.Id}\nThe party was at: ${x.Here}. ${x.HereIs}\nThe player wrote: ${x.Input}\nPLACE: ${x.There}. ${x.ThereIs}\nThe page: ${x.Narration}\n`).join('\n'));
console.log('spent',rows.length,'without a description',none,'packet',all.length,Math.round(fs.statSync(`${out}/blind/packet.md`).size/1024)+' KB');
