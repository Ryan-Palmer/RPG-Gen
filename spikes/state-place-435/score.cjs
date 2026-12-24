// node spikes/state-place-435/score.cjs
const fs=require('fs');const d=__dirname;const L=f=>Object.fromEntries(fs.readFileSync(`${d}/${f}`,'utf8').trim().split(/\r?\n/).map(l=>l.split('\t').map(x=>x.trim())).map(c=>[c[0],c]));
const a=L('read-1.tsv'),b=L('read-2.tsv'),K=JSON.parse(fs.readFileSync(d+'/key.json'));
const t=(l,f)=>{const c={};l.forEach(x=>{const k=f(x);c[k]=(c[k]??0)+1});return Object.entries(c).sort((x,y)=>y[1]-x[1]).map(([k,v])=>`${k} ${v}`).join(', ')};
const j=(x,y)=>x===y?x:'?'+[x,y].sort().join('/');const at=(x,y)=>x==='AT'&&y==='AT'?1:x!=='AT'&&y!=='AT'?0:null;
const R=K.map(k=>({...k,A:j(a[k.case][1],b[k.case][1]),B:j(a[k.case][2],b[k.case][2]),pa:at(a[k.case][1],b[k.case][1]),pb:at(a[k.case][2],b[k.case][2])}));
console.log('cases',R.length,'same word A',R.filter(r=>r.A[0]!=='?').length,'B',R.filter(r=>r.B[0]!=='?').length);
console.log('page A:',t(R,r=>r.A));const n=(l,k,v)=>l.filter(r=>r[k]===v).length;
console.log('move page there',n(R,'pa',1),'not',n(R,'pa',0),'differ',n(R,'pa',null));
const S=R.filter(r=>!r.nextMovedTo);console.log('state unchanged on the next page',S.length,': there',n(S,'pb',1),'not',n(S,'pb',0),'differ',n(S,'pb',null));
for(const v of [1,0,null]){const l=S.filter(r=>r.pa===v);console.log(' move page',v,'->',t(l,r=>r.pb))}
console.log('kinds, state unchanged:',t(S,r=>r.A+' > '+r.B));
console.log('not there twice:');S.filter(r=>r.pa===0&&r.pb===0).forEach(r=>console.log(r.case,r.story,r.here,'=>',r.movedTo,r.A,r.B,'|',a[r.case][3],'|',b[r.case][3]));
for(const p of ['long','cooperative','adversarial','chaotic']){const l=R.filter(r=>r.story.includes('-'+p+'/')),s=l.filter(r=>!r.nextMovedTo);console.log(p,'moves',l.length,'there',n(l,'pa',1),'split',l.filter(r=>r.A==='SPLIT').length,'| a page later',s.length,'there',n(s,'pb',1),'not',n(s,'pb',0),'split',s.filter(r=>r.B==='SPLIT').length)}
