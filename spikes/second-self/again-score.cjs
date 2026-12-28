// node spikes/second-self/again-score.cjs <names.json> <reader a> <reader b>: the rule beside the readers
const fs=require("fs"),R=f=>new Map(fs.readFileSync("spikes/second-self/"+f,"utf8").trim().split("\n").map(l=>l.split("\t")).map(p=>[p[0].trim(),p])),c=JSON.parse(fs.readFileSync(process.argv[2],"utf8")),a=R(process.argv[3]),b=R(process.argv[4]),t={}
for(const x of c){const p=a.get(x.N),q=b.get(x.N),k=p[1]==q[1]?p[1]:p[1]+"/"+q[1],w=x.Rule?"FIRES":"quiet";t[w+" "+k]=(t[w+" "+k]||0)+1
 console.log(w,k,x.N,x.Run.slice(6),x.Story,"p"+x.Page,x.Round?"round":"",x.Made.Name,`[${x.Made.Block}] ${x.Made.Attitude} at ${x.Made.Place} | party ${x.Here} | known`,x.Twins.map(y=>`[${y.Block}] ${y.Attitude} ${y.Place} p${y.Page}${y.Plans?" PLAN":""}`).join("; "),"|",p[3],"|",q[3])}
console.log(t)
