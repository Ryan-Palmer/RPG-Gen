// Which sign in code tells that the person is with the heroes? node spikes/log-behind/signs.cjs <measures.tsv>
const fs=require("fs"),L=f=>fs.readFileSync(f,"utf8").trim().split(/\r?\n/).map(l=>l.split("\t")),D="spikes/log-behind/",m=f=>new Map(L(D+f).map(p=>[p[0],p]))
const by=new Map(L(process.argv[2]).map(r=>[r[0],r])),a=m("reader-a.tsv"),b=m("reader-b.tsv")
const rows=L(D+"key.tsv").map(k=>({kind:k[1],page:+k[4],where:a.get(k[0])[1]==b.get(k[0])[1]?a.get(k[0])[1]:"split",x:by.get(k[6])}))
const t=(name,f)=>{const s=rows.filter(f);console.log(name.padEnd(62),"with",s.filter(r=>r.where=="WITH").length,"of",s.length,"apart",s.filter(r=>r.where=="APART").length)}
for(const k of["MOVE","AWAY"]){const K=r=>r.kind==k;t(k,K);t(k+" named on the page",r=>K(r)&&r.x[8]=="True");t(k+" named outside speech",r=>K(r)&&r.x[17]=="True");t(k+" named only in speech",r=>K(r)&&r.x[8]=="True"&&r.x[17]=="False");t(k+" named in beat or summary",r=>K(r)&&r.x[18]=="True");t(k+" outside speech and in beat or summary",r=>K(r)&&r.x[17]=="True"&&r.x[18]=="True")
t(k+" named two pages running",r=>K(r)&&+r.x[14]>=2);t(k+" three pages running",r=>K(r)&&+r.x[14]>=3)}
for(const o of["party moved by the answer","party entered a new place","never together","person moved"])t("AWAY "+o+", outside speech",r=>r.kind=="AWAY"&&r.x[6]==o&&r.x[17]=="True")
for(const g of[0,1,2,3,9])t("AWAY parted "+(g==9?"4+":g)+" pages ago, outside speech",r=>r.kind=="AWAY"&&r.x[17]=="True"&&(g==9?r.page-r.x[16]>=4:r.page-r.x[16]==g))
