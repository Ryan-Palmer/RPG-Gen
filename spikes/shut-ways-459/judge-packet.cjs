// #459: the judge's packet. node judge-packet.cjs <packet folder>
const fs=require('fs'),S=process.argv[2],here=__dirname+'/';
const rows=f=>fs.readFileSync(here+f,'utf8').trim().split(/\r?\n/).map(l=>l.split(' | '));
const see={};let key;for(const l of fs.readFileSync(S+'/reader-1.md','utf8').split(/\r?\n/)){if(/^# P/.test(l))key=l.slice(2);if(l.startsWith('> '))see[key]=l.slice(2)}
const ways={};for(const l of fs.readFileSync(S+'/ways.md','utf8').split(/\r?\n/)){if(/^# P/.test(l)){key=l.slice(2);ways[key]=[]}else if(l)ways[key].push(l)}
const lines=r=>[1,2,3,4,5].flatMap(n=>fs.existsSync(here+r+'-'+n+'.txt')?rows(r+'-'+n+'.txt').filter(c=>!(n>1&&/^(YES|NO)$/.test(c[1]))).map(c=>({n,p:c[0],line:n==1?c[2]:c[1],why:n==1?c[3]:c[2]})):[]);
const opened=r=>Object.fromEntries(fs.readFileSync(here+'keeper-'+r+'.tsv','utf8').trim().split(/\r?\n/).map(l=>l.split('\t')).filter(c=>c[2]=='OPENED').map(c=>[c[1],+c[0]]));
let out='# Part 1\n';for(const p of Object.keys(see).sort()){out+=`\n## ${p}\n\nSee: ${see[p]}\n`;for(const r of ['a','b']){const l=lines(r).find(x=>x.n==1&&x.p==p);out+=`- ${p}${r}: ${l.line} (Why: ${l.why})\n`}}
out+='\n# Part 2\n';for(const p of Object.keys(ways).sort()){out+=`\n## ${p}\n\nWays that the place knows:\n${ways[p].join('\n')}\n\nWhat got them past:\n`;for(const r of ['a','b']){const n=opened(r)[p];out+=`- ${p}${r}: ${n?lines(r).find(x=>x.n==n&&x.p==p).line:'(did not get past)'}\n`}}
fs.mkdirSync(S+'/j',{recursive:true});fs.writeFileSync(S+'/j/packet.md',out);console.log(out.split('# Part 2')[1].slice(0,1500));
