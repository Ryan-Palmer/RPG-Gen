// Which spec files each group of browser tests runs (#299), for scripts/test.ps1 and CI:
//   node tests/e2e/groups.mjs <group, from 1> <groups>
// prints that group's files, one Playwright file filter a line. Every *.spec.ts in this folder is in exactly one group.
// The groups are evened out by the seconds each file took. These only steer the balance: a file that is missing here
// still runs, and counts as `unknown`. Refresh them from the times Playwright's list reporter prints.
import { readdirSync } from "node:fs";
import path from "node:path";
import { fileURLToPath } from "node:url";

const seconds = {
  "book.spec.ts": 91,
  "form-read.spec.ts": 25,
  "companion.spec.ts": 78,
  "music.spec.ts": 76,
  "trade.spec.ts": 66,
  "web-walk.spec.ts": 60,
  "web-walk-2.spec.ts": 60,
  "review.spec.ts": 59,
  "fight.spec.ts": 54,
  "quick-reader.spec.ts": 46,
  "sequel.spec.ts": 46,
  "dictation.spec.ts": 46,
  "chapters.spec.ts": 40,
  "layout.spec.ts": 34,
  "ask.spec.ts": 34,
  "builder.spec.ts": 32,
  "voice.spec.ts": 30,
  "stale-tab.spec.ts": 29,
  "ended.spec.ts": 23,
  "screen.spec.ts": 18,
  "map.spec.ts": 17,
  "previously.spec.ts": 16,
  "reach.spec.ts": 13,
  "commands.spec.ts": 11,
  "suggest.spec.ts": 11,
  "characters.spec.ts": 10,
  "covers.spec.ts": 9,
  "chronicle.spec.ts": 8,
  "page-read.spec.ts": 140,
  "walk.spec.ts": 20,
  "ready.spec.ts": 4,
  "surprise.spec.ts": 4,
  "no-thoughts.spec.ts": 12,
  "famous.spec.ts": 4,
  "campaign.spec.ts": 4,
  "breakdowns.spec.ts": 8,
  "cold-start.spec.ts": 40,
  "damaged.spec.ts": 6,
  "bind.spec.ts": 3,
  "fork.spec.ts": 2,
  "origin.spec.ts": 1,
  "voices.spec.ts": 30,
  "delete.spec.ts": 8,
  "roll-card.spec.ts": 20,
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
