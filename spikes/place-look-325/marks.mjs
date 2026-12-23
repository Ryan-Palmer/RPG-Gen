// #325, read-only: on saved dev runs, the marks' numbers per run and how many pages have "news" only through a fact or lore
// that the repair of a place's look added. Usage: node marks.mjs <runs folder> <run> [<run> ...]
import fs from "node:fs"; import path from "node:path";
const [root, ...runs] = process.argv.slice(2);
const kind = x => (typeof x === "string" ? x : Object.keys(x)[0]);
const news = new Set(["CharacterCreated", "ItemCreated", "LocationCreated", "ExitAdded", "CharacterMoved", "PartyMoved", "ItemTransferred", "ItemDestroyed", "Damaged", "LifeChanged", "AttitudeChanged", "FactSet", "LoreAdded", "QuestStarted", "QuestUpdated", "QuestEnded", "PromiseMade", "XpGained", "LevelGained", "FightBegan", "CombatantJoined", "FightEnded", "CompanionJoined", "CompanionLeft"]);
const place = r => /^a place keeps its description/.test(r.Errors[0]);
const grams = text => { const w = text.toLowerCase().match(/[a-z']+/g) ?? []; return new Set(w.slice(4).map((_, i) => w.slice(i, i + 5).join(" "))); };
for (const run of runs) {
  const stories = {}; for (const line of fs.readFileSync(path.join(root, run, "pages.jsonl"), "utf8").split("\n").filter(Boolean)) { const s = JSON.parse(line); (stories[s.Scenario + s.Seed] ??= []).push(s.Page); }
  const t = { pages: 0, repairs: 0, placeOnly: 0, idleDropped: 0, newsOnlyFromRepair: 0, repeatedBeats: 0, tags: 0, facts: 0 };
  for (const pages of Object.values(stories)) pages.sort((a, b) => a.Number - b.Number).forEach((p, i) => {
    if (!i) return; t.pages++; t.idleDropped += p.Timings.idledropped ?? 0;
    t.tags += p.Events.filter(e => kind(e) === "TagSet").length; t.facts += p.Events.filter(e => kind(e) === "FactSet").length;
    const own = grams(p.Beat); if (pages.slice(Math.max(0, i - 3), i).some(q => [...grams(q.Beat)].some(g => own.has(g)))) t.repeatedBeats++;
    if (!p.Repaired) return; t.repairs++; if (!p.FirstRejected.every(place)) return; t.placeOnly++;
    const first = p.FirstOps.filter(o => ["SetFact", "AddLore"].includes(kind(o))).length;
    const told = p.Events.filter(e => news.has(kind(e))); if (told.length && !first && told.every(e => ["FactSet", "LoreAdded"].includes(kind(e)))) t.newsOnlyFromRepair++;
  });
  console.log(run, JSON.stringify(t));
}
