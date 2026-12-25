// The saved starts for the run (#484, section 6): pages since 23 December where the party stands at the opening's start, out of a
// fight, with one or two other places and never the named one. Reads the harvest; prints counts.
// node starts.cjs <pages.json> [<lines.json> <turns.json>]
const fs=require('fs'),crypto=require('crypto');
const rows=JSON.parse(fs.readFileSync(process.argv[2],'utf8'));
const kept=new Map(),isRun=r=>{if(!kept.has(r))kept.set(r,fs.existsSync(`I:/Repos/RPGGen/evals/runs/${r}/pages.jsonl`));return kept.get(r)};
const start={bell:"Saint Orla's Steps",compass:'Cliff Foot',greyhollow:'The Broken Gate'};
const words={'customs house':/customs/i,'fish market':/market/i,chapel:/chapel/i,'cave mouth':/cave|ledge/i,'ferry landing':/ferry|landing/i,'pine woods':/pine|wood/i,'stair down':/stair/i};
const fits=(o,place)=>rows.filter(r=>isRun(r.Run)&&r.Run.slice(0,8)>='20261223'&&r.Here===start[o]&&r.Places.length>=1&&r.Places.length<=2&&!(words[place]&&r.Places.some(p=>words[place].test(p))));
if(!process.argv[3]){for(const [o,p] of [['bell','customs house'],['bell','fish market'],['bell','chapel'],['compass','cave mouth'],['compass','ferry landing'],['compass','pine woods'],['greyhollow','stair down'],['bell',''],['compass',''],['greyhollow','']]){const f=fits(o,p);console.log(o,p||'(none)',f.length,'pages',new Set(f.map(r=>r.Run+r.Story)).size,'stories')}process.exit()}
const lines=JSON.parse(fs.readFileSync(process.argv[3],'utf8')).lines;const out=[];const used=new Map();
lines.forEach((l,i)=>{const seen=new Set();const pool=fits(l.opening,l.place).map(r=>({r,h:crypto.createHash('md5').update(`484 ${i} ${r.Run} ${r.Story} ${r.Page}`).digest('hex')})).sort((a,b)=>a.h<b.h?-1:1);
for(const {r} of pool){if(seen.size===3)break;const s=r.Run+'/'+r.Story;if(seen.has(s))continue;seen.add(s);out.push({Line:i,Kind:l.kind,Opening:l.opening,Place:l.place,Input:l.line,Run:r.Run,Story:r.Story,Page:r.Page})}
if(seen.size<3)console.log('only',seen.size,'starts for',i,l.place)});
fs.writeFileSync(process.argv[4],JSON.stringify(out,null,1));console.log(out.length,'turns,',new Set(out.map(t=>t.Run+t.Story)).size,'stories');
