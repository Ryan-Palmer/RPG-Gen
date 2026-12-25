// node count.cjs lines -> lines.tsv for the judge, with lines-key.tsv; node count.cjs marks -> the marks from answers/judge.tsv.
const fs=require("fs"),crypto=require("crypto"),{all}=require("./sheets.cjs");const rd=f=>fs.readFileSync(__dirname+"/"+f,"utf8").replace(/\r/g,"").trim().split("\n").map(l=>l.split("\t"));
const h=x=>crypto.createHash("sha256").update("501-lines "+x).digest("hex"),by=Object.fromEntries(all.map(b=>[b.id,b])),out=[];
for(const r of ["one","two"]){const two=Object.fromEntries(rd(`answers/${r}-2.tsv`).map(l=>[l[0],l])),three=Object.fromEntries(rd(`answers/${r}-3.tsv`).map(l=>[l[0],l]));
for(const l of rd(`answers/${r}-1.tsv`)){const b=by[l[0]];const piece=i=>{const c=two[l[0]]?.[i];return b.pieces&&/^[A-F]$/.test(c||"")?b.pieces["ABCDEF".indexOf(c)]:null};
if(l[1]==="yes"){out.push([`${r}|${l[0]}|1`,b.told,l[2],l[3],piece(1)?.seen||""]);if(b.pieces&&l[4]!=="-")out.push([`${r}|${l[0]}|2`,b.told,l[4],"(a second try)",piece(2)?.seen||""])}
const t=three[l[0]];if(t){const p=piece(1)||piece(2);out.push([`${r}|${l[0]}|3`,b.told+" / "+p.seen+" "+p.closer,t[1],t[2],""])}}}
out.sort((a,b)=>h(a[0])<h(b[0])?-1:1);
if(process.argv[2]==="lines"){fs.writeFileSync(__dirname+"/lines.tsv",out.map((o,i)=>[i+1,...o.slice(1)].join("\t")).join("\n")+"\n");console.log(out.length)}
else{const j=Object.fromEntries(rd("answers/judge.tsv").map(l=>[l[0],l]));const v={};out.forEach((o,i)=>v[o[0]]=j[i+1]);if(Object.values(v).some(x=>!x))throw "missing";
const good=k=>v[k]&&v[k][1]==="yes"&&v[k][2]==="yes",rows=all.filter(b=>b.pieces).map(b=>b.id),sights=all.filter(b=>!b.pieces).map(b=>b.id);const both=(ids,n)=>ids.filter(i=>good(`one|${i}|${n}`)&&good(`two|${i}|${n}`));
const lines=out.filter(o=>/\|[12]$/.test(o[0])&&rows.includes(o[0].split("|")[1]));const ans=lines.filter(o=>o[4]&&v[o[0]][3]==="yes");
const nud=Object.fromEntries(["one","two"].map(r=>[r,Object.fromEntries(rd(`answers/${r}-1.tsv`).map(l=>[l[0],l[5]]))]));const nudged=ids=>ids.filter(i=>nud.one[i]==="yes"||nud.two[i]==="yes");
const two=["one","two"].map(r=>Object.fromEntries(rd(`answers/${r}-2.tsv`).map(l=>[l[0],l[3]])));
console.log("A rows",both(rows,1).length,both(rows,1).join(" "),"| sights",both(sights,1).length,"of",sights.length);
console.log("B",ans.length,"of",lines.length,"| the readers alone",lines.filter(o=>o[4]).length);
for(const n of [1,2])console.log(`  B, line ${n} (seen afterwards)`,ans.filter(o=>o[0].endsWith("|"+n)).length,"of",lines.filter(o=>o[0].endsWith("|"+n)).length);
console.log("C",rows.filter(i=>two[0][i]==="yes"&&two[1][i]==="yes").length);console.log("D",both(rows,3).length,both(rows,3).join(" "));console.log("E rows",nudged(rows).join(" "),"| sights",nudged(sights).join(" "));
for(const k in v)if(!good(k)&&!/\|2$/.test(k))console.log("  not counted",k,v[k].slice(1).join(" "),"|",out.find(o=>o[0]===k)[2]);for(const o of lines)if(o[4]&&v[o[0]][3]!=="yes")console.log("  not an answer",o[0],o[2],"->",o[4])}
