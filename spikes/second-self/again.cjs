// THE RULE UNDER TEST, fixed before the cases of 24 to 26 December were read:
//   the page's answer makes a being, off a round page; exactly one living being of that name is known (nameKey: "the" and a number left out), not
//   made on the same page, and it stands in ANOTHER place than the new one -> it is the same being, and comes.
//   node spikes/second-self/again.cjs <cases.json> <out.json> <before this run stamp>      the cases with the name of a living one
const fs=require("fs"),[,,from,out,until]=process.argv
const key=n=>n.toLowerCase().replace(/^(the|an?) /,"").replace(/ \d+$/,"").trim()
const c=JSON.parse(fs.readFileSync(from,"utf8")).filter(x=>x.Run<until&&x.ByPage)
const some=c.map(x=>({...x,Twins:x.Known.filter(k=>k.Life!="Dead"&&k.Page!=x.Page&&key(k.Name)==key(x.Made.Name))})).filter(x=>x.Twins.length)
for(const x of some)x.Rule=!x.Round&&x.Twins.length==1&&x.Twins[0].Place!=x.Made.Place
fs.writeFileSync(out,JSON.stringify(some));console.log("beings made by a page",c.length,"with a living namesake",some.length,"the rule fires on",some.filter(x=>x.Rule).length)
