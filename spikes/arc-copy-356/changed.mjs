// #356, offline: the pages whose first answer Core applies differently (place-look-325/replay.fsx, once per build).
// Usage: node changed.mjs <head.jsonl> <new.jsonl>
import fs from "node:fs";
const read = file => fs.readFileSync(file, "utf8").split("\n").filter(Boolean).map(line => JSON.parse(line));
const [head, next] = process.argv.slice(2).map(read);
const key = value => JSON.stringify(value);
const made = event => event.CharacterCreated;
const count = { pages: 0, changed: 0, madeOnHead: 0, madeOnNew: 0, brought: 0, refusedNew: 0 };
head.forEach((before, index) => {
  if (!before.Page) return;
  count.pages++;
  const a = before.Page, b = next[index].Page;
  if (key(a.Events) === key(b.Events) && key(a.Refused) === key(b.Refused)) return;
  count.changed++;
  const names = page => page.Events.map(made).filter(Boolean).map(person => person.Id ?? person.id);
  const lost = names(a).filter(id => !names(b).includes(id));
  const moved = b.Events.filter(event => event.CharacterMoved && !a.Events.some(old => key(old) === key(event)));
  const refused = b.Refused.filter(one => !a.Refused.some(old => key(old.Op) === key(one.Op)));
  count.madeOnHead += names(a).length; count.madeOnNew += names(b).length; count.brought += moved.length; count.refusedNew += refused.length;
  console.log(before.Run, before.Scenario + "-s" + before.Seed, "p" + before.Number, "not made:", lost.join(","),
    "| brought:", moved.map(event => key(event.CharacterMoved)).join(" "), "| refused:", refused.map(one => one.Errors.join(" ")).join(" "));
});
console.log(count);
