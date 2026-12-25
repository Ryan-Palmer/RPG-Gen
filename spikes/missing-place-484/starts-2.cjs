// The saved starts of the second run (#484, section 8): one start for each line, never a page that the first run used, and never
// a story that already has the named place. node starts-2.cjs <pages.json> <lines-2.json> <turns.json of run 1> <turns-2.json>
const fs=require('fs'),crypto=require('crypto');const [,,pages,linesFile,first,out]=process.argv;
const rows=JSON.parse(fs.readFileSync(pages,'utf8'));const key=r=>[r.Run,r.Story,r.Page].join('|');
const used=new Set(JSON.parse(fs.readFileSync(first,'utf8')).map(key)),stories=new Set();
const start={bell:"Saint Orla's Steps",compass:'Cliff Foot',greyhollow:'The Broken Gate'};
const told={'customs house':/customs/i,'fish market':/market/i,chapel:/chapel/i,'cave mouth':/cave|ledge/i,'ferry landing':/ferry|landing/i,'pine woods':/pine|wood/i,'stair down':/stair|descent/i};
const small=new Set(['the','a','an','of','old','and','in','at','to']);
const has=(place,name)=>told[place]?told[place].test(name):place.toLowerCase().split(/[^a-z]+/).filter(w=>w&&!small.has(w)).some(w=>name.toLowerCase().split(/[^a-z]+/).includes(w));
const kept=new Map(),isRun=r=>{if(!kept.has(r))kept.set(r,fs.existsSync(`I:/Repos/RPGGen/evals/runs/${r}/pages.jsonl`));return kept.get(r)};
const turns=JSON.parse(fs.readFileSync(linesFile,'utf8')).lines.map((l,i)=>{
 const pool=rows.filter(r=>r.Run.slice(0,8)>='20261223'&&r.Here===start[l.opening]&&r.Places.length>=1&&r.Places.length<=2&&!r.Places.some(p=>has(l.place,p))&&!used.has(key(r))&&!stories.has(r.Run+r.Story)&&isRun(r.Run))
  .map(r=>({r,h:crypto.createHash('md5').update(`484-2 ${i} ${key(r)}`).digest('hex')})).sort((a,b)=>a.h<b.h?-1:1);
 if(!pool.length)throw 'no start for '+i+' '+l.place;const {r}=pool[0];stories.add(r.Run+r.Story);
 return {Line:i,Kind:l.kind,Opening:l.opening,Place:l.place,Input:l.line,Run:r.Run,Story:r.Story,Page:r.Page}});
fs.writeFileSync(out,JSON.stringify(turns,null,1));console.log(turns.length,'turns,',stories.size,'stories');
