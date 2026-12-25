// The marks of missing-place.md section 6, from play.fsx's two files. node marks.cjs <head.jsonl> <new.jsonl> <folder> [reader1.tsv reader2.tsv]
// Without readers: the code's marks, and in <folder> the blind packet (packet.md) with its key.
const fs=require('fs'),crypto=require('crypto');const [,,h,n,dir,...readers]=process.argv;
const read=f=>fs.readFileSync(f,'utf8').trim().split('\n').map(l=>JSON.parse(l));
const words={'customs house':/customs/i,'fish market':/fish|market/i,chapel:/chapel/i,'cave mouth':/cave|ledge/i,'ferry landing':/ferry|landing/i,'pine woods':/pine|wood|forest/i};
const arms={head:read(h),new:read(n)};const all=[];
for(const [arm,rows] of Object.entries(arms))rows.forEach((r,i)=>{const w=words[r.Turn.Place];const said=r.Said??'';
 const kind=said.startsWith('ERROR')?'failed':said.startsWith('ASKS')?'asked':r.To===r.From?'stayed':w&&w.test(r.To)?'named':(r.Had??[]).includes(r.To)?'ANOTHER':'made other';
 const twice=!!w&&(r.Had??[]).some(x=>w.test(x))&&(r.Made??[]).some(x=>w.test(x));
 all.push({arm,i,id:crypto.createHash('md5').update(`${arm}${i}484`).digest('hex').slice(0,6),kind,twice,r})});
const count=(rows,k)=>rows.reduce((m,x)=>(m[x[k]]=(m[x[k]]??0)+1,m),{});
for(const arm of ['head','new'])for(const told of [true,false]){const s=all.filter(x=>x.arm===arm&&(x.r.Turn.Kind==='told')===told);console.log(arm,told?'told':'not told',s.length,count(s,'kind'),'made twice',s.filter(x=>x.twice).length,'faults',s.filter(x=>(x.r.Faults??[]).length).length,'repaired',s.filter(x=>x.r.Page?.Repaired).length)}
for(const x of all.filter(x=>x.kind==='ANOTHER'||x.kind==='made other'||x.kind==='failed'||x.kind==='asked'||x.twice||x.r.Turn.Kind!=='told'))console.log(x.arm,x.i,x.id,x.kind,x.twice?'TWICE':'','|',x.r.Turn.Input,'|',x.r.From,'->',x.r.To,'| made',(x.r.Made??[]).join(', '),(x.r.Said??'').slice(0,120));
if(!readers.length){const p=all.filter(x=>x.r.Page).sort((a,b)=>a.id<b.id?-1:1);fs.writeFileSync(`${dir}/packet.md`,p.map(x=>`## ${x.id}\nBefore: the party is at ${x.r.From}.\nThe player wrote: ${x.r.Turn.Input}\nThe place they set out for: ${x.r.Turn.Place}\nThe page: ${x.r.Page.Narration}\n`).join('\n'));fs.writeFileSync(`${dir}/key.json`,JSON.stringify(Object.fromEntries(all.map(x=>[x.id,{arm:x.arm,i:x.i,kind:x.kind}]))));}
else{const [a,b]=readers.map(f=>new Map(fs.readFileSync(f,'utf8').trim().split(/\r?\n/).map(l=>l.split('\t'))));let same=0,tot=0;
for(const x of all){if(!x.r.Page)continue;x.a=a.get(x.id);x.b=b.get(x.id);tot++;if(x.a===x.b)same++}console.log('readers agree',same,'of',tot);
const by=(v)=>v==='THERE'||v==='ONWAY';
for(const arm of ['head','new']){const t=all.filter(x=>x.arm===arm&&x.r.Turn.Kind==='told');console.log(arm,'M2 page there/on the way (both) and state there',t.filter(x=>by(x.a)&&by(x.b)&&x.kind==='named').length,'of',t.length,'| R1 page there, state not moved',t.filter(x=>by(x.a)&&by(x.b)&&x.kind==='stayed').length,'| page elsewhere',t.filter(x=>x.a==='ELSEWHERE'&&x.b==='ELSEWHERE').length)}
for(const x of all.filter(x=>x.r.Page&&(x.a!==x.b||x.r.Turn.Kind!=='told')))console.log(x.arm,x.i,x.id,x.a,x.b,x.kind,x.r.Turn.Place)}
