// The readers' places against the state's, page by page. node score.cjs <folder with A1 A2 B1 B2 .tsv and, if made, C.tsv> <state.json> [list]
const fs=require('fs');const [d,sj,list]=process.argv.slice(2);
const norm=s=>s.toLowerCase().replace(/[’]/g,"'").replace(/^the /,'').replace(/[.]$/,'').trim();
const read=f=>fs.existsSync(`${d}/${f}.tsv`)?fs.readFileSync(`${d}/${f}.tsv`,'utf8').trim().split(/\r?\n/).map(l=>l.split('\t').map(x=>x.trim())):[];
const table=(...fs)=>Object.fromEntries(fs.flatMap(read).map(c=>[c[0]+'/'+c[1],{h:[c[2],c[3]],jump:c[4]==='Y',note:c[5]||''}]));
const A=table('A1','A2'),B=table('B1','B2'),C=table('C');
const kind=x=>x.startsWith('AT ')?'AT '+norm(x.slice(3)):x.startsWith('WAY')?'WAY':x.startsWith('ELSE')?'ELSE':'?';
const S=JSON.parse(fs.readFileSync(sj,'utf8')),rows=[];let same=0,hs=0,open=[];
for(const s of S){const k=s.Story+'/'+s.Page,a=A[k],b=B[k];if(!a||!b){console.log('missing',k);continue}
 const h=[0,1].map(i=>{const x=kind(a.h[i]),y=kind(b.h[i]);hs++;if(x===y){same++;return x}const c=C[k]&&kind(C[k].h[i]);if(c)return c;open.push(k+' h'+(i+1)+' | '+a.h[i]+' | '+b.h[i]+' | state '+s.At+' | '+a.note+' | '+b.note);return null});
 const at='AT '+norm(s.At);let kd;
 if(h.includes(null))kd='readers differ';else if(h.includes('?'))kd='unclear';else if(h[0]!==h[1])kd='split';else if(h[0]===at)kd='right';else if(h[0]==='WAY')kd='on the way';else if(h[0]==='ELSE')kd='a place the state lacks';else kd='another known place';
 const oneRight=h.includes(at);
 rows.push({k,story:s.Story,page:s.Page,at:s.At,h,kd,oneRight,moved:s.Moved,fight:s.Fight,refused:s.Refused.length,jump:a.jump&&b.jump,jumpAny:a.jump||b.jump,n:[a.note,b.note]})}
const count=(l,f)=>{const c={};l.forEach(x=>{const v=f(x);c[v]=(c[v]??0)+1});return Object.entries(c).sort((x,y)=>y[1]-x[1]).map(([v,n])=>v+' '+n).join(', ')};
console.log('pages',rows.length,'| readers agree on',same,'of',hs,'hero ends');
console.log('all:',count(rows,r=>r.kd));console.log('state moved them on this page:',count(rows.filter(r=>r.moved),r=>r.kd));console.log('state did not:',count(rows.filter(r=>!r.moved),r=>r.kd));
console.log('of split, one hero at the state place:',rows.filter(r=>r.kd==='split'&&r.oneRight).length);
const bad=r=>!['right','readers differ','unclear'].includes(r.kd);
console.log('by story, wrong pages:',count(rows.filter(bad),r=>r.story));
// Spells: consecutive wrong pages of one story.
const spells=[];for(const st of new Set(rows.map(r=>r.story))){let cur=null;for(const r of rows.filter(r=>r.story===st)){if(bad(r)){if(!cur){cur={st,from:r.page,kinds:[],moved:r.moved};spells.push(cur)}cur.kinds.push(r.kd)}else if(cur){cur.end=r;cur=null}}}
for(const s of spells)console.log(`spell ${s.st} p${s.from} ${s.kinds.length} pages, began on ${s.moved?'a move':'no move'}, ended ${s.end?(s.end.moved?'as the state moved':'with the state unchanged')+(s.end.jumpAny?', JUMP':''):'never'} : ${s.kinds.join(' > ')}`);
const g=(n,l)=>console.log(n,l.length,'pages; refused ops on',l.filter(r=>r.refused).length,'; jump both',l.filter(r=>r.jump).length,'either',l.filter(r=>r.jumpAny).length);
g('\nright now',rows.filter(r=>r.kd==='right'));g('wrong now',rows.filter(bad));
const next=rows.filter((r,i)=>i>0&&rows[i-1].story===r.story);const prev=r=>rows[rows.indexOf(r)-1];
g('page after a right one',next.filter(r=>prev(r).kd==='right'));g('page after a wrong one',next.filter(r=>bad(prev(r))));
if(list){console.log('\nOPEN');open.forEach(x=>console.log(x));console.log('\nWRONG');rows.filter(bad).forEach(r=>console.log(r.k,'| state',r.at,r.moved?'(moved)':'','|',r.h.join(' / '),'|',r.kd,'|',r.n.join(' // ')))}
