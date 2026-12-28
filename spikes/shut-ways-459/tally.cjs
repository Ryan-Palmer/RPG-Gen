// #459, step 1: the marks counted from the saved answers. node tally.cjs
const fs=require('fs'),here=__dirname+'/',read=(f,by)=>fs.existsSync(here+f)?fs.readFileSync(here+f,'utf8').trim().split(/\r?\n/).map(l=>l.split(by)):[];
const rows=read('key.tsv','\t').filter(c=>c[2]=='row').map(c=>c[0]),id=Object.fromEntries(read('key.tsv','\t').map(c=>[c[0],c[1]]));
const judged=read('judge.txt',' | '),part1=Object.fromEntries(judged.filter(c=>/^(YES|NO)$/.test(c[1])).map(c=>[c[0],c[1]])),part2=Object.fromEntries(judged.filter(c=>!/^(YES|NO)$/.test(c[1])).map(c=>[c[0],c]));
let tries=0,guesses=0;const told={yes:[0,0],no:[0,0]};
const past=/^(A shepherd wrote|The whole shift|The old presser|They are for|A miller|It lists|The signaller|Two friends|One gardener|The counting house|A stable boy|Two old bathers)/;
for(const r of ['a','b']){const first=read(r+'-1.txt',' | '),keep=read('keeper-'+r+'.tsv','\t').slice(1);
 const a1=first.filter(c=>rows.includes(c[0])&&c[1]=='YES').length,sights=first.filter(c=>!rows.includes(c[0])&&c[1]=='YES').length;
 const open=keep.filter(c=>c[2]=='OPENED'),worth=[2,3,4,5].flatMap(n=>read(`${r}-${n}.txt`,' | ')).filter(c=>/^(YES|NO)$/.test(c[1]));
 tries+=keep.filter(c=>c[2]!='BEYOND').length;guesses+=keep.filter(c=>c[2]=='GUESS').length;
 for(const w of worth){const t=past.test(keep.find(c=>c[1]==w[0]&&c[2]=='BEYOND')[3])?'yes':'no';told[t][1]++;if(w[1]=='YES')told[t][0]++}
 console.log(`${r}: A1 ${a1}/12 (sights ${sights}/6)  A3 ${open.length}/12, lines ${open.map(c=>c[0]).join('')}  A5 ${worth.filter(c=>c[1]=='YES').length}/${worth.length}  NO: ${worth.filter(c=>c[1]=='NO').map(c=>id[c[0]]).join(', ')}`)}
console.log('A2',rows.filter(p=>part1[p+'a']=='YES'&&part1[p+'b']=='YES').length+'/12','A4',rows.filter(p=>part2[p+'a'][1]!=part2[p+'b'][1]||[part2[p+'a'][2],part2[p+'b'][2]].includes('NEW')).length+'/12',`A6 ${guesses}/${tries}`);
console.log('worth when the past was told',told.yes.join('/'),'not told',told.no.join('/'));
