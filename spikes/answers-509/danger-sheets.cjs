// #509: the sheets for every social check made while a danger waits. Run from the repo root, after acts.fsx and the readers; paths are fixed to .run.
const fs=require('fs');const a=fs.readFileSync('.run/acts509.jsonl','utf8').trim().split('\n').map(l=>JSON.parse(l)),k=JSON.parse(fs.readFileSync('.run/read509/key.json'));
const done=new Set(Object.values(k.asks).flatMap(x=>x.rows)), soc=x=>/Persuasion|Deception|Intimidation|Performance/.test(x.planned);
const c=a.map((x,i)=>[x,i]).filter(([x])=>x.danger&&x.people&&soc(x));const by=new Map;c.forEach(([x,i])=>{const key=x.before+x.input+x.actor;(by.get(key)??by.set(key,[]).get(key)).push(i)});
const left=[...by.values()].filter(r=>!r.some(i=>done.has(i)));console.log('danger social acts',c.length,'different',by.size,'unread',left.length);
for(const s of ['Persuasion','Deception','Intimidation','Performance']){const z=[...by.values()].map(r=>a[r[0]]).filter(x=>x.planned.includes(s));console.log(s,z.length,'rolled',z.filter(x=>x.rolled).length,'failed',z.filter(x=>x.failed).length,'fight then/next after failed',z.filter(x=>x.failed&&(x.fight||x.fightNext)).length,'after won',z.filter(x=>x.rolled&&!x.failed&&(x.fight||x.fightNext)).length)}
const groups={};[...by.values()].forEach(r=>{const g=a[r[0]].run.replace(/^\d+-\d+-/,'').slice(0,10);groups[g]=(groups[g]||0)+1});console.log(JSON.stringify(groups));
left.sort((x,y)=>(x[0]*7919%997)-(y[0]*7919%997));const flat=t=>t.replace(/\s+/g,' ').trim(),key={};const parts=[[],[]];
left.forEach((r,i)=>{const id='D'+(i+1);key[id]=r;const x=a[r[0]];parts[i%2].push(`## ${id}\nPeople there: ${x.people}\nPage before: ${flat(x.before)}\nThe player wrote: ${flat(x.input)}\nJudge the part of: ${x.name}\n`)});
parts.forEach((p,i)=>fs.writeFileSync(`.run/read509/danger-${i+1}.md`,p.join('\n')));fs.writeFileSync('.run/read509/danger-key.json',JSON.stringify(key));
const kk=Object.values(k.attacks).flat().filter(i=>a[i].run==='PLAY').length;console.log('play attack rows',kk);
// first person lines
const fp=a.filter(x=>/^(I|I'm|I've)\b|\bI\b/.test(x.input.replace(/"[^"]*"/g,'')));console.log('first person acts',fp.length,'of',a.length,'play',fp.filter(x=>x.run==='PLAY').length,'of',a.filter(x=>x.run==='PLAY').length);
