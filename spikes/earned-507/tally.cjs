// node spikes/earned-507/tally.cjs <folder of sheets.cjs> [show] : the readers' answers beside the key. A yes needs both readers.
const fs = require("fs"), dir = process.argv[2], show = process.argv[3] == "show";
const key = fs.readFileSync(`${dir}/key.jsonl`, "utf8").split("\n").map(JSON.parse);
const answers = side => new Map([1, 2, 3, 4].flatMap(i => fs.readFileSync(`${dir}/answers-${i}${side}.txt`, "utf8").trim().split(/\r?\n/).map(line => {
  const [, c, p, told, asks] = line.match(/^(s\d+) (\d+) told=(\w+) asks=(\w+)/) || (() => { throw line })();
  return [`${c} ${p}`, { told, asks }];
})));
const a = answers("a"), b = answers("b");
const plain = s => s.toLowerCase().replace(/[^a-z]+/g, " ").trim();
const pages = key.flatMap(r => r.Pages.map(p => { const k = `${r.Case} ${p.Number}`, x = a.get(k), y = b.get(k); if (!x || !y) throw k;
  return { r, p, x, y, told: x.told == "yes" && y.told == "yes", some: x.told != "no" && y.told != "no", asks: x.asks != "no" && y.asks != "no", person: x.asks == "person" && y.asks == "person",
    either: x.asks != "no" || y.asks != "no", lost: p.Rolls.some(t => /"success":false/.test(t)), won: p.Rolls.some(t => /"success":true/.test(t)), lore: p.Kept.some(t => plain(t).includes(plain(r.Truth))) } }));
const agree = f => pages.filter(q => f(q.x) == f(q.y)).length;
console.log("pages", pages.length, "agree told", agree(q => q.told == "yes"), "asks", agree(q => q.asks != "no"), "person", agree(q => q.asks == "person"));
for (const [name, only] of [["all", () => true], ["answers aloud", r => r.Answers], ["older", r => !r.Answers]]) {
  const s = key.filter(only), of = r => pages.filter(q => q.r == r), n = f => s.filter(f).length;
  const told = r => of(r).some(q => q.told), some = r => of(r).some(q => q.some), lore = r => of(r).some(q => q.lore), asked = r => of(r).some(q => q.asks && q.p.Number > r.Earned);
  console.log(`\n${name}: ${s.length} secrets. Told ${n(told)}, only a part ${n(r => !told(r) && some(r))}, nothing ${n(r => !some(r))}. Whole in the lore ${n(lore)}; of these not told ${n(r => lore(r) && !told(r))}. Neither ${n(r => !lore(r) && !told(r))}`);
  console.log(` asked on a later page ${n(asked)}: told ${n(r => asked(r) && told(r))}; not asked ${n(r => !asked(r))}: told ${n(r => !asked(r) && told(r))}`);
  // A page asks in time when the truth is in the notes and no page before it told it.
  const due = pages.filter(q => only(q.r) && q.p.Shown && !of(q.r).some(e => e.told && e.p.Number < q.p.Number));
  const line = (label, w) => console.log(` ${label}: ${w.length} pages, told ${w.filter(q => q.told).length}, part ${w.filter(q => !q.told && q.some).length}, nothing ${w.filter(q => !q.some).length}; lore on that page ${w.filter(q => q.lore).length}, of these not told ${w.filter(q => q.lore && !q.told).length}`);
  line("shown, not told yet, asks", due.filter(q => q.asks)); line("  a person", due.filter(q => q.person)); line("  a look", due.filter(q => q.asks && !q.person)); line("shown, not told yet, does not ask", due.filter(q => !q.either));
  const ask = due.filter(q => q.asks);
  line("  asks, a roll lost, none won", ask.filter(q => q.lost && !q.won)); line("  asks, one lost, one won", ask.filter(q => q.lost && q.won)); line("  asks, all won", ask.filter(q => !q.lost && q.won)); line("  asks, no roll", ask.filter(q => !q.lost && !q.won));
  line("  asks, a reply", ask.filter(q => q.p.Replied));
  if (show && name == "all") for (const q of ask) console.log(`\n${q.r.Case} p${q.p.Number} ${q.x.told}/${q.y.told} ${q.x.asks}/${q.y.asks} lost=${q.lost} won=${q.won} lore=${q.lore} replied=${q.p.Replied} ${q.r.Run}\nTRUTH ${q.r.Truth}\nIN ${q.p.Input}\nROLLS ${q.p.Rolls.join(" ")}\nBEAT ${q.p.Beat}\nPAGE ${q.p.Page.replace(/\s+/g, " ")}`);
}
// What came of each secret, by whether a page asked for it while it was due; and the asking pages that did not tell it, by what stood in the way.
const asking = pages.filter(q => q.asks && q.p.Shown && !pages.some(e => e.r == q.r && e.told && e.p.Number < q.p.Number));
const outcome = r => { const of = pages.filter(q => q.r == r); return `${of.some(q => q.told) ? "told" : of.some(q => q.lore) ? "only the lore" : "nobody"}, ${asking.some(q => q.r == r) ? "asked" : of.some(q => q.either && q.p.Shown) ? "asked, one reader" : "not asked"}` };
const table = {}; key.forEach(r => { const o = outcome(r); table[o] = (table[o] || 0) + 1 }); console.log("\nsecrets", table);
const why = {}; asking.filter(q => !q.told).forEach(q => { const o = `${q.person ? "person" : "look"}: ${q.lost && !q.won ? "every roll lost" : q.lost ? "one roll lost" : q.won ? "rolls won" : "no roll"}${q.p.Replied ? ", somebody answered" : ""}`; why[o] = (why[o] || 0) + 1 }); console.log("asked and not told", why);
if (fs.existsSync(`${dir}/clue-answers-a.txt`)) {
  const read = s => fs.readFileSync(`${dir}/clue-answers-${s}.txt`, "utf8").trim().split(/\r?\n/).map(l => l.match(/^(s\d+)-(\d+) given=(\w+)/).slice(1));
  const x = read("a"), y = read("b"); const c = {}; x.forEach((l, i) => { if (l[1] != y[i][1]) throw l; const k = l[2] == y[i][2] ? l[2] : [l[2], y[i][2]].sort().join("/"); c[k] = (c[k] || 0) + 1 });
  const notGiven = new Set(x.filter((l, i) => l[2] == "no" && y[i][2] == "no").map(l => l[0])), notWhole = new Set(x.filter((l, i) => l[2] != "yes" && y[i][2] != "yes").map(l => l[0]));
  console.log("clues", x.length, c, "secrets with a clue both call not given", notGiven.size, "not whole", notWhole.size);
}
