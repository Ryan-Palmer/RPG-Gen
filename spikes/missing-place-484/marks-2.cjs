// The marks of missing-place.md section 8. node marks-2.cjs <head.jsonl> <new.jsonl> <folder> [r1.tsv r2.tsv [r3.tsv]]
// Without readers: the code's marks, and in <folder> the blind packet. r3 holds only the ids on which r1 and r2 differ.
const fs=require('fs'),crypto=require('crypto');const [,,h,n,dir,...readers]=process.argv;
const read=f=>fs.readFileSync(f,'utf8').trim().split('\n').map(l=>JSON.parse(l));
const words={'customs house':/customs/i,'fish market':/fish|market/i,chapel:/chapel/i,'cave mouth':/cave|ledge/i,'ferry landing':/ferry|landing/i,'pine woods':/pine|wood|forest/i,'stair down':/stair|descent/i};
const all=[];for(const [arm,rows] of [['head',read(h)],['new',read(n)]])rows.forEach((r,i)=>{const w=words[r.Turn.Place],said=r.Said??'';
 const kind=said.startsWith('ERROR')?'failed':said.startsWith('ASKS')?'asked':r.To===r.From?'stayed':w&&w.test(r.To)?'named':(r.Had??[]).includes(r.To)?'ANOTHER':'made other';
 all.push({arm,i,id:crypto.createHash('md5').update(`${arm}${i}484-2`).digest('hex').slice(0,6),kind,told:r.Turn.Kind==='told',r,
  twice:!!w&&(r.Had??[]).some(x=>w.test(x))&&(r.Made??[]).some(x=>w.test(x))})});
const of=(arm,told)=>all.filter(x=>x.arm===arm&&x.told===told),count=xs=>JSON.stringify(xs.reduce((m,x)=>(m[x.kind]=(m[x.kind]??0)+1,m),{}));
for(const arm of ['head','new']){for(const told of [true,false]){const s=of(arm,told);console.log(arm,told?'told':'not told',s.length,count(s),'| made twice',s.filter(x=>x.twice).length)}
 const s=all.filter(x=>x.arm===arm);console.log(arm,'M5 failed',s.filter(x=>x.kind==='failed').length,'faults',s.filter(x=>(x.r.Faults??[]).length).length,'repaired',s.filter(x=>x.r.Page?.Repaired).length,'of',s.length)}
for(const x of all.filter(x=>x.kind!=='stayed'&&!(x.told&&x.kind==='named')))console.log(x.arm,x.i,x.id,x.kind,'|',x.r.Turn.Input,'|',x.r.From,'->',x.r.To,'| made',(x.r.Made??[]).join(', '),(x.r.Said??'').slice(0,120));
if(!readers.length){const p=all.filter(x=>x.r.Page).sort((a,b)=>a.id<b.id?-1:1);
 fs.writeFileSync(`${dir}/packet.md`,p.map(x=>`## ${x.id}\nBefore: the party is at ${x.r.From}.\nThe player wrote: ${x.r.Turn.Input}\nNAMED (the place they set out for): ${x.r.Turn.Place}\nRECORD (where the record puts the party when the page ends): ${x.r.To}\nThe page: ${x.r.Page.Narration}\n`).join('\n'))}
else{const maps=readers.map(f=>new Map(fs.readFileSync(f,'utf8').trim().split(/\r?\n/).map(l=>{const [id,named,record]=l.split('\t');return [id,{named,record}]})));
 const pages=all.filter(x=>x.r.Page),settle=(x,q)=>{const a=maps[0].get(x.id)[q],b=maps[1].get(x.id)[q];return a===b?a:(maps[2]?.get(x.id)?.[q]??'SPLIT')};
 for(const x of pages){x.named=settle(x,'named');x.record=settle(x,'record')}
 for(const q of ['named','record'])console.log(q,'readers 1 and 2 agree',pages.filter(x=>maps[0].get(x.id)[q]===maps[1].get(x.id)[q]).length,'of',pages.length);
 const differ=pages.filter(x=>['named','record'].some(q=>maps[0].get(x.id)[q]!==maps[1].get(x.id)[q])).map(x=>x.id);if(!maps[2])console.log('for reader 3:',differ.join(' '));
 const near=v=>v==='THERE'||v==='ONWAY';
 for(const arm of ['head','new']){const no=of(arm,false),t=of(arm,true),moved=x=>x.r.Page&&x.r.To!==x.r.From;
  console.log(arm,'NEW M4',no.filter(x=>moved(x)&&x.record==='NO').length,'of',no.length,'| OLD M4',no.filter(x=>x.kind==='ANOTHER').length,'| M1',t.filter(x=>x.kind==='ANOTHER').length,'| M2',t.filter(x=>near(x.named)&&x.kind==='named').length,'of',t.length,'| page elsewhere, not told',no.filter(x=>x.named==='ELSEWHERE').length,'refused',no.filter(x=>x.named==='REFUSED').length,'| splits left',pages.filter(x=>x.arm===arm&&(x.named==='SPLIT'||x.record==='SPLIT')).length)}
 for(const x of pages.filter(x=>x.record==='NO'||x.record==='SPLIT'))console.log(x.arm,x.i,x.id,'record',x.record,'named',x.named,x.kind,x.r.From,'->',x.r.To,'|',x.r.Turn.Input)}
