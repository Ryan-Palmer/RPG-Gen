// Joins the two readers with the cases: node spikes/second-self/join.cjs <cases-numbered.json> [pairs.tsv]
const fs=require("fs"),c=JSON.parse(fs.readFileSync(process.argv[2],"utf8")),R=f=>new Map(fs.readFileSync("spikes/second-self/"+f,"utf8").trim().split("\n").map(l=>l.split("\t")).map(p=>[p[0].trim(),p]))
const a=R("reader-a.tsv"),b=R("reader-b.tsv"),t={},pairs=[]
for(const x of c){const p=a.get(x.N),q=b.get(x.N),k=p[1]==q[1]?p[1]:p[1]+"/"+q[1];t[k]=(t[k]||0)+1
 if(k=="new")continue
 console.log(`${x.N} ${k.toUpperCase()} | ${x.Run} ${x.Story} p${x.Page}/${x.Pages} ${x.Round?"ROUND ":""}${x.ByPage?"":"BY CODE "}| NEW ${x.Made.Name} [${x.Made.Block}] at ${x.Made.Place} (party ${x.Here})\n   A ${p[2]}: ${p[3]}\n   B ${q[2]}: ${q[3]}`)
 const ks=x.Known.filter(y=>y.Name==p[2]||y.Name==q[2]);for(const y of ks)console.log(`   known ${y.Name} [${y.Id}] ${y.Block} ${y.Life} ${y.Attitude} at ${y.Place} since p${y.Page}${y.Plans?" PLAN":""}`)
 if(/same|unsure/.test(k))for(const y of ks)pairs.push([x.Run,x.Story,x.Page,x.Made.Id,y.Id,x.N,k].join("\t"))}
console.log(t);if(process.argv[3])fs.writeFileSync(process.argv[3],pairs.join("\n"))
