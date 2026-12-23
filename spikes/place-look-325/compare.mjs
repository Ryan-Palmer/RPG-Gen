// #325, offline: head's replay against new's (replay.fsx). Usage: node compare.mjs <head.jsonl> <new.jsonl>
import fs from "node:fs";
const read = file => fs.readFileSync(file, "utf8").split("\n").filter(Boolean).map(line => JSON.parse(line));
const [head, next] = process.argv.slice(2).map(read);
const J = JSON.stringify, kind = op => Object.keys(op)[0];
const bump = (table, key, by = 1) => (table[key] = (table[key] ?? 0) + by);
const placeLook = r => kind(r.Op) === "UpdateDescription" && r.Errors.some(e => e.startsWith("a place keeps its description"));
const denied = r => r.Errors.some(e => /; leave the [A-Za-z]+ out$/.test(e));
if (head.length !== next.length) throw new Error("not the same pages");
const t = { pages: 0, restPages: 0, restRepaired: 0, unread: 0, acceptedDiffer: 0, eventsDiffer: 0, worldDiffer: 0, refusedDiffer: 0,
  repaired: 0, placeOnly: 0, placeOnlyStillRepaired: 0, repairLeft: 0 }, dropped = {}, left = {};
head.forEach((h, i) => {
  const n = next[i];
  if (h.Unread) return t.unread++;
  if (h.Rest) { t.restPages++; if (h.Repaired) t.restRepaired++; return; }
  t.pages++; const a = h.Page, b = n.Page;
  if (J(a.Accepted) !== J(b.Accepted)) t.acceptedDiffer++;
  if (J(a.Events) !== J(b.Events)) t.eventsDiffer++;
  if (a.World !== b.World) t.worldDiffer++;
  if (J(a.Refused.map(r => J(r.Op)).sort()) !== J([...b.Refused.map(r => J(r.Op)), ...b.Dropped.map(J)].sort())) t.refusedDiffer++;
  for (const op of b.Dropped) bump(dropped, kind(op));
  if (!a.Repaired) return;
  // What the page was repaired for as saved, less what new drops. A refusal by the page's own denials is never dropped.
  t.repaired++; const gone = b.Dropped.map(J);
  const still = a.Saved.filter(r => { const at = gone.indexOf(J(r.Op)); if (at < 0 || denied(r)) return true; gone.splice(at, 1); return false; });
  const only = a.Saved.every(placeLook); if (only) t.placeOnly++;
  if (still.length) { t.repairLeft++; if (only) t.placeOnlyStillRepaired++; for (const k of new Set(still.map(r => kind(r.Op) + ": " + r.Errors[0].replace(/'[^']*'/g, "'...'").replace(/\b[A-Z][\w']*( [A-Z][\w']*)*/g, "N").slice(0, 60)))) bump(left, k); }
});
console.log(t, "dropped", dropped);
for (const [k, v] of Object.entries(left).sort((x, y) => y[1] - x[1])) console.log(String(v).padStart(4), k);
