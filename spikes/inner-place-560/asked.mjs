// #560, part 2: each time played stories asked the part question, from their calls.jsonl. node asked.mjs <runs folder> <run>... Prints ids, names and odds.
import fs from 'fs';const [,,root,...runs]=process.argv;
for(const run of runs)for(const story of fs.readdirSync(`${root}/${run}/stories`)){
 const calls=fs.readFileSync(`${root}/${run}/stories/${story}/calls.jsonl`,'utf8').trim().split('\n').map(l=>JSON.parse(l)).filter(c=>c.Stage==='partcheck');
 for(const c of calls)console.log(JSON.stringify({run,page:c.Number,made:c.Question.match(/What is (.*)\?/)?.[1],odds:c.Odds,seconds:c.Seconds}))}
