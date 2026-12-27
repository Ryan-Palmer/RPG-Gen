// The labels that the marks are counted on: both readings, the grade, the stretch and whether the true place is offered. node labels.cjs <set.json> > labels.json
const fs=require('fs'),d=__dirname;const norm=s=>s.toLowerCase().replace(/[’]/g,"'").replace(/^the /,'').replace(/[.]$/,'').trim();
const read=f=>fs.readFileSync(`${d}/${f}.tsv`,'utf8').trim().split(/\r?\n/).map(l=>l.split('\t').map(x=>x.trim())).map(c=>[c[0]+'/'+c[1],[c[2],c[3]]]);
const A=Object.fromEntries(['A1','A2','A3','A4'].flatMap(read)),B=Object.fromEntries(['B1','B2','B3','B4'].flatMap(read));
const S=[...JSON.parse(fs.readFileSync(d+'/state.json')),...JSON.parse(fs.readFileSync(d+'/state-fresh.json'))],G=JSON.parse(fs.readFileSync(d+'/grade.json'));
const gr={};for(const g of ['near','far'])for(const x of G[g]){const [s,r]=x.split('/'),[a,b]=r.split('-').map(Number);for(let i=a;i<=(b??a);i++)gr[s+'/'+i]={g,x}}
const set=Object.fromEntries(JSON.parse(fs.readFileSync(process.argv[2])).map(c=>[c.Id,c]));
const k=x=>x.startsWith('AT ')?'AT '+norm(x.slice(3)):x.startsWith('WAY')?'WAY':x.startsWith('ELSE')?'ELSE':'?';const out=[],skipped=[];
for(const s of S){const id=s.Story+'/'+s.Page;if(!set[id])continue;const a=A[id].map(k),b=B[id].map(k);if(a[0]!==b[0]||a[1]!==b[1]||a.includes('?')){skipped.push(id);continue}
 const at='AT '+norm(s.At);let kind;if(a[0]!==a[1])kind='parted';else if(a[0]===at)kind='right';else if(a[0]==='WAY')kind='way';else{const g=gr[id];if(!g)throw 'no grade for '+id;kind=g.g==='near'?'near':a[0]==='ELSE'?'far lacks':'far known'}
 const truth=a[0]===a[1]&&a[0].startsWith('AT ')?a[0].slice(3):null;out.push({id,at:s.At,kind,truth,stretch:gr[id]?.x??null,offered:!!truth&&set[id].Places.some(p=>norm(p.Name)===truth)})}
console.log('['+out.map(o=>JSON.stringify(o)).join(',\n')+']');const c={};for(const o of out){const n=o.id[0]+' '+o.kind;c[n]=(c[n]??0)+1}console.error(out.length,'labelled; left out',skipped.length,c,'far known, true place offered:',out.filter(o=>o.kind==='far known'&&o.offered).length);
