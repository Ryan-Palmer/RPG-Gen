// #395: blind packets for the readers who count false sentences: each story's pages, then the last entry of each arm as
// numbered sentences, under the names X and Y (which arm is which is in the key, not in the packet).
//   node spikes/chronicle-395/packets.mjs <runs folder> <prefix> <out folder>
import fs from 'node:fs'
import path from 'node:path'
import { createHash } from 'node:crypto'

const [runs, prefix, out] = process.argv.slice(2)
const load = arm => {
  const stories = {}
  for (const line of fs.readFileSync(path.join(runs, `${prefix}-${arm}`, 'pages.jsonl'), 'utf8').trim().split('\n')) {
    const saved = JSON.parse(line)
    ;(stories[saved.Scenario] ??= []).push(saved.Page)
  }
  return stories
}
const sentences = text => text.trim().split(/(?<=[.!?]["'’”]?)\s+(?=["'‘“]?[A-Z])/)
const arms = { head: load('head'), new: load('new') }
const key = {}
fs.mkdirSync(out, { recursive: true })

for (const story of Object.keys(arms.head)) {
  const pages = arms.head[story]
  const names = {}
  const lines = []
  for (const page of pages) {
    const moves = []
    for (const event of page.Events) {
      if (event.LocationCreated) names[event.LocationCreated.Id] = event.LocationCreated.Name
      if (event.StoryBegan) moves.push(event.StoryBegan.start)
      if (event.PartyMoved) moves.push(Object.values(event.PartyMoved).find(value => typeof value === 'string'))
    }
    lines.push(`## Page ${page.Number}`)
    if (moves.length) lines.push(`(The party is now at: ${moves.map(id => names[id] ?? id).join(', then ')})`)
    if (page.Input?.trim()) lines.push(`The player wrote: ${page.Input.trim()}`)
    lines.push('', page.Narration ?? '', '')
  }
  // The order of the two arms, from a hash of the story's name: mixed, and the same on every run.
  const swap = createHash('sha256').update(`395-${story}`).digest()[0] % 2 === 1
  key[story] = {}
  const entries = (swap ? ['new', 'head'] : ['head', 'new']).map((arm, index) => {
    const last = arms[arm][story].filter(page => page.Chronicle).at(-1)
    const { WholeStory, ThesePages } = last.Chronicle
    const letter = 'XY'[index]
    const split = sentences(WholeStory)
    key[story][letter] = {
      arm,
      page: last.Number,
      kinds: split.map(sentence =>
        /^(Places reached|People met):/.test(sentence) ? 'names' : arm === 'head' ? 'whole' : ThesePages.includes(sentence) ? 'account' : 'short')
    }
    return [`# Summary ${letter} (written after page ${last.Number}; judge it by pages 0 to ${last.Number} only)`, '',
      ...split.map((sentence, at) => `${letter}${at + 1}. ${sentence}`), ''].join('\n')
  })
  fs.writeFileSync(path.join(out, `${story}.md`), [`# Story ${story}`, '', ...lines, ...entries].join('\n'))
}
fs.writeFileSync(path.join(path.dirname(out), 'key.json'), JSON.stringify(key))
