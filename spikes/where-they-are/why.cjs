// Where the mending is lost (reported after the run, no mark). node why.cjs <labels.json> <out.jsonl>
const fs=require('fs');const L=JSON.parse(fs.readFileSync(process.argv[2])),A=Object.fromEntries(fs.readFileSync(process.argv[3],'utf8').trim().split('\n').map(l=>JSON.parse(l)).map(r=>[r.Id,r]));
const norm=s=>s.toLowerCase().replace(/[’]/g,"'").replace(/^the /,'').trim();
const sh=(o,w)=>{const s=Object.values(o).reduce((a,b)=>a+b,0);return s>0?(o[w]??0)/s:0};
for(const kind of ['far known','far lacks','way','parted','near','right']){const R=L.filter(l=>l.kind===kind);const c={},top={};
 for(const l of R){const a=A[l.id];const y=Math.min(...a.There.map(o=>sh(o,'YES'))),n=Math.min(...a.There.map(o=>sh(o,'NO')));const q=y>=.9?'sure YES':n>=.9?'sure NO':'unsure';c[q]=(c[q]??0)+1;
  if(n>=.9){let best=null,b=-1;for(const k in a.Answers){const m=a.Where.reduce((s,o)=>s+sh(o,k),0)/a.Where.length;if(m>b){b=m;best=k}}const low=Math.min(...a.Where.map(o=>sh(o,best)));const w=a.Answers[best];
   const t=['WAY','PARTED','OTHER'].includes(w)?w:l.truth&&norm(w)===l.truth?(kind==='right'?"state's own (true)":'TRUE place'):norm(w)===norm(l.at)?"state's own":'a wrong place';const key=t+(low>=.9?' sure':' unsure');top[key]=(top[key]??0)+1}}
 console.log(kind,R.length,c,'| question 2 after a sure NO:',top)}
// thresholds, reported only
for(const T of [.5,.6,.7,.8,.9]){let bad=0,good=0;for(const l of L){const a=A[l.id];if(!(a.There.every(o=>sh(o,'NO')>=T)))continue;let to=null;for(const k in a.Answers)if(a.Where.length&&a.Where.every(o=>sh(o,k)>=T))to=a.Answers[k];if(!to||['WAY','PARTED','OTHER'].includes(to)||norm(to)===norm(l.at))continue;if(l.kind==='far known'){if(norm(to)===l.truth)good++}else if(l.kind!=='far lacks'&&norm(to)!==l.truth)bad++}console.log('threshold',T,'put right',good,'of 37, harm',bad)}
