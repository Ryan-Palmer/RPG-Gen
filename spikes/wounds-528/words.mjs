// #528, the second gate: how alike the sentences are. No model, no reader.
//   node spikes/wounds-528/words.mjs <pages.jsonl>...
// Counted in the sentences of a page that speak of a hurt: on how many pages does a word stand? The marks: no word of `hurts` on more
// than 12 of 40, no place of `body` on more than 14. "wound" itself is not counted, because the note asks for it.
import fs from "fs";
const speaks = /\b(wound|injur|gash|hurt|bleed|bled|blood|pain|ache|aching|throb|sting|stung|limp|winc|grimac|bruis)/i;
const hurts = { throb: /\bthrob/i, ache: /\bach(e|es|ed|ing)\b/i, sting: /\bst(ing|ung)/i, burn: /\bburn/i, pulse: /\bpuls/i, flare: /\bflar/i, stab: /\bstab/i, sear: /\bsear/i,
  sharp: /\bsharp/i, dull: /\bdull/i, pain: /\bpain/i, blood: /\b(blood|bleed|bled)/i, gash: /\bgash/i, deep: /\bdeep/i, jagged: /\bjagged/i, raw: /\braw\b/i,
  limp: /\blimp/i, stiff: /\bstiff/i, heavy: /\bheav(y|ily)/i, ragged: /\bragged/i, shallow: /\bshallow/i, hitch: /\bhitch/i, rattle: /\brattl/i, rasp: /\brasp/i, wheeze: /\bwheez/i,
  wince: /\bwinc/i, uneven: /\buneven/i, whistle: /\bwhistl/i, slow: /\bslow/i, grimace: /\bgrimac/i, pale: /\b(pale|pallor|pallid|ashen)/i, tremble: /\b(trembl|shak|shook|shiver|quiver)/i, stagger: /\bstagger/i, clutch: /\bclutch/i, strain: /\bstrain/i, "tight/taut": /\b(tight|taut)/i, "fresh/old wound": /\b(fresh|old) wound/i };
const body = { side: /\bsides?\b/i, "flank": /\bflanks?\b/i, ribs: /\brib(s|cage)?\b/i, shoulder: /\bshoulders?\b/i, arm: /\b(fore)?arms?\b/i, leg: /\b(leg|calf|calves|knee)s?\b/i, thigh: /\bthighs?\b/i, hip: /\bhips?\b/i,
  foot: /\b(foot|feet|ankles?)\b/i, chest: /\bchest\b/i, back: /\b(his|her|their) back\b/i, belly: /\b(belly|stomach|gut)\b/i, hand: /\b(hand|finger|knuckle)s?\b/i, throat: /\b(throat|neck)\b/i, face: /\b(face|jaw|cheek|brow|lips|teeth)s?\b/i, lungs: /\blungs?\b/i };
const rows = process.argv.slice(2).flatMap((file) => fs.readFileSync(file, "utf8").trim().split("\n").map(JSON.parse));
for (const told of [true, false]) {
  const pages = rows.filter((row) => row.Told === told).map((row) => row.Text.split(/(?<=[.!?])\s+/).filter((sentence) => speaks.test(sentence)).join(" "));
  const table = (words) => Object.entries(words).map(([name, re]) => [name, pages.filter((text) => re.test(text)).length]).filter(([, n]) => n).sort((a, b) => b[1] - a[1]).map(([name, n]) => `${name} ${n}`).join(", ");
  console.log(`${told ? "with the note" : "without"}: ${pages.length} pages, ${pages.filter(Boolean).length} speak of a hurt\n  words: ${table(hurts)}\n  body: ${table(body)}`);
}
