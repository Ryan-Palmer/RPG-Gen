// node gate.cjs pack <run> <out> <key>: the 48 marked pages of a gate run (ShotSet.gatePages) in one mixed pack, one a page, for the readers.
// node gate.cjs marks <run> <key> <A> <B> [<C>]: marks 1, 2 and 14 (docs/design/picture-moment.md section 3). C: the third reader, on the split pages only.
const fs=require("fs"),c=require("crypto");const [,,what,run,...rest]=process.argv;const read=f=>JSON.parse(fs.readFileSync(f,"utf8"));
const pages=fs.readFileSync(run+"/lines.jsonl","utf8").trim().split("\n").map(l=>JSON.parse(l));
if(pages.length!==104)throw new Error("not 104 pages: "+pages.length);
if(what==="pack"){const [out,key]=rest;
  const marked=pages.filter(x=>[0,2,4,6,9,11].includes(x.Page)).map(x=>({x,h:c.createHash("md5").update("gate"+x.Scenario+x.Seed+"/"+x.Page).digest("hex")})).sort((a,b)=>a.h<b.h?-1:1);
  if(marked.length!==48)throw new Error("not 48: "+marked.length);
  fs.writeFileSync(out,marked.map(({x},i)=>`## ${i+1}\nPAGE: ${x.Narration.replace(/\s+/g," ").trim()}\nLINE: ${x.New?x.New.Shot:"(none)"}\n`).join("\n"));
  fs.writeFileSync(key,JSON.stringify(marked.map(({x},i)=>({n:i+1,s:x.Scenario,p:x.Page,line:x.New?.Shot}))))}
if(what==="marks"){const [key,...files]=rest;const [A,B,C]=files.map(read);const of=(R,n)=>{const m=R.find(y=>y.n===n);if(!m)throw new Error("no answer for "+n);return m};
  // One answer from two readers; where they differ, the third's. Mark 1 needs both.
  const joined=(q,n)=>{const a=of(A,n)[q],b=of(B,n)[q];return a===b?a:C?of(C,n)[q]:"split"};
  const rows=read(key).map(k=>({...k,act:of(A,k.n).act+of(B,k.n).act,passive:joined("passive",k.n),untold:joined("untold",k.n)}));
  const mark=(name,n,ok)=>console.log(`${name}: ${n} ${ok?"pass":"FAIL"}`);const n=(q,v)=>rows.filter(r=>r[q]===v).length;
  if(rows.length!==48)throw new Error("not 48");
  mark("1 act, both readers (43 of 48 needed)",n("act","YY"),n("act","YY")>=43);
  for(const [q,most] of [["passive",5],["untold",2]])console.log(`2 ${q}: ${n(q,"Y")} (at most ${most}), split ${n(q,"split")} ${n(q,"Y")>most?"FAIL":n(q,"Y")+n(q,"split")<=most?"pass":"needs the third reader"}`);
  const open=rows.filter(r=>r.p===0);console.log(`openings: act ${open.filter(r=>r.act==="YY").length} of ${open.length}, passive ${open.filter(r=>r.passive==="Y").length}, untold ${open.filter(r=>r.untold==="Y").length}`);
  const sky=read(__dirname+"/../picture-match-373/sky.json");
  const placed=pages.map(x=>({label:sky[x.Scenario][x.Page],says:x.Setting?.UnderSky}));const wrong=(l,v)=>{const g=placed.filter(x=>x.label===l);const w=g.filter(x=>x.says===v).length;mark(`14 label ${l}: wrong of ${g.length} (5%)`,w,w<=.05*g.length)};
  wrong("O",false);wrong("C",true);const none=placed.filter(x=>x.label!=="E"&&x.says==null).length,all=placed.filter(x=>x.label!=="E").length;mark(`14 no answer, of ${all} (15%)`,none,none<=.15*all);
  console.log("split pages for the third reader:",rows.filter(r=>r.passive==="split"||r.untold==="split").map(r=>r.n).join(" "));
  for(const r of rows)if(r.act!=="YY"||r.passive!=="N"||r.untold!=="N")console.log(`${r.n} ${r.s} p${r.p} act ${r.act} passive ${r.passive} untold ${r.untold}\n   ${r.line}\n   A: ${of(A,r.n).why}\n   B: ${of(B,r.n).why}`)}
