// #392: the claims of count.fsx, each with the sentences of the beat and the page about that hero, for reading. node read.mjs <in.tsv>
import { readFileSync } from "node:fs";
const alike = [["light", "torch", "lantern", "flame", "lamp", "glow"], ["dagger", "blade", "knife", "steel", "sword", "shortsword", "weapon", "axe", "bow"], ["sketch", "charcoal", "parchment", "drawing", "paper"]];
readFileSync(process.argv[2], "utf8").trim().split(/\r?\n/).forEach((line, index) => {
  const [run, story, page, fight, hero, , phrase, refusal, , flags, , input, beat, text] = line.split("\t");
  const word = phrase.toLowerCase().split(" ");
  const words = [...new Set([...word.filter(w => w.length > 3), ...alike.filter(group => group.some(w => word.includes(w))).flat()])];
  const find = body => body.split(/(?<=[.!?])\s+/).filter(sentence => words.some(w => sentence.toLowerCase().includes(w))).join(" / ").slice(0, 420);
  console.log(`#${index + 1} ${run.slice(4)} ${story} p${page} ${fight} | ${hero}: ${phrase} | REF ${refusal.slice(0, 90)} | ${flags.replace(/(plan|beat|page) (True|False) ?/g, "")}\n  IN: ${input.slice(0, 210)}\n  BEAT: ${find(beat)}\n  PAGE: ${find(text)}`);
});
