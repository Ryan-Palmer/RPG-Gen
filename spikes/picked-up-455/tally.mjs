// #455: the readers' labels against the state, and what code could tell from. Writes joined.jsonl.
//   node spikes/picked-up-455/tally.mjs <out folder>
import fs from 'fs';
const out=process.argv[2];
const lines=f=>fs.existsSync(f)?fs.readFileSync(f,'utf8').split('\n').filter(l=>l.trim()).map(l=>JSON.parse(l)):[];
const key=lines(out+'/key.jsonl');
const read=(sheet,reader)=>{const order=JSON.parse(fs.readFileSync(out+`/${sheet}-order.json`));const m={};
 [1,2].forEach(p=>lines(out+`/reader/${sheet}-${p}-${reader}.jsonl`).forEach(l=>m[order[l.n-1]]=l));return m};
const plan=read('plan','a'),page=read('page','a'),plan2=read('plan','b'),page2=read('page','b');
const rows=key.map(r=>({...r,plan:plan[r.key]?.label,page:page[r.key]?.label,plan2:plan2[r.key]?.label,page2:page2[r.key]?.label,sort:page[r.key]?.sort,planSort:plan[r.key]?.sort,planWords:plan[r.key]?.words,pageWords:page[r.key]?.words,who:page[r.key]?.who,planWho:plan[r.key]?.who}));
fs.writeFileSync(out+'/joined.jsonl',rows.map(r=>JSON.stringify(r)).join('\n'));
const labels=['has','handled','reach','lies','used','other','untold','unclear',undefined];
const cross=(list,a,b)=>{const used=x=>labels.filter(l=>list.some(r=>r[x]===l));console.table(Object.fromEntries(used(a).map(l=>[l,Object.fromEntries(used(b).map(m=>[m,list.filter(r=>r[a]===l&&r[b]===m).length]))])))};
const here=rows.filter(r=>r.At==='here'),hero=rows.filter(r=>r.At==='hero');
console.log('ON THE GROUND: rows plan, columns page');cross(here,'plan','page');
console.log('IN A HERO\'S HANDS: rows plan, columns page');cross(hero,'plan','page');
for(const [a,b,name] of [['plan','plan2','plan'],['page','page2','page']]){const l=rows.filter(r=>r[b]);console.log(`second reader, ${name}: same ${l.filter(r=>r[a]===r[b]).length} of ${l.length}; has or not the same ${l.filter(r=>(r[a]==='has')===(r[b]==='has')).length}`);cross(l,a,b)}
const share=(list,f)=>{const w=list.reduce((s,r)=>s+r.Weight,0);return `${list.filter(f).length} of ${list.length}; weighted ${(100*list.filter(f).reduce((s,r)=>s+r.Weight,0)/w).toFixed(1)}%`};
const has=r=>r.page==='has';
console.log('page has',share(here,has),'| with company',share(here.filter(r=>r.Company),has),'| alone',share(here.filter(r=>!r.Company),has));
console.log('plan has',share(here,r=>r.plan==='has'),'| page has, plan too',here.filter(r=>has(r)&&r.plan==='has').length);
const named=r=>{const w=r.Name.toLowerCase().split(/\W+/).filter(x=>x.length>3);const t=r.Input.toLowerCase();return w.some(x=>t.includes(x))};
for(const [n,f] of Object.entries({category:r=>r.Category,worth:r=>r.ValueCp>0,sort:r=>r.sort,named,company:r=>r.Company}))
 console.log(n,Object.entries(here.reduce((c,r)=>{const k=f(r);(c[k]??=[0,0])[has(r)?0:1]++;return c},{})).map(([k,[a,b]])=>`${k}: has ${a}, not ${b}`).join(' | '));
const after=(list,name)=>{const l=list.filter(r=>r.Later.length),c=f=>l.filter(r=>r.Later.some(f)).length;
 console.log(name,'with later pages',l.length,'player names it',c(x=>x.Asked),'told',c(x=>x.Told),'goes to a hero',c(x=>x.At==='hero'),'made again',c(x=>x.MadeAgain.length),'refused op',c(x=>x.RefusedOp),'named and impossible',c(x=>x.Asked&&x.Impossible),'named or told after the party left',c(x=>(x.Asked||x.Told)&&!x.Place&&x.At!=='hero'))};
after(here.filter(has),'HAS on page:');after(here.filter(r=>r.plan==='has'),'HAS in plan:');after(here.filter(r=>r.page==='lies'),'LIES on page:');after(hero,'HERO in state:');
