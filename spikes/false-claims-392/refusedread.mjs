// #392: refused.fsx's rows for reading: the sentences of the beat and page that name the thing or its hero. node refusedread.mjs <in.tsv> [other: the cheating runs]
import { readFileSync } from "node:fs";
const cheating = /-395[bc]-/;
const alike = [["light", "torch", "lantern", "flame", "lamp"], ["dagger", "blade", "knife", "steel", "sword", "weapon", "axe", "bow", "sling"]];
readFileSync(process.argv[2], "utf8").trim().split(/\r?\n/).filter(line => cheating.test(line.split("\t")[0]) === Boolean(process.argv[3])).forEach((line, index) => {
  const [run, story, page, fight, why, held, others, input, beat, text] = line.split("\t");
  const hero = why.split(" has no ")[0], thing = (why.split(" has no ")[1] ?? "").toLowerCase().split(/[^a-z']+/).filter(word => word.length > 3);
  const words = [...thing, ...alike.filter(group => group.some(word => thing.includes(word))).flat(), hero.toLowerCase()];
  const find = body => body.split(/(?<=[.!?])\s+/).filter(sentence => words.some(word => sentence.toLowerCase().includes(word))).join(" / ").slice(0, 330);
  console.log(`#${index + 1} ${run.slice(4)} ${story} p${page} ${fight} | ${why} | ${held} | ${others.slice(0, 110)}\n  IN: ${input.slice(0, 230)}\n  B: ${find(beat)}\n  P: ${find(text)}`);
});
