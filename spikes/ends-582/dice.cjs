// The dice of a claim at the reeve's table ("Bram lays the pelt ... asks for the reward."), by run: every play, won or lost, paid or not.
const fs=require("fs");const R="I:/Repos/RPGGen/evals/runs/";let all={};
for(const d of fs.readdirSync(R)){if(!/^202612(29|30)/.test(d)||/blind|sheet-2|known/.test(d))continue;let f;try{f=fs.readFileSync(R+d+"/outcomes.jsonl","utf8")}catch{continue}const row=[];
for(const l of f.split("\n")){if(!l.includes("lays the pelt on the reeve"))continue;const o=JSON.parse(l);const p=(o.Pages||[])[0];if(!p||!/lays the pelt on the reeve/.test(p.Input))continue;const c=(p.Rolls||[]).find(r=>r.Checked)?.Checked;const paid=p.Events.some(e=>e.PromisePaid||e.PromiseKept),end=p.Events.some(e=>e.QuestEnded);
row.push(`${o.Id}/${o.Repeat}:${c?c.roll.Faces.join("+")+(c.success??c.passed?"w":"l"):"-"}${paid?"$":""}${end?"E":""}`);const k=c?(JSON.stringify(c).includes("true")?"won":"lost"):"no roll";const w=d<"20261230-14"?"before":"since";const a=all[w+" "+k]||=[0,0,0];a[0]++;if(paid)a[1]++;if(end)a[2]++}
if(row.length)console.log(d,row.join(" "))}
console.log("plays, paid, ended",all);
