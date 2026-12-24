// #382: a sample of saved refused acts for blind readers. node sample.mjs <refused.tsv> <out folder> <count>
// Readers get pages.md (the player's words and the page); why.tsv holds the true reasons and stays with me.
import fs from 'fs'
const [, , tsv, out, count] = process.argv
let seed = 382
const random = () => (seed = (seed * 1103515245 + 12345) % 2147483648) / 2147483648
const seen = new Set()
const rows = fs.readFileSync(tsv, 'utf8').trim().split(/\r?\n/).map(l => l.split('\t'))
  .filter(r => r[0] !== 'actor down or dead' && r[0] !== "not the party's act")
  .filter(r => { const k = r[6]; if (seen.has(k)) return false; seen.add(k); return true })
console.log('distinct lines with a refusal', rows.length)
const picked = rows.map(r => [random(), r]).sort((a, b) => a[0] - b[0]).slice(0, +count).map(x => x[1])
fs.mkdirSync(out, { recursive: true })
fs.writeFileSync(`${out}/pages.md`, picked.map((r, i) => `## ${i + 1}\nHERO: ${r[4]}\nPLAYER: ${r[6]}\nPAGE: ${r[8]}\n`).join('\n'))
fs.writeFileSync(`${out}/why.tsv`, picked.map((r, i) => [i + 1, r[0], r[4], r[5], r[1], r[2], r[3]].join('\t')).join('\n') + '\n')
