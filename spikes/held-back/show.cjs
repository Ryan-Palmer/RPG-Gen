// node show.cjs <out.jsonl> : each page with the note the Resolver was given.
const l=require("fs").readFileSync(process.argv[2],"utf8").trim().split("\n").map(JSON.parse);
for(const x of l)console.log(`${x.Person} ${x.Key} found=${x.Found} ${x.Failed} broken=${x.Broken.length}\n   IN ${x.Page.Input}\n   NOTE ${x.Note.trim().replace(/\n/g," | ").slice(90)}\n   PAGE ${x.Page.Narration.replace(/\s+/g," ")}`);
