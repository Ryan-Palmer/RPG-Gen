// What a wrong place costs unseen: things and people stored there, and the picture's place. node cost.cjs <reads folder> <state.json> <run>...
const fs=require('fs'),cp=require('child_process');const [d,sj,...runs]=process.argv.slice(2);
const out=cp.execFileSync('node',[__dirname+'/score.cjs',d,sj,'list'],{encoding:'utf8'});
const kd={};out.split('\nWRONG\n')[1].trim().split('\n').forEach(l=>{const c=l.split(' | ');kd[c[0]]=c[3].trim()});const differ=new Set(out.split('\nOPEN\n')[1].split('\nWRONG')[0].trim().split('\n').map(l=>l.split(' ')[0]));
const G=JSON.parse(fs.readFileSync(__dirname+'/grade.json','utf8')),gr={};for(const g of ['near','far'])for(const x of G[g]){const [s,r]=x.split('/'),[a,b]=r.split('-').map(Number);for(let i=a;i<=b;i++)gr[s+'/'+i]=g}
const T={};let i=0;for(const r of runs){const S=new Map();for(const l of fs.readFileSync('I:/Repos/RPGGen/evals/runs/'+r+'/pages.jsonl','utf8').split('\n').filter(x=>x.trim())){const q=JSON.parse(l),k=q.Scenario+'/'+q.Seed;if(!S.has(k))S.set(k,[]);S.get(k).push(q.Page)}
 for(const ps of S.values()){const s='S'+String(++i).padStart(2,'0');for(const p of ps.sort((a,b)=>a.Number-b.Number)){const k=s+'/'+p.Number;if(p.Number===0||differ.has(k))continue;const w=kd[k];const g=!w?'right':gr[k]?`${gr[k]}, ${w}`:w;const t=T[g]??={pages:0,made:0,pageMade:0,looks:0,fits:0};t.pages++;
 const m=(p.Events||[]).filter(e=>{const v=e.ItemCreated||e.CharacterCreated;if(!v)return false;const x=JSON.stringify(v);return /InLocation|"Location"/.test(x)}).length;t.made+=m;if(m)t.pageMade++;if(p.Setting){t.looks++;if(p.Setting.LookFits)t.fits++}}}}
console.table(T);
