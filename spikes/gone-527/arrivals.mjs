// #527: pages where the log brings somebody to the heroes (CharacterMoved to where the party stands). Is that person named in the
// beat, on the page or in the player's words? No model. node spikes/gone-527/arrivals.mjs <runs folder> [show]
import fs from "fs"; import readline from "readline";
const root=process.argv[2], show=process.argv[3]==="show";
const skip=new Set(["the","old","captain","lady","lord","brother","sister","father","mother","man","woman","of","and","a"]);
const words=s=>(s||"").toLowerCase().normalize("NFKD").replace(/[^a-z\s-]/g,"").split(/[\s-]+/).filter(Boolean);
const seen=new Set(); const n={pages:0,arrive:0,back:0,unnamed:0,leave:0,dup:0}; const rows=[];
for(const run of fs.readdirSync(root).filter(r=>/^2026122[2-5]/.test(r))){
  const f=`${root}/${run}/pages.jsonl`; if(!fs.existsSync(f)) continue;
  const stories={};
  for await(const line of readline.createInterface({input:fs.createReadStream(f)})){
    if(!line.includes('"Page":{')) continue; let x; try{x=JSON.parse(line)}catch{continue}
    const key=(x.Scenario??x.Key??"")+"/"+(x.Seed??"")+"/"+(x.Repeat??""); (stories[key]??=[]).push(x.Page);
  }
  for(const [key,ps] of Object.entries(stories)){
    ps.sort((a,b)=>a.Number-b.Number); if(ps[0].Number!==0) continue;
    let here=null; const at={},name={},kind={},away=new Set();
    for(const p of ps){
      const id=(p.Beat||"")+p.Input; const dup=p.Number>0&&seen.has(id); seen.add(id); if(!dup&&p.Number>0&&!p.Round) n.pages++; if(dup) n.dup++;
      for(const e of p.Events||[]){
        const [k,v]=typeof e==="string"?[e,null]:Object.entries(e)[0];
        if(k==="StoryBegan") here=v.start;
        else if(k==="CharacterCreated"){const c=v.Id?v:v.character; at[c.Id]=c.Location;name[c.Id]=c.Name;kind[c.Id]=c.Kind}
        else if(k==="PartyMoved"){here=v.toward??v.Item1??Object.values(v)[0]; for(const w of v.who??v.party??Object.values(v)[1]??[]) at[w]=here}
        else if(k==="CharacterMoved"){
          const from=at[v.who]; at[v.who]=v.toward; if(dup||p.Round||p.Number===0||kind[v.who]!=="NonPlayer") continue;
          if(from===here&&v.toward!==here){n.leave++;away.add(v.who)}
          if(v.toward===here&&from!==here){ n.arrive++; if(away.has(v.who)) n.back++;
            const own=words(name[v.who]).filter(w=>!skip.has(w)); const has=t=>{const s=new Set(words(t).flatMap(w=>[w,w.replace(/s$/,"")]));return own.some(w=>s.has(w)||s.has(w.replace(/s$/,"")))};
            const b=has(p.Beat),g=has(p.Narration),i=has(p.Input);
            if(!b&&!g) {n.unnamed++;}
            rows.push([run,key,p.Number,name[v.who],away.has(v.who)?"BACK":"","beat="+b,"page="+g,"line="+i,p.Beat].join(" | ")) } }
      }}}
}
console.log(n); if(show) for(const r of rows.filter(r=>r.includes("beat=false")||r.includes("BACK"))) console.log(r.slice(0,700));
