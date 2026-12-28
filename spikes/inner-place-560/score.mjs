// #560, part 2: the question's answers against the labels. Prints ids and counts, no page text.
//   node score.mjs tune <cards.jsonl> <out.jsonl>        labels-after.tsv: same and thing are to be stopped, own is not; stage, far, other, unsure are told
//   node score.mjs gate|gate-later <cards.jsonl> <out.jsonl>        gate-labels.tsv, gate-later-labels.tsv: where both readers say the same
import fs from 'fs';import path from 'path';import {fileURLToPath} from 'url';
const here=path.dirname(fileURLToPath(import.meta.url));const [,,set,cardFile,outFile]=process.argv;
const lines=f=>fs.readFileSync(f,'utf8').trim().split(/\r?\n/);
const cards=lines(cardFile).map(JSON.parse);const out=new Map(lines(outFile).map(JSON.parse).map(x=>[x.id,x]));
let label;
if(set.startsWith('gate')){const m=new Map(lines(here+`/${set}-labels.tsv`).slice(1).map(l=>l.split('\t')).map(c=>[+c[0],c[1]===c[2]?c[1].toLowerCase():'unsure']));label=id=>m.get(id)}
else{const r=lines(here+'/labels-after.tsv').slice(1).map(l=>l.split('\t'));label=id=>r[id-1][7]||(r[id-1][5]==='own'?'other':r[id-1][5])}
// Not a place: SAME and THING together, in both orders.
const share=o=>{const s=(o?.SAME||0)+(o?.THING||0),all=s+(o?.OTHER||0);return all>0.5?s/all:0};
const low=id=>{const x=out.get(id);return x?Math.min(...x.odds.map(share)):-1};
for(const limit of set.startsWith('gate')?[0.9]:[0.5,0.7,0.8,0.9,0.95,0.99]){
 const t={};for(const c of cards){const k=label(c.id);for(const g of [k,...(c.isEntered?[k+' entered']:[])]){t[g]??=[0,0,0];t[g][0]++;if(low(c.id)>=0)t[g][1]++;if(low(c.id)>=limit)t[g][2]++}}
 console.log(limit,Object.entries(t).sort().map(([k,v])=>`${k}: ${v[2]} stopped of ${v[0]} (${v[1]} asked)`).join(' | '))}
const wrong=cards.filter(c=>label(c.id)==='other'&&low(c.id)>=0.9).map(c=>c.id);console.log('its own, but stopped at 0.9:',wrong.join(' '));
const secs=[...out.values()].map(x=>x.seconds).sort((a,b)=>a-b);console.log('p95 seconds',secs[Math.floor(secs.length*0.95)]?.toFixed(2),'asked',out.size,'no odds',[...out.values()].filter(x=>x.odds.some(o=>!o)).length);
