// #502 step 1: the frozen set from the cases and the readers. node set.cjs <work folder>  -> set.json (what the model may see), labels.json, near.json
const fs=require('fs'),R=process.argv[2]+'/',D=__dirname+'/';const T=f=>new Map(fs.readFileSync(R+f,'utf8').trim().split(/\r?\n/).map(l=>l.trim().split('\t')));const [a,b,c]=['r1.tsv','r2.tsv','r3.tsv'].map(T);
const J=f=>JSON.parse(fs.readFileSync(f,'utf8'));const fresh=J(R+'cases.json'),spent=J(R+'spent.json');const moves={},set=[];
for(const [from,xs] of [['fresh',fresh],['spent',spent]])for(const x of xs){const p=a.get(x.Id),q=b.get(x.Id);const label=(p==='D')===(q==='D')?p:c.get(x.Id);moves[x.Id]={label,from,input:x.Input,here:x.Here,there:x.There,known:x.Known};set.push({Id:x.Id,Input:x.Input,Here:x.Here,HereIs:x.HereIs,There:x.There,ThereIs:x.ThereIs})}
set.sort((x,y)=>x.Id<y.Id?-1:1);
const src=fs.readFileSync('src/RPGGen.Engine/Samples.fs','utf8'),at={compass:'Cliff Foot',bell:"Saint Orla's Steps",greyhollow:'The Broken Gate'},is=n=>src.match(new RegExp(`StartName = "${n}"\\s*StartDescription =\\s*"([^"]+)"`))[1];
const near={},ns=[];J('spikes/missing-place-484/lines-2.json').lines.forEach((l,i)=>{if(l.kind==='told')return;const Id='n'+i;near[Id]=l.kind;ns.push({Id,Place:l.place,Input:l.line,Here:at[l.opening],HereIs:is(at[l.opening])})});
const w=(f,x)=>fs.writeFileSync(D+f,JSON.stringify(x,null,1)+'\n');w('set.json',set);w('near.json',ns);w('labels.json',{moves,near});
const n={};for(const m of Object.values(moves)){const k=m.from+' '+m.label;n[k]=(n[k]??0)+1}console.log(n,'near',ns.length);
