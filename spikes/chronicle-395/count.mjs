// #395: the two readers' false sentences by arm and form, once the key is opened.
//   node spikes/chronicle-395/count.mjs <readers folder> <key.json>
import fs from 'node:fs'
const [folder, keyFile] = process.argv.slice(2)
const key = JSON.parse(fs.readFileSync(keyFile, 'utf8'))
const readers = Object.fromEntries(['A', 'B'].map(name =>
  [name, Object.assign({}, ...[1, 2, 3].map(part => JSON.parse(fs.readFileSync(`${folder}/${name}${part}.json`, 'utf8'))))]))
const place = (story, id) => { const { arm, kinds } = key[story][id[0]]; return { arm, kind: kinds[+id.slice(1) - 1] ?? 'MISSING' } }
const marked = {}
for (const [name, answers] of Object.entries(readers)) {
  const tally = {}
  for (const story of Object.keys(key)) {
    if (!answers[story]) { console.log('MISSING', name, story); continue }
    for (const letter of 'XY') if (answers[story].read?.[letter] !== key[story][letter].kinds.length) console.log('read count differs', name, story, letter, answers[story].read?.[letter], key[story][letter].kinds.length)
    for (const verdict of ['false', 'unsure']) for (const [id, why] of Object.entries(answers[story][verdict] ?? {})) {
      const { arm, kind } = place(story, id)
      for (const cell of [`${arm} ${verdict}`, `${arm} ${verdict} ${kind}`]) tally[cell] = (tally[cell] ?? 0) + 1
      ;((marked[`${story} ${id} ${arm} ${kind}`] ??= {})[name] = `${verdict}: ${why}`)
    }
  }
  console.log(name, Object.fromEntries(Object.entries(tally).sort()))
}
for (const [where, by] of Object.entries(marked)) console.log(where, '\n   A', by.A ?? '-', '\n   B', by.B ?? '-')
