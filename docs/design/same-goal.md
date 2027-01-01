# A job's thing made twice counts as the job's thing (31 December)

Evening 8, page 30: the asker gets the jar, thanks the heroes, and code says that "it is not plain that the party has brought" it. Two of it are in the log: the job's own, held by somebody at the job's place, and one that the storyteller made there on the page that told of the job. The heroes had found the second one. They were paid only after they asked again.

**Why the older rules missed it.** `JobEnd.itself` takes a copy for the job's thing, but only for a job that is taken and while the party is at its place. This copy was made earlier, when the job was only on offer. From then on `JobEnd.finish` asks for one id alone. `same-thing.md` (batch 31) is about the heroes' own things and wares; it has no word of a job.

**Evening 7, pages 68 and 70, is another fault.** There was no second thing: two rolls at the letters failed, no letters were in the log, and the page told them as brought all the same. Not mended here.

## The rules

1. **It is not made.** What the storyteller makes at a job's place under the name of the job's thing is not made, also before the job is taken and wherever the party is: it is there already.
2. **One that was made before counts.** The asker who gets it has got the job's thing, and the job ends as with the job's own.

**The same** means: no word in its name that the job does not use for its thing, and every word of the thing's name or of what the job calls it. "Jar of True Saffron" is; "Jar of Saffron" and "Jar of Dyed Marigold" are not. One that first came into the log in a hero's own hands never counts (a copy that the heroes made), nor does one that is told as false. In doubt it does not count, and the question of today decides.

## The mark, before the count

Over every saved story that this build can read, no model: list each thing that rule 1 or rule 2 would take for a job's thing, and read each different pair.

| | Mark |
|---|---|
| A different thing is taken for a job's thing | 0 |
| Evening 8, page 30, played again with its saved answer: the job ends on that page, with no doubt told | yes |
| The four saved mechanics runs: right then, wrong now | 0 |

If a different thing is taken, the rule gets narrower or goes; the mark stays.

## The count (31 December, `spikes/same-thing/goals.fsx`)

392 saved stories have a job with a thing of its own.

| | Mark | Found |
|---|---|---|
| A different thing taken for a job's thing | 0 | **0** |
| Evening 8, page 30, with its saved answer | the job ends, no doubt | **it ends** (`spikes/same-thing/page30.fsx`), and no question is asked |
| The four saved mechanics runs: right then, wrong now | 0 | **0, 0, 0, 0** (the last three ran before the narrowing below, which only makes rule 2 act less) |

**The proof is thin for what counts, and good for what does not.** The rules act on only two things in all these stories: the jar of evening 8 (rule 1 would not have made it; rule 2 counts it), and one crutch, on a page that eleven runs share (rule 1). Both are the job's own thing. 21 other things in these worlds share the main word of a job's thing ("Glowing Bundle" beside a bundle of letters, "Waterlogged Boot" beside a pair of boots), and all were left alone. Heroes carried two of them: a sealed letter, and a club beside the club's cash box.

**Narrowed after the count:** rule 2 takes only a copy that was made on the ground at the job's own place and that a hero took from there. Before, one from town or out of a chest counted too; no saved story has such a one.

**This agrees with `jobs-in-play.md`** (the crutch: "a copy may not count as the asker's own, or a forged one would be paid as well"). That second crutch was made in a hero's hands, and such a copy still does not count.

**How it is built.** `JobEnd.unmade` (rule 1) and `JobEnd.withCopies` (rule 2), called in `Steps/Resolve.fs`. Rule 2 changes only the world that the job's rules read. The log keeps both things, so the job's own stays with whoever has it.
