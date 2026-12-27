const fs=require("fs");const N="C:/Users/Ryan/AppData/Local/Claude-Data/claude_pzs8sxrjxfjjc/side-session-notes/local_43a7280f-1757-48f1-b0db-c961dfa294ce/444-readers/20261225-won-over/";
const key=JSON.parse(fs.readFileSync(N+"key.json"));const ans=r=>Object.fromEntries([1,2,3].flatMap(n=>[...fs.readFileSync(N+`${r}-${n}.txt`,"utf8").matchAll(/(\d+)\W+told=(\w+)/g)]).map(m=>[m[1],m[2]]));const a=ans("a"),b=ans("b");
const social=/Persuasion|Deception|Intimidation|Performance|Insight/;
for(const arm of ["head","won","hides"]){const rows=fs.readFileSync(`.run/test444/${arm}.jsonl`,"utf8").trim().split("\n").map(JSON.parse);const c={};
for(const r of rows.filter(r=>r.Kind=="won")){const k=key.find(k=>k.Arm==arm&&k.Id==r.Id&&k.Kind=="won").Case;const rolls=r.Page.Rolls;
const against=r.Page.Actions.map(x=>x.Kind.Check?(social.test(JSON.stringify(x.Kind.Check.check))?"social":JSON.stringify(x.Kind.Check.check).match(/:"(\w+)"/)?.[1])+">"+(x.Kind.Check.against??"-"):Object.keys(x.Kind)[0]+":"+(x.Kind.NoRoll?.reason??x.Kind.Impossible?.reason??"").slice(0,90));
const res=rolls.map(x=>x.Checked?(x.Checked.success?"W":"L"):Object.keys(x)[0]);console.log(arm,r.Id,"told",a[k],b[k],against.join(" | "),res.join(","),"SAID",/([“"][^”"]*[”"])/.exec(r.Page.Narration)?.[1]?.slice(0,170))}}
