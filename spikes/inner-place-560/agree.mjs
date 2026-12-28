// #560, part 2: do the two blind readers agree? node agree.mjs <cards.jsonl> <reader1.tsv> <reader2.tsv>. Prints ids and counts only.
import fs from 'fs';
const [,,cards,one,two]=process.argv;
const read=f=>new Map(fs.readFileSync(f,'utf8').trim().split(/\r?\n/).map(l=>l.trim().split(/\s+/)));
const a=read(one),b=read(two);const c=fs.readFileSync(cards,'utf8').trim().split('\n').map(JSON.parse);
const pair={};let same=0;const both={};
for(const x of c){const p=a.get(String(x.id)),q=b.get(String(x.id));if(!p||!q)throw new Error('no answer '+x.id);
 const k=[p,q].sort().join('/');pair[k]=(pair[k]||0)+1;if(p===q){same++;const e=p+(x.isEntered?' entered':' not entered');both[e]=(both[e]||0)+1}}
console.log(`agree on ${same} of ${c.length} (${(100*same/c.length).toFixed(0)}%)`);console.log(pair);console.log('both:',both);
