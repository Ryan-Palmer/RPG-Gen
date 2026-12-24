// #455, #450: the blind sheet. Lines whose verb acts on the thing (its last word within 45 letters after the verb), each line and thing once, own stories left out.
// The reader does not see where the state has the thing.   node sheet.mjs <folder>
import fs from 'fs';
const dir=process.argv[2],rows=fs.readFileSync(dir+'/rows.jsonl','utf8').trim().split('\n').map(JSON.parse).filter(r=>r.Run!=='own'&&r.Kind!=='new');
const take='pick(?:s|ing)?|tak(?:es?|ing)|grab\\w*|pocket\\w*|tuck\\w*|stow\\w*|gather\\w*|collect\\w*|retriev\\w*|snatch\\w*|scoop\\w*|pull\\w*|lift\\w*|recover\\w*|fetch\\w*|pluck\\w*|keep\\w*|bags?|fish\\w*|dig\\w*|steal\\w*|seiz\\w*';
const put='put\\w*|set(?:s|ting)?|lay\\w*|leav\\w*|drop\\w*|plac\\w*|hid(?:e|es|ing)|bur(?:y|ies|ying)|rest(?:s|ing)?|prop\\w*|lean\\w*|stash\\w*|discard\\w*|abandon\\w*|let(?:s|ting)? go|releas\\w*|toss\\w*|throw\\w*|hurl\\w*|fling\\w*|hang\\w*|wedg\\w*|plant\\w*|stick\\w*|tie\\w*|burn\\w*';
const acts=r=>{const w=r.Name.toLowerCase().replace(/\(.*?\)/g,'').split(/[^a-z]+/).filter(x=>x.length>2);
 return w.some(x=>new RegExp(`\\b(?:${r.Kind==='put'?put:take})\\b[^.;!?]{0,45}\\b${x}s?\\b`,'i').test(r.Input))};
const seen=new Map();for(const r of rows.filter(acts)){const k=[r.Kind==='put',r.Input,r.Name].join('|');seen.has(k)?seen.get(k).n++:seen.set(k,{...r,n:1})}
let s=455;const rnd=()=>(s=(s*1103515245+12345)%2147483648)/2147483648;
const list=[...seen.values()].map(r=>[rnd(),r]).sort((a,b)=>a[0]-b[0]).map(x=>x[1]);
fs.writeFileSync(dir+'/key.jsonl',list.map(r=>JSON.stringify(r)).join('\n'));
const half=Math.ceil(list.length/2);
[0,1].forEach(p=>fs.writeFileSync(`${dir}/reader-${p+1}.md`,list.map((r,i)=>[r,i+1]).slice(p*half,(p+1)*half).map(([r,n])=>`## ${n}\nHEROES: ${r.Party.join(', ')}\nTHING: ${r.Name}\nPLAYER: ${r.Input}\nPLAN: ${r.Beat}\nPAGE: ${r.Narration}\n`).join('\n')));
const c={};list.forEach(r=>{const k=r.Kind+' > '+r.At.split(':')[0];c[k]=(c[k]||0)+1});console.log(list.length,c,[1,2].map(p=>fs.statSync(`${dir}/reader-${p}.md`).size));
