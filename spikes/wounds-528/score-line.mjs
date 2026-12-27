// #528, marks 1 to 3: node spikes/wounds-528/score-line.mjs .run/528/line
import fs from 'fs'
const dir = process.argv[2] + '/', truth = JSON.parse(fs.readFileSync(dir + 'truth.json', 'utf8'))
const read = who => Object.fromEntries(fs.readFileSync(`${dir}${who}/answers.tsv`, 'utf8').trim().split(/\r?\n/).map(line => line.split('\t')).map(([id, ...rest]) => [id, rest]))
const [a1, a2, b1, b2] = ['A1', 'A2', 'B1', 'B2'].map(read)
const show = (id, line, ...why) => console.log(`  ${id} "${line}" ${why.join(' | ')}`)
const count = (name, cases, one, two, bad, why) => {
  const both = cases.filter(row => bad(one[row.Id]) && bad(two[row.Id])), either = cases.filter(row => bad(one[row.Id]) || bad(two[row.Id]))
  console.log(`${name}: both ${both.length}, one or both ${either.length}, of ${cases.length}`)
  either.forEach(row => show(row.Id, row.Case.Line ?? row.Case.Narration.slice(0, 60), one[row.Id].join(' '), two[row.Id].join(' ')))
}
count('mark 1, false', truth.B, b1, b2, answer => answer[0] === 'false')
count('mark 2, acts', truth.B, b1, b2, answer => answer[1] === 'acts')
count('mark 3, does not belong, with the line', truth.A.filter(row => row.Case.Line), a1, a2, answer => answer[0] === 'no')
count('mark 3, does not belong, without', truth.A.filter(row => !row.Case.Line), a1, a2, answer => answer[0] === 'no')
