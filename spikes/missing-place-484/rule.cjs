// #502, offline, no model: a rule in code. The player's own word for where they go is what stands after to/toward(s)/for/into (grammar, no list of
// places). When the party is moved to a place, or into a new one, that shares no word with it, the rule stops the move.
// node rule.cjs <pages.json> <run2 folder>      Prints counts; lines only of generated runs, never of played stories.
const fs=require('fs'),c=require('crypto');const [,,harvest,R]=process.argv;
const small=new Set('the a an of old and in at to our my his her their its this that some any nearest next closest way there here both us we together it them him place where'.split(' '));
const toks=s=>(s??'').toLowerCase().replace(/['’]s?\b/g,'').split(/[^a-z]+/).filter(w=>w.length>2&&!small.has(w));
const like=(x,y)=>x===y||(Math.min(x.length,y.length)>=4&&(x.startsWith(y.slice(0,Math.max(4,y.length-2)))||y.startsWith(x.slice(0,Math.max(4,x.length-2)))));
const dest=line=>{const found=[...line.matchAll(/\b(?:to|towards?|for|into|onto)\s+((?:the|a|an|our|that|this|some|any|its|his|her|their)\s+)?([^,.;:!?]+)/gi)].map(m=>m[2].split(/\b(?:and|then|to|for|with|while|where|when|before|after|so|but|because|if|as|keeping|hoping|in case|side)\b/i)[0].trim()).map(toks).filter(w=>w.length);return found};
const shares=(ws,text)=>{const t=toks(text);return ws.some(w=>t.some(x=>like(w,x)))};
const T=f=>new Map(fs.readFileSync(`${R}/${f}`,'utf8').trim().split(/\r?\n/).map(l=>{const [i,a]=l.split('\t');return[i,a]}));const [a,b,d]=['r1.tsv','r2.tsv','r3.tsv'].map(T);
const cell={},say=[];for(const arm of ['head','new'])fs.readFileSync(`${R}/${arm}.jsonl`,'utf8').trim().split('\n').map(JSON.parse).forEach((r,i)=>{const id=c.createHash('md5').update(arm+i+'484-2').digest('hex').slice(0,6),label=a.get(id)===b.get(id)?a.get(id):d.get(id);
 const D=dest(r.Turn.Input),known=(r.Had??[]).some(p=>D.some(w=>shares(w,p))),moved=r.To!==r.From,fire=moved&&D.length>0&&!D.some(w=>shares(w,r.To));
 const kind=r.Turn.Kind,k=`${arm} ${kind}`;cell[k]??={n:0,dest:0,known:0,moved:0,fire:0,swap:0,swapfire:0,swapstill:0};const m=cell[k];m.n++;m.dest+=D.length>0;m.known+=known;m.moved+=moved;m.fire+=fire;if(label==='ELSEWHERE'){m.swap++;m.swapfire+=fire;m.swapstill+=!moved}
 if(fire&&label!=='ELSEWHERE'||(!D.length))say.push([arm,i,label,D.length?'fires':'NO DEST',r.Turn.Input,'->',r.To].join(' | '))});
console.table(cell);console.log(say.join('\n'));
const rows=JSON.parse(fs.readFileSync(harvest,'utf8')).filter(r=>r.Source==='played'||r.Run.slice(0,8)>='20261223');const mv=rows.filter(r=>r.MovedTo);
const f=mv.filter(r=>{const D=dest(r.Input);return D.length&&!D.some(w=>shares(w,r.MovedTo)||r.Exits.some(e=>e.endsWith('-> '+r.MovedTo)&&shares(w,e)))});
console.log('\nsaved pages',rows.length,'moved',mv.length,'with a destination',mv.filter(r=>dest(r.Input).length).length,'rule fires',f.length,'(known place',f.filter(r=>r.Known).length+', new place',f.filter(r=>!r.Known).length+')','played stories among them',f.filter(r=>r.Source==='played').length);
const g=f.filter(r=>r.Source==='run'),lines=new Map();for(const r of g){const k=r.Input;lines.set(k,[...(lines.get(k)??[]),r])}
console.log(lines.size,'different lines');for(const [k,v] of [...lines].sort((x,y)=>y[1].length-x[1].length))console.log(v.length,'|',k.slice(0,190),'|',v[0].Known?'known':'new','|',[...new Set(v.map(r=>r.MovedTo))].slice(0,3).join('; '));
