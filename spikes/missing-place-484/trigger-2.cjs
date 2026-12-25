// #502, offline, no model. node trigger-2.cjs <pages.json> <run2 folder> <runs folder>
// A: which named places could code have found in the state before the page (name, or name and description)?
// B: the trigger "the party is moved to a place whose name shares no word with the player's line": swaps caught, right pages asked, saved pages asked.
const fs=require('fs'),c=require('crypto');const [,,harvest,R,runs]=process.argv;
const small=new Set('the and for our his her their its this that some any with from into onto over off out there here both together old great black'.split(' '));
const stem=w=>w.replace(/(?:ies|es|s)$/,'');const toks=s=>(s??'').toLowerCase().replace(/['’]s?\b/g,'').split(/[^a-z]+/).filter(w=>w.length>2&&!small.has(w)).map(stem);
const shares=(x,y)=>{const t=new Set(toks(y));return toks(x).some(w=>t.has(w))};
const T=f=>new Map(fs.readFileSync(`${R}/${f}`,'utf8').trim().split(/\r?\n/).map(l=>{const [i,a]=l.split('\t');return[i,a]}));const [a,b,d]=['r1.tsv','r2.tsv','r3.tsv'].map(T);
const described=t=>{const [sc,seed]=[t.Story.slice(0,t.Story.lastIndexOf('/')),t.Story.slice(t.Story.lastIndexOf('/')+1)];const m=new Map();
 for(const l of fs.readFileSync(`${runs}/${t.Run}/pages.jsonl`,'utf8').trim().split('\n')){const o=JSON.parse(l);if(o.Scenario!==sc||String(o.Seed)!==seed||o.Page.Number>=t.Page)continue;for(const e of o.Page.Events){if(e.LocationCreated)m.set(e.LocationCreated.Name,e.LocationCreated.Description)}}return m};
const cell={},misses=[],right=[],found=[];for(const arm of ['head','new'])fs.readFileSync(`${R}/${arm}.jsonl`,'utf8').trim().split('\n').map(JSON.parse).forEach((r,i)=>{const id=c.createHash('md5').update(arm+i+'484-2').digest('hex').slice(0,6),label=a.get(id)===b.get(id)?a.get(id):d.get(id);
 const k=`${arm} ${r.Turn.Kind}`;cell[k]??={n:0,byName:0,byText:0,moved:0,asked:0,swap:0,swapAsked:0};const m=cell[k];m.n++;const others=(r.Had??[]).filter(p=>p!==r.From);const texts=described(r.Turn);
 const nm=others.filter(p=>shares(r.Turn.Place,p)),tx=others.filter(p=>shares(r.Turn.Place,p+' '+(texts.get(p)??'')));m.byName+=nm.length>0;m.byText+=tx.length>0;if(tx.length&&r.Turn.Kind!=='told')found.push(`${arm} ${i} ${r.Turn.Place} ~ ${tx.map(p=>p+': '+(texts.get(p)??'').slice(0,110)).join(' ; ')}`);
 const moved=r.To!==r.From,ask=moved&&!shares(r.Turn.Input,r.To);m.moved+=moved;m.asked+=ask;if(label==='ELSEWHERE'){m.swap++;m.swapAsked+=ask;if(!ask)misses.push(`${arm} ${i} ${r.Turn.Input} -> ${r.To}`)}else if(ask)right.push(`${arm} ${i} ${label} ${r.Turn.Input} -> ${r.To}`)});
console.table(cell);console.log('places not told that the state may have:\n'+found.join('\n'));console.log('\nswaps not asked:\n'+misses.join('\n'));console.log('\nasked, page not a swap:',right.length+'\n'+right.join('\n'));
const all=JSON.parse(fs.readFileSync(harvest,'utf8')).filter(r=>r.Source==='played'||r.Run.slice(0,8)>='20261223'),mv=all.filter(r=>r.MovedTo),q=mv.filter(r=>!shares(r.Input,r.MovedTo));
console.log('\nsaved pages',all.length,'moved',mv.length,'asked',q.length,'known',q.filter(r=>r.Known).length,'new',q.filter(r=>!r.Known).length,'different lines',new Set(q.map(r=>r.Input)).size);
if(process.argv[5]){const by=new Map();for(const r of q.filter(r=>r.Source==='run'))by.set(r.Input,[...(by.get(r.Input)??[]),r.MovedTo]);for(const [k,v] of [...by].sort((x,y)=>y[1].length-x[1].length)){const n={};v.forEach(x=>n[x]=(n[x]??0)+1);console.log(v.length,'|',k.slice(0,150),'|',Object.entries(n).sort((x,y)=>y[1]-x[1]).slice(0,5).map(([a,b])=>a+' '+b).join('; '))}
 console.log('played stories among the asked',q.filter(r=>r.Source==='played').length)}
