// node spikes/log-behind/kinds.cjs <measures.tsv> <sample.json>: the kinds, and where the person at the new place came from
const fs=require("fs"),L=f=>fs.readFileSync(f,"utf8").trim().split(/\r?\n/).map(l=>l.split("\t")),D="spikes/log-behind/",m=f=>new Map(L(D+f).map(p=>[p[0],p]))
const names=new Map(JSON.parse(fs.readFileSync(process.argv[3])).map(r=>[r.Hash,r.Who]))
const a=m("kinds-a.tsv"),b=m("kinds-b.tsv"),key=L(D+"kinds-key.tsv"),K=new Map(L(D+"key.tsv").map(k=>[k[0],k])),by=new Map(L(process.argv[2]).map(r=>[r[0],r])),seen=new Set,c={},cache={}
let same=0;for(const[k,p,since,page]of key){if(seen.has(k))continue;seen.add(k);const x=a.get(k),y=b.get(k),kind=x[1]==y[1]?x[1]:"split";if(kind!="split")same++;c[kind]=(c[kind]||0)+1
const r=K.get(p),id=r[5],name=names.get(r[6]).toLowerCase();const[sc,sd]=r[3].split("/"),all=cache[r[2]+r[3]]??=fs.readFileSync(`I:/Repos/RPGGen/evals/runs/${r[2]}/pages.jsonl`,"utf8").trim().split("\n").map(l=>JSON.parse(l)).filter(q=>q.Scenario==sc&&String(q.Seed)==sd).map(q=>q.Page)
const has=(t)=>(t||"").toLowerCase().includes(name),first=all.find(q=>q.Number>=+since&&has(q.Narration));const from=first?(has(first.Input)?"player":has(first.Beat)?"beat":"narrator alone"):"?"
const given=first&&first.Events.some(e=>e.BeatGiven),made=all.find(q=>JSON.stringify(q.Events).includes(`"CharacterCreated":{"Id":"${id}"`))
const s=k+" "+kind+(kind=="split"?` ${x[1]}/${y[1]}`:"");console.log(s.padEnd(16),r[1],id.padEnd(24),"parted p"+since,"named again p"+(first?first.Number:"-"),"by",from,given?"EVENT":"","| made p"+(made?made.Number:"?"),"| origin",by.get(r[6])[6],"|",x[2])}
console.log(same,"of",seen.size,"alike",c)
