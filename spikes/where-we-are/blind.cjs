// node blind.cjs pack <folder with a.jsonl b.jsonl>   writes A.md, B1.md, B2.md, C.md and key.json, in a mixed order without the scenes' ids
// node blind.cjs score <folder>                        reads r1-*.jsonl and r2-*.jsonl beside them, and settled.jsonl for the splits
const fs = require('fs'), crypto = require('crypto'), path = require('path')
const [, , mode, folder] = process.argv
const lines = file => fs.readFileSync(path.join(folder, file), 'utf8').split(/\r?\n/).filter(line => line.trim()).map(line => JSON.parse(line))
const mix = text => crypto.createHash('md5').update('readers' + text).digest('hex')
const part = { 502: 'A', 589: 'B', 493: 'C' }

if (mode === 'pack') {
    const plays = [...lines('a.jsonl'), ...lines('b.jsonl')].sort((one, two) => mix(one.Id + one.Play) < mix(two.Id + two.Play) ? -1 : 1)
    const key = {}, packs = { A: [], B: [], C: [] }, count = { A: 0, B: 0, C: 0 }
    const names = people => people.map(person => person.Name + (person.Life === 'Alive' ? '' : ` (${person.Life})`)).join(', ') || 'nobody'
    for (const play of plays) {
        const letter = part[play.Ticket], id = letter + String(++count[letter]).padStart(2, '0')
        key[id] = { Id: play.Id, Play: play.Play }
        const heroes = play.PeopleAfter.filter(person => person.Party)
        const others = play.PeopleAfter.filter(person => !person.Party)
        const met = others.filter(person => person.At === play.Ended || (play.Page + play.Before).includes(person.Name.split(' ').pop()))
        packs[letter].push(letter === 'A' ? `## ${id}\nThey stand at: ${play.Here}\nThe player: ${play.Input}\nThe place named: ${play.Asked}\n\n${play.Page}\n`
            : letter === 'B' ? `## ${id}\n**The page before** (the log had them at ${play.Here})\n\n${play.Before}\n\n**The player:** ${play.Input}\n\n**The page**\n\n${play.Page}\n\n**The log when it ends.** Party (${names(heroes)}) at: ${play.Ended}. Places it knows: ${play.Known.join(', ')}. With them: ${names(met.filter(person => person.At === play.Ended))}. Elsewhere: ${met.filter(person => person.At !== play.Ended).map(person => `${person.Name} at ${person.At}`).join(', ') || 'nobody of these pages'}.\n`
            : `## ${id}\n**Here:** ${names(play.PeopleBefore.filter(person => !person.Party && person.At === play.Here))}\n\n**The page before**\n\n${play.Before}\n\n**The player:** ${play.Input}\n\n**The page after**\n\n${play.Page}\n`)
    }
    const half = Math.ceil(packs.B.length / 2)
    for (const [name, cases] of [['A', packs.A], ['B1', packs.B.slice(0, half)], ['B2', packs.B.slice(half)], ['C', packs.C]])
        fs.writeFileSync(path.join(folder, `${name}.md`), cases.join('\n---\n\n'))
    fs.writeFileSync(path.join(folder, 'key.json'), JSON.stringify(key))
    console.log(count)
} else {
    const key = JSON.parse(fs.readFileSync(path.join(folder, 'key.json')))
    const read = who => new Map(fs.readdirSync(folder).filter(file => file.startsWith(who + '-')).flatMap(lines).map(answer => [answer.Case, answer]))
    const [one, two] = ['r1', 'r2'].map(read)
    const settled = fs.existsSync(path.join(folder, 'settled.jsonl')) ? new Map(lines('settled.jsonl').map(answer => [answer.Case, answer])) : new Map()
    const plays = new Map([...lines('a.jsonl'), ...lines('b.jsonl')].map(play => [play.Id + play.Play, play]))
    const fields = id => id[0] === 'B' ? ['Party', 'Split', 'People', 'Danger'] : ['Judge']
    const plain = value => String(value).replace(/^none$/, 'agree')
    const rows = [], open = []
    for (const [id, { Id, Play }] of Object.entries(key)) {
        const [first, second] = [one.get(id), two.get(id)], said = {}
        if (!first || !second) { open.push(`${id} not read by both`); continue }
        for (const field of fields(id)) {
            const third = settled.get(id)?.[field]
            said[field] = plain(first[field]) === plain(second[field]) ? plain(first[field]) : third ?? '?'
            if (said[field] === '?') open.push(`${id} ${Id}.${Play} ${field}: ${first[field]} | ${second[field]}\n    ${first.Words}\n    ${second.Words}`)
        }
        rows.push({ id, scene: Id, play: Play, group: plays.get(Id + Play).Group, ...said })
    }
    for (const row of rows.sort((left, right) => (left.scene + left.play).localeCompare(right.scene + right.play))) console.log(Object.values(row).join('\t'))
    console.log(`\nsplits left: ${open.length}\n${open.join('\n')}`)
}
