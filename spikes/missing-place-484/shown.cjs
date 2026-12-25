// Where the story had told of the missing place before the line: in the opening's own state, on the opening page, or later.
const fs=require('fs');const P=JSON.parse(fs.readFileSync('.run/mp/pages2.json'));const K=JSON.parse(fs.readFileSync('spikes/missing-place-484/key.json'));
const S={};for(const x of P)(S[x.Run+x.Story]??=[]).push(x);const T={};const c={};
for(const k of K.filter(k=>k.kind==='script')){const r=/custom/.test(k.place)?/customs/i:/market/.test(k.place)?/fish market/i:/ferry/.test(k.place)?/ferry landing|old ferry/i:/pine|wood/i;
 if(!T[k.run+k.story]){const f='I:/Repos/RPGGen/evals/runs/'+k.run+'/pages.jsonl';const [n,s]=k.story.split('/');for(const l of fs.readFileSync(f,'utf8').split('\n')){if(!l.includes('"Number":0,'))continue;const j=JSON.parse(l);if(j.Page?.Number===0)T[k.run+j.Scenario+'/'+j.Seed]=j.Page}}
 const o=T[k.run+k.story];const before=S[k.run+k.story].filter(x=>x.Page<k.page);
 const w=[];if(o){const ev=JSON.stringify((o.Events??[]).filter(e=>!('StoryArcSet' in e)&&!JSON.stringify(e).includes('Throughline')));if(r.test(ev))w.push('opening state');if(r.test(o.Narration??''))w.push('opening page')}
 if(!w.length&&before.some(x=>r.test(x.Narration)))w.push('later page only');const q=k.place+' '+k.outcome+': '+(w.join('+')||'nowhere');c[q]=(c[q]??0)+1}
Object.entries(c).sort().forEach(([k,v])=>console.log(v,k));
