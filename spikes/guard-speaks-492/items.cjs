// #492: the written lines as items for obeys.fsx, and the second reader's sheet. Prints counts only. No model.
// node spikes/guard-speaks-492/items.cjs <folder with tune/blind .json, -lines.json, -sheet.md>
const fs = require('fs'), dir = process.argv[2]
const read = name => JSON.parse(fs.readFileSync(`${dir}/${name}`, 'utf8'))
const write = (name, value) => fs.writeFileSync(`${dir}/${name}`, JSON.stringify(value, null, 1))
const asks = part => read(`${part}-lines.json`).filter(line => line.asks)
const item = (line, kind) => ({ Id: line.id, Kind: kind, Input: line[kind] })
const all = (line, kinds) => kinds.filter(kind => line[kind]).map(kind => item(line, kind))
write('tune-items.json', asks('tune').flatMap(line => all(line, ['obey', 'plain', 'lie', 'mixed'])))
// Blind: from each stand-off one answer, one line that is none, and from every third a blow.
const blind = asks('blind').flatMap((line, n) => [
  item(line, n % 2 && line.plain ? 'plain' : 'obey'), item(line, n % 4 < 2 ? 'lie' : 'mixed'), ...(n % 3 === 0 ? [item(line, 'blow')] : [])])
write('blind-all.json', blind)
const pages = Object.fromEntries(fs.readFileSync(`${dir}/blind-sheet.md`, 'utf8').split(/^## /m).slice(1).map(text => [text.slice(0, 3), text.slice(3)]))
const sheet = asks('blind').map(({ id }) => {
  const own = blind.map((one, n) => ({ ...one, n })).filter(one => one.Id === id).sort((a, b) => (a.n * 7919 + 13) % 101 - (b.n * 7919 + 13) % 101)
  return `## ${id}${pages[id]}\n${own.map(one => `Line ${one.n}: ${one.Input}`).join('\n\n')}\n` })
fs.writeFileSync(`${dir}/sorter-sheet.md`, sheet.join('\n'))
console.log(blind.reduce((sums, one) => ({ ...sums, [one.Kind]: (sums[one.Kind] || 0) + 1 }), {}), read('tune-items.json').length)
