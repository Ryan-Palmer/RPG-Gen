// #546: lines that may ask to spare a foe, among the pages that blows.fsx wrote.  node count.cjs <blows.jsonl> [show]
const rows = require("fs").readFileSync(process.argv[2], "utf8").trim().split("\n").map(line => JSON.parse(line))
// Wide on purpose: a person reads what it finds.
const wide = /\b(flat of|flat side|pommel|hilt|butt of|butt end|haft|knock\w*\s+(?:\S+\s+){0,3}?(?:out|unconscious|senseless|cold|down)|unconscious|senseless|out cold|stun\w*|daze\w*|subdu\w*|non-?lethal\w*|alive|spar(?:e|es|ing)\b|merc(?:y|iful)|disabl\w*|incapacitat\w*|without killing|(?:not|n't|never|rather than) (?:\w+ )?(?:kill|hurt|harm|slay|want)\w*|wound (?:but|not)|pull\w* (?:his|her|their|my|the) (?:blow|punch|strike)|blunt\w*|captur\w*|prisoner|give up|yields?|surrender\w*)\b/i
const struck = rows.filter(row => row.blows.length)
const killed = struck.filter(row => row.dead.length)
const distinct = list => new Set(list.map(row => row.input)).size
const say = (name, list) => console.log(name, list.length, "pages,", distinct(list), "different lines")
say("all", rows.filter(row => row.input)); say("fight rounds", rows.filter(row => row.round))
say("a hero strikes", struck); say("... and somebody dies", killed)
say("wide words", rows.filter(row => wide.test(row.input)))
say("wide words, a hero strikes", struck.filter(row => wide.test(row.input)))
say("wide words, somebody dies", killed.filter(row => wide.test(row.input)))
if (process.argv[3]) {
  const seen = new Map()
  for (const row of struck.filter(row => wide.test(row.input))) {
    const at = seen.get(row.input) ?? { row, pages: 0, dead: 0 }
    seen.set(row.input, { row, pages: at.pages + 1, dead: at.dead + (row.dead.length ? 1 : 0) })
  }
  for (const { row, pages, dead } of seen.values()) console.log(`${pages}p ${dead}d [${row.run.slice(0, 8)} ${row.story}] ${row.input.slice(0, 420)}`)
}
