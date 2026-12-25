// #499: the two readers' answers together. node tally.cjs [show]   (show prints story text from the ignored packet)
const fs=require('fs'),d=__dirname+'/';
const rd=(...f)=>Object.fromEntries(f.flatMap(x=>fs.readFileSync(d+x,'utf8').trim().split(/\r?\n/)).map(l=>l.split('\t')).map(r=>[r[0],{at:r[1].trim(),t:r[2].trim()[0],fair:r[3].trim(),back:r[4].trim()}]));
const a=rd('read-1a.tsv','read-2a.tsv'),b=rd('read-1b.tsv','read-2b.tsv');
const key=fs.readFileSync(d+'key.tsv','utf8').trim().split(/\r?\n/).map(l=>l.split('\t'));
const isAt=x=>x.at!='NONE',Y=s=>s[0]=='Y';
for(const kind of ['older','recent','all']){const k=key.filter(r=>kind=='all'||r[1]==kind).map(r=>({id:r[0],a:a[r[0]],b:b[r[0]],thing:r[3]}));
 const n=(f)=>k.filter(f).length;
 const both=k.filter(r=>isAt(r.a)&&isAt(r.b));
 console.log(`\n${kind}: ${k.length} looks`);
 console.log(' at a known thing: one',n(r=>isAt(r.a)),'two',n(r=>isAt(r.b)),'both',both.length,'(same line',both.filter(r=>r.a.at==r.b.at).length+')','neither',n(r=>!isAt(r.a)&&!isAt(r.b)));
 console.log(' of both: fair Y by both',both.filter(r=>Y(r.a.fair)&&Y(r.b.fair)).length,'by one',both.filter(r=>Y(r.a.fair)!=Y(r.b.fair)).length,'by none',both.filter(r=>!Y(r.a.fair)&&!Y(r.b.fair)).length,'| also a try (G) by either',both.filter(r=>r.a.t=='G'||r.b.t=='G').length);
 const back=k.filter(r=>Y(r.a.back)&&Y(r.b.back));
 console.log(' takes back: one',n(r=>Y(r.a.back)),'two',n(r=>Y(r.b.back)),'both',back.length,'either',n(r=>Y(r.a.back)||Y(r.b.back)));
 console.log(' of the taken back (either):',n(r=>(Y(r.a.back)||Y(r.b.back))&&isAt(r.a)&&isAt(r.b)),'at a known thing by both;',n(r=>(Y(r.a.back)||Y(r.b.back))&&isAt(r.a)&&isAt(r.b)&&Y(r.a.fair)&&Y(r.b.fair)),'fair too');
 console.log(' code target a thing:',n(r=>r.thing!='-'),'of them at known by both',n(r=>r.thing!='-'&&isAt(r.a)&&isAt(r.b)))}
if(process.argv[2]){const p=Object.fromEntries(fs.readFileSync('.run/look499/packet.md','utf8').split(/\n(?=## L)/).map(x=>[x.slice(3,7),x]));
 for(const r of key){const x=a[r[0]],y=b[r[0]];const bk=Y(x.back)||Y(y.back);if(process.argv[2]=='back'?!bk:!(isAt(x)&&isAt(y)))continue;
  const t=p[r[0]],line=n=>n=='NONE'?'-':(t.match(new RegExp('^'+parseInt(n)+'\\. (.*)','m'))||[])[1];
  console.log(`\n${r[0]} ${r[1]} ${r[4]} won-other ${r[2]}\n LOOK ${t.match(/THE LOOK THAT FAILED[^\n]*/)[0].slice(21)}\n A ${x.at} ${x.t} ${x.fair} / ${x.back} | ${line(x.at)}\n B ${y.at} ${y.t} ${y.fair} / ${y.back} | ${line(y.at)}`);
  if(process.argv[2]=='back')console.log(' PAGE '+t.split('THE PAGE THAT ANSWERED: ')[1].trim())}}
