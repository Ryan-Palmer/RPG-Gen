// Which spec files each group of browser tests runs (#299), for scripts/test.ps1 and CI:
//   node tests/e2e/groups.mjs <group, from 1> <groups>
// prints that group's files, one Playwright file filter a line. Every *.spec.ts in this folder is in exactly one group.
// The groups are evened out by the seconds each file took. These only steer the balance: a file that is missing here
// still runs, and counts as `unknown`. Refresh them from the times Playwright's list reporter prints.
import { readdirSync } from "node:fs";
import path from "node:path";
import { fileURLToPath } from "node:url";

const seconds = {
  "companion.spec.ts": 107,
  "trade.spec.ts": 104,
  "music.spec.ts": 135,
  "book.spec.ts": 88,
  "sequel.spec.ts": 71,
  "review.spec.ts": 70,
  "ended.spec.ts": 41,
  "stale-tab.spec.ts": 39,
  "chapters.spec.ts": 38,
  "dictation.spec.ts": 38,
  "voice.spec.ts": 37,
  "quick-reader.spec.ts": 36,
  "ask.spec.ts": 34,
  "builder.spec.ts": 32,
  "layout.spec.ts": 31,
  "fight.spec.ts": 27,
  "reach.spec.ts": 25,
  "map.spec.ts": 17,
  "screen.spec.ts": 15,
  "previously.spec.ts": 14,
  "suggest.spec.ts": 13,
  "commands.spec.ts": 10,
  "chronicle.spec.ts": 10,
  "characters.spec.ts": 9,
  "covers.spec.ts": 8,
  "ready.spec.ts": 5,
  "bind.spec.ts": 2,
  "fork.spec.ts": 1,
  "origin.spec.ts": 1,
};
const unknown = 30;

const [group, count] = process.argv.slice(2).map(Number);
const files = readdirSync(path.dirname(fileURLToPath(import.meta.url))).filter((file) => file.endsWith(".spec.ts"));

// A group with no files would hand Playwright no filter, and so every test.
if (!(Number.isInteger(group) && Number.isInteger(count) && group >= 1 && group <= count && count <= files.length)) {
  console.error(`usage: node groups.mjs <group, from 1> <groups, at most ${files.length}>`);
  process.exit(2);
}

// The longest file first, each to the group with the least so far.
const groups = Array.from({ length: count }, () => ({ total: 0, files: [] }));
const cost = (file) => seconds[file] ?? unknown;
for (const file of files.sort((left, right) => cost(right) - cost(left) || left.localeCompare(right))) {
  const lightest = groups.reduce((least, next) => (next.total < least.total ? next : least));
  lightest.total += cost(file);
  lightest.files.push(file);
}

// Anchored on the separator, so that no file's filter also picks a longer name ending the same way.
for (const file of groups[group - 1].files) console.log(`[\\\\/]${file.replaceAll(".", "\\.")}$`);
