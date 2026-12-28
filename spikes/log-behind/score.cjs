// node spikes/log-behind/score.cjs <answers.jsonl> <reader a> <reader b> <least share> [show]
const fs=require("fs"),[,,F,A,B,least,show]=process.argv,L=f=>fs.readFileSync(f,"utf8").trim().split(/\r?\n/).map(l=>l.split("\t")),m=f=>new Map(L(f).map(p=>[p[0],p])),a=m(A),b=m(B)
const rows=fs.readFileSync(F,"utf8").trim().split(/\r?\n/).map(l=>JSON.parse(l)).map(r=>{const p=a.get(r.id)[1],q=b.get(r.id)[1],lab=p==q?(p=="WITH"?"with":"not"):[p,q].includes("WITH")?"split":"not"
const share=r.odds.map(o=>{if(!o)return 0;const s=o.with+o.apart+o.told;return s<.5?0:o.with/s});return{id:r.id,lab,p,share,low:Math.min(...share),sec:r.seconds,why:a.get(r.id)[4],how:a.get(r.id)[2]}})
for(const t of least=="all"?[.5,.6,.7,.8,.9,.95,.98]:[+least]){const c=(l)=>{const s=rows.filter(r=>r.lab==l);return s.filter(r=>r.low>=t).length+" of "+s.length};console.log("least",t,"| with",c("with"),"| NOT with",c("not"),"| split",c("split"))}
const s=rows.map(r=>r.sec).sort((x,y)=>x-y);console.log("seconds p50",s[Math.floor(s.length*.5)].toFixed(2),"p95",s[Math.floor(s.length*.95)].toFixed(2),"sum",s.reduce((x,y)=>x+y,0).toFixed(0))
if(show)rows.filter(r=>(r.lab=="with")!=(r.low>=.7)).forEach(r=>console.log(r.id,r.lab,r.p,r.how,r.share.map(x=>x.toFixed(2)).join(" "),"|",r.why))
