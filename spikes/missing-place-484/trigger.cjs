// Moves to a place the story already had: does its name share a word with the player's line, or with the beat?
// node spikes/missing-place-484/trigger.cjs <first stamp> [show]
const fs=require('fs');const [first,show]=process.argv.slice(2);const P=JSON.parse(fs.readFileSync('.run/mp/pages2.json')).filter(x=>x.Run>=first&&x.Source==='run');
const stop=new Set('the a an of to old and in on at by saint'.split(' '));const w=s=>new Set((s.toLowerCase().match(/[a-z]+/g)??[]).filter(x=>!stop.has(x)).map(x=>x.replace(/s$/,'')));
const share=(n,s)=>{const q=w(s);return [...w(n)].some(x=>q.has(x))};
const wrong=new Set(JSON.parse(fs.readFileSync('spikes/missing-place-484/key.json')).filter(k=>k.outcome==='other').map(k=>k.run+k.story+k.page));
const M=P.filter(x=>x.MovedTo&&x.Known);const g={};const L={};
for(const x of M){const l=share(x.MovedTo,x.Input),b=share(x.MovedTo,x.Beat);const k=l?'in the line':b?'only in the beat':'in neither';const z=(g[k]??={n:0,wrong:0,lines:new Set()});z.n++;z.lines.add(x.Input);if(wrong.has(x.Run+x.Story+x.Page))z.wrong++;if(k!=='in the line'){const q=x.Input.slice(0,90);(L[q]??=[]).push(x.MovedTo+(b?'':' *'))}}
console.log('pages',P.length,'moves',P.filter(x=>x.MovedTo).length,'to a known place',M.length);for(const k in g)console.log(k,g[k].n,'wrong',g[k].wrong,'lines',g[k].lines.size);
if(show)for(const [k,v] of Object.entries(L).sort((a,b)=>b[1].length-a[1].length))console.log(v.length,k,'=>',[...new Set(v)].slice(0,7).join('; '));
