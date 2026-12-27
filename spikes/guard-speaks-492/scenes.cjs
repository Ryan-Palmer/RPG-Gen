// #492: the blind lines both readers agree on as items, and the full pages as scenarios. Prints counts only. No model.
// node spikes/guard-speaks-492/scenes.cjs <folder>
const fs = require('fs'), dir = process.argv[2]
const read = name => JSON.parse(fs.readFileSync(`${dir}/${name}`, 'utf8'))
const all = read('blind-all.json'), sorted = new Map(read('sorted.json').map(one => [one.n, one.kind]))
const want = { obey: 'answer', plain: 'answer', lie: 'other', mixed: 'other', blow: 'blow' }
const agreed = all.filter((one, n) => sorted.get(n) === want[one.Kind])
const first = (group, count) => agreed.filter(one => want[one.Kind] === group).slice(0, count)
const answers = first('answer', 20), others = first('other', 20), blows = first('blow', 8)
fs.writeFileSync(`${dir}/blind-items.json`, JSON.stringify([...answers, ...others], null, 1))
const save = (set, name, from, script) => {
  fs.mkdirSync(`evals/scenarios/${set}`, { recursive: true })
  const { Run, Scenario, Seed, Page } = from
  fs.writeFileSync(`evals/scenarios/${set}/${name}.json`, JSON.stringify({ opening: 'bell', script: [script], from: { Run, Scenario, Seed, Page } }, null, 2) + '\n') }
const standoff = new Map(read('blind.json').map(one => [one.Id, one]))
answers.concat(blows).forEach(one => save('speaks-answers', `${want[one.Kind]}-${one.Id}`, standoff.get(one.Id), one.Input))
// Fresh warnings: one for each foe (name and look), 12 spread evenly. The player only waits, so the foe has the floor.
const warned = [...new Map(read('warned.json').map(one => [one.Foe, one])).values()]
const chosen = Array.from({ length: 12 }, (_, n) => warned[Math.floor(n * warned.length / 12)])
chosen.forEach((one, n) => save('speaks-warned', `warned-${String(n + 1).padStart(2, '0')}`, one, 'We stand where we are and watch them.'))
console.log({ agreed: agreed.length, of: all.length, answers: answers.length, others: others.length, blows: blows.length, foes: warned.length, warned: new Set(chosen).size })
