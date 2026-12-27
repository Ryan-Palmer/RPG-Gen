// #495: my reading of each held light that went out: run, story, the page where it goes out, the last page followed, and what it tells.
// "again" it burns and nobody lit it; "lit" somebody lights one; "faint" a dim or dying light only; "dark" nothing of these; "last" the story ends there.
// `twice`: a later page tells the same snuffing once more. Then: had the request of each page the dark in it (a word on the place or the light, or Blinded on a hero)?
const fs = require("fs")
const all = fs.readFileSync(".run/lights-495/all.jsonl", "utf8").trim().split("\n").map(JSON.parse)
const times = [
  ["18-092032-arc-smoke7-45", "greyhollow-long//2/", 25, 26, "faint"], ["18-094743-arc-long-head-a", "compass-long//2/", 15, 24, "dark"],
  ["18-144442-arc-dev-head", "greyhollow-descent//1/", 2, 12, "dark"], ["18-161907-arc-fix-smoke", "greyhollow-long//1/", 3, 4, "lit"],
  ["18-161907-arc-fix-smoke", "greyhollow-long//1/", 40, 42, "again"], ["19-170151-239-head", "greyhollow-descent//2/", 7, 12, "dark", 9],
  ["19-204834-245-dev-new", "greyhollow-trouble//2/", 2, 12, "dark"], ["20-112424-247-dev-head", "greyhollow-trouble//3/", 1, 2, "again"],
  ["20-112424-247-dev-head", "greyhollow-trouble//3/", 7, 9, "again"], ["20-122856-243-looks2", "greyhollow-descent//1/", 9, 11, "lit", 10],
  ["20-122856-243-looks2", "greyhollow-descent//1/", 12, 12, "last"], ["20-122856-243-looks2", "greyhollow-trouble//1/", 12, 12, "last"],
  ["20-153034-232-dev-new", "greyhollow-trouble//2/", 1, 12, "dark"], ["21-192146-253-dev-new", "greyhollow-descent//1/", 12, 12, "last"],
  ["21-192146-253-dev-new", "greyhollow-descent//2/", 2, 12, "dark"], ["21-202904-253-dev-head-b", "greyhollow-descent//2/", 2, 3, "again"],
  ["22-060536-263-time-new", "greyhollow-descent//1/", 2, 8, "again", 3], ["22-062650-soak32-greyhollow-cooperative", "greyhollow-cooperative//1/", 26, 30, "lit"],
  ["22-080325-288-head1", "greyhollow-long//1/", 20, 24, "faint"], ["22-095902-288-place", "greyhollow-long//1/", 1, 5, "lit"],
  ["22-095902-288-place", "greyhollow-long//1/", 9, 18, "lit"], ["22-095902-288-place", "greyhollow-long//2/", 20, 22, "lit"],
  ["22-154046-286-b-new", "foe-35//1/", 11, 14, "dark"], ["22-154754-286-b-head", "foe-35//1/", 13, 14, "dark"],
  ["22-173735-286-b-new-s3", "foe-35//3/", 12, 13, "lit"], ["23-095107-286-c2-head", "greyhollow-descent//2/", 3, 5, "again"],
  ["23-112404-311-talk", "greyhollow-talk//1/", 7, 10, "dark"], ["24-051524-406-dev-head-s3", "greyhollow-trouble//3/", 6, 12, "dark"],
  ["24-132458-379-dev-b-new", "greyhollow-trouble//1/", 2, 12, "dark"], ["24-210007-317-dangers-head", "foe-28//1/", 9, 13, "dark"],
  ["24-224535-481-night-4", "greyhollow-below//481/", 7, 12, "again"], ["25-051558-380-c-s1", "greyhollow-trouble//1/", 6, 12, "dark", 10],
  ["25-075208-end288-greyhollow-1", "greyhollow-long//1/", 9, 10, "lit"], ["25-192857-383-a-head", "a24//1/", 12, 12, "last"],
  ["27-165138-way-old2-compass-1", "compass-36//1/", 35, 36, "dark"] ]
const how = {}, late = {}, shown = {}, took = { blinded: [0, 0], place: [0, 0], light: [0, 0], none: [0, 0] }
const add = (into, key) => (into[key] = (into[key] || 0) + 1)
for (const [run, story, out, end, what, twice] of times) {
  const at = page => all.find(row => row.Run === "202612" + run && row.Story === story && row.Page === page)
  const isLate = run >= "24" ? 1 : 0
  add(how, what); if (isLate) add(late, what)
  const there = at(out), marks = there.Marks.join()
  const kinds = [there.Blind && "blinded", /place\+\S*(dark|black)/.test(marks) && "place", /\+unlit/.test(marks) && "light"].filter(Boolean)
  for (const kind of kinds.length ? kinds : ["none"]) took[kind][isLate]++
  for (let page = out + 1; page <= end; page++) {
    const before = at(page - 1)
    const kind = /dark|black/.test(before.Here) || before.Tags.some(tag => /unlit/.test(tag)) || before.Blind ? "dark in the request" : "not in it"
    shown[kind] ??= { pages: 0, again: 0, twice: 0 }
    shown[kind].pages++
    if (page === end && what === "again") { shown[kind].again++; console.log("again:", kind, run, story, page) }
    if (page === twice) shown[kind].twice++
  }
}
console.log(times.length, "times", how, "since 24 Dec", late, "\nstate on that page [before 24 Dec, since]", took, "\n", shown)
// For blinded.fsx.
fs.writeFileSync(".run/lights-495/situations.tsv", times.map(([run, story, out, end, what]) => ["202612" + run, story.split("//")[0], story.split("//")[1].replace("/", ""), out, end, what].join("\t")).join("\n") + "\n")
