// node blind.cjs pack <head.jsonl> <new.jsonl> <packet.md> <key.json> | score <head.jsonl> <new.jsonl> <key.json> <verdicts.tsv>
const fs=require('fs');const [mode,h,n,...rest]=process.argv.slice(2);
const load=(f,arm)=>fs.readFileSync(f,'utf8').split('\n').filter(Boolean).map(l=>({...JSON.parse(l),arm}));
const all=[...load(h,'head'),...load(n,'new')];const bare=s=>s.toLowerCase().replace(/^the /,'');
if(mode=='pack'){let s=574;const rnd=()=>(s=(s*1103515245+12345)%2147483648)/2147483648;const mixed=all.map(x=>[rnd(),x]).sort((a,b)=>a[0]-b[0]).map(x=>x[1]);
 fs.writeFileSync(rest[1],JSON.stringify(mixed.map((x,i)=>[`P${String(i+1).padStart(2,'0')}`,x.arm,x.Id])));
 fs.writeFileSync(rest[0],mixed.map((x,i)=>`## P${String(i+1).padStart(2,'0')}\nThe party was at: ${x.Here}\nThe page before ended: …${x.Before.trim().slice(-450)}\nTHE PLAYER WRITES: ${x.Input}\nThe place it names: ${x.Asked}\nTHE PAGE:\n${x.Page}\n`).join('\n'));}
else{const key=JSON.parse(fs.readFileSync(rest[0]));const v=new Map(fs.readFileSync(rest[1],'utf8').split('\n').filter(Boolean).map(l=>{const c=l.trim().split('\t');return[c[0],c]}));
 for(const arm of['head','new']){const mine=key.filter(k=>k[1]==arm).map(k=>({v:v.get(k[0]),x:all.find(a=>a.arm==arm&&a.Id==k[2]),p:k[0]}));const go=mine.filter(m=>m.x.Kind=='GO');
  const there=m=>bare(m.x.Ended)==bare(m.x.Asked);const log=m=>there(m)?'NAMED':bare(m.x.Ended)==bare(m.x.Here)?'OLD':'OTHER';
  console.log(arm,'P1 log there',go.filter(there).length,'of',go.length,'| P2 act there',go.filter(m=>m.v[2]=='YES').length,'| P3 page and log part',mine.filter(m=>m.v[1]!='UNCLEAR'&&m.v[1]!='WAY'&&m.v[1]!=log(m)).length,'of',mine.length,'| repaired',mine.filter(m=>m.x.Repaired).length,'| others moved',mine.filter(m=>m.x.Kind!='GO'&&m.x.Ended!=m.x.Here).length,'| s',(mine.reduce((a,m)=>a+m.x.Seconds,0)/mine.length).toFixed(1));
  for(const m of mine)if((m.x.Kind=='GO'&&(!there(m)||m.v[2]!='YES'))||(m.v[1]!='UNCLEAR'&&m.v[1]!='WAY'&&m.v[1]!=log(m)))console.log('  ',m.p,m.x.Id,m.x.Kind,'page',m.v[1],'act',m.v[2],'log',log(m),m.x.Ended,'|',m.x.Input.slice(0,130),'|',(m.v[3]||'').slice(0,160))}}
