// #368: which mechanism each told row (P, W) belongs to, set by hand from the settled rows; counts them.
// node spikes/long-read-368/kinds.mjs <digest folder>. The number is the row's place in its story's settled.json.
import fs from 'fs'
const root = process.argv[2]
const names = {
  A: "the player's line names a thing or a state that is not so, and it is told as true",
  B: 'a dead or unconscious hero or foe acts, or a stable one is called dead',
  C: 'a move op is missing, wrong or moves everybody when one went',
  D: 'a threat or person with no record of coming or going arrives or leaves again',
  E: 'a thing dropped, thrown, taken or given is not put on record, or the wrong thing is',
  F: 'a fact, condition or tag outlives its truth, or a change of state was never set',
  G: 'the beat goes against what the Resolver was shown',
  N: "the storyteller's own words go against the beat, the lists or themselves",
  H: "a detail that only an earlier page's words hold",
  I: 'a place, person or creature is made twice, or one of several is refused as a double',
  J: 'code answers wrongly that somebody has no such thing, or readies the wrong one',
}
const kinds = `
R01 2C 3C 5N 7C 9G 10F 11A | R02 1A 2A 4E 6I 7N 8A 9C 10E 12F 13A 14E | R03 1G 2A 3F 4D 5C 6C 8G
R04 2N 3H 5E 6B 7B 11H | R05 1H 2G 3H 4H 5G 7C 8H 9I 12E 13C 14C | R06 1G 2C 3G 4N | R07 1G 4C 5G
R08 1H 2E 3C 4H 5C | R09 1C 5N 7G | R10 2A 3C | R11 1G 2H 4N | R12 1H 3D 5N | R13 1J 2C 4G | R14 1G 3F
R15 1G 3G 4H 5F 7A 8E 9F | R16 1H 2C 3C 4N 5E 6I 7H 9E 10C 13C 15F 16E 18F
R17 1H 2N 3H 4B 5G 6G 8C 9G 10C 11H 12H 13G 14H 15H | R18 1A 2G 3A 4I 5G 6N 8B 10B 11E 12E 13G 14H
R19 1C 2A 3F 4A 5D 6D 7A 8N | R20 1A 2E 3E 5E 6E 7B 8A 9C 10H 11I 12B | R21 1C 2J 3F 4E 5G 6F 10A
R22 1A 2N 4E 6J | R23 1D 2C 3F 5A 6G 7E 8A 10N 12E 13A | R24 4H 6F 7J 8G 10E 11F
R25 2E 3I 4D 5G 6D 8A 9F 10E 11A 12N | R26 1J 3E 4B 7B 9D 10D 11D | R27 1J 2A 3A 4G 9E`
const rows = kinds.split(/[|\n]/).filter(s => s.trim()).flatMap(s => {
  const [story, ...marks] = s.trim().split(/\s+/)
  const settled = JSON.parse(fs.readFileSync(`${root}/${story}/settled.json`, 'utf8'))
  const told = settled.map((r, i) => ({ ...r, i: i + 1 })).filter(r => r.Kept && r.Type !== 'M')
  if (told.map(r => r.i).join() !== marks.map(m => parseInt(m)).join()) console.log('mismatch', story, told.map(r => r.i).join())
  return marks.map(m => ({ story, kind: m.slice(-1), ...settled[parseInt(m) - 1] }))
})
console.log('| | rows | weight 2-3 | stories |')
for (const [k, name] of Object.entries(names).map(([k, n]) => [k, n]).sort((a, b) => rows.filter(r => r.kind === b[0]).length - rows.filter(r => r.kind === a[0]).length)) {
  const mine = rows.filter(r => r.kind === k)
  console.log(`| ${k} ${name} | ${mine.length} | ${mine.filter(r => r.Weight > 1).length} | ${new Set(mine.map(r => r.story)).size} |`)
}
console.log(rows.length)
