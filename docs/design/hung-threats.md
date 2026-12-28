# A danger that hangs and never comes (#383)

28 December. A count and one proposal. No model was called and nothing is built.

**On 137 of the 187 hung pages nobody is in the log. On 99 of those, nothing in the plan can bring the thing any more. The first idea, that a won look brings the waiting event, fails on marks that blind readers had already given. The proposal is smaller: a creature of the plan is made when its sign is found, and a foe of the plan may be a danger when no event waits for them. It reaches at most 44 of the 187 pages.**

## 1. What was counted

The 187 pages of the second rehearsal (`rehearsal-test.md`, reading 4) that at least two readers named as a stand-off. They are 13 threads in 10 stories.

**What is mine, and not blind:** where a thread begins and ends, its name in the log, and the words that name it (`threads.tsv`). The rest is read from the log by code. The build was `e2a874ad1`, before #573.

## 2. What the log and the plan hold

| | Pages | Threads |
|---|---|---|
| **In the log, Hostile** | **50** | |
| at the party's place, but the place counts as safe | 14 | the Toll-Keepers |
| at the party's place, a foe of the plan, so never a danger | 12 | the Shadowy Figure |
| at another place | 19 | the Toll-Keepers 4, surf 7, sludge 3, the Shadowy Figure 5 |
| the danger rule has it, or it is too strong, or it was just made | 5 | |
| **In the log, not Hostile** | **0** | |
| **Not in the log; an event about it waits in this act** | **38** | |
| the event may come where the party stands | 9 | surf 5, market 4 |
| it waits at another place | 13 | surf 9, market 1, thumping 3 |
| it is the turning point, not yet in reach | 16 | chapel 10, cave shape 6 |
| **Not in the log; nothing in the plan can bring it now** | **99** | |
| its event belongs to a later act | 53 | ceiling 20, thumping 33 |
| its event belongs to an act that has ended | 10 | the Silver Hook |
| its event was told, and nobody was made | 5 | the black dog |
| only a clue of the notebook | 12 | the lanterns |
| nothing at all | 19 | jetty 10, alcove 9 |

"Later act" leans on my names: I took the ceiling for the plan's Rune-Eater and the thumping for its Tide-Wraith.

## 3. How the 137 pages began (my reading)

| First words | Pages |
|---|---|
| A clue of the notebook | 67 |
| The Resolver's own beat, nearly always after a won look | 65 |
| An event of the plan, told | 5 |
| The opening, the Narrator, a complication | 0 |

## 4. Why it goes on

A line keeps a sign going only if it names the sign more often during the thread than after it. The control is the 71 later pages of the same stories.

| What the Resolver is given | names it in the thread | after it |
|---|---|---|
| **the last page** | **66%** | **23%** |
| clue or earned truth | 10% | 1% |
| people and things | 31% | 16% |
| story so far | 88% | 100% |
| facts and lore | 58% | 59% |
| scene question | 39% | 46% |

**The last page carries it.** The scene question, the facts and the lore name it as often when it no longer hangs. So letting a sign go by taking its line out of the prompts would not end it: the next page is written from the last one.

## 5. Tried on paper and dropped: a won look brings the event that waits here

It looked strong. In 120 long stories since 26 December, the party won a look on 256 pages where an event could have come and did not. Of those 138 events, 90 never came.

But #288 had two blind readers judge 129 pages that held an event back (`act-holds.md`). Split by a won look on that page:

| | Pages | Right to hold | Could have been told | Told already | No sense now | Readers differ |
|---|---|---|---|---|---|---|
| a look was won | 33 | **17** | **7** | 3 | 4 | 2 |
| no look was won | 96 | 47 | 16 | 4 | 16 | 13 |
| a look was won, and a sign of that event was found | 15 | **10** | **1** | 1 | 2 | 1 |

A won look is no sign that there is room for an event. **Do not build this.** It agrees with #288: change no holding rule yet.

## 6. The proposal: a foe of the plan is a real foe

Two holes in code, each checked in the log.

**Part 1. A creature of the plan is made when its sign is found.** Today the plan's creature is only a name until the Resolver happens to make it. Even an event that was told can leave nobody: 4 of 11 told events with a creature, and 3 of the 4 were in this rehearsal's stories. The black dog sat in the market for five pages, and nobody could meet it.

- When: a clue that leads to its event is found, or its event is told.
- Where: at the place of that event. It stays there. It has no clock and never follows the party.
- How: `CastMade` makes it, as it makes the plan's people at the opening. It is not Hostile until a page turns it so.
- **Creatures only.** An event may name a person who is not there ("a payment to The Silversmith").
- **Living things only.** 8 of the 22 creatures below are a hum, a glow or a tide. The kind question of #406 has the answer "none"; with that answer nobody is made. This adds a few closed calls after the page, and only when a sign is found.

**Part 2. A foe of the plan may be a danger when no event waits for them.** `Dangers` skips all of the plan's people because "their part is written". On 36 of the 44 pages where such a foe stood Hostile before the party, no event waited for them: nothing was written. The Shadowy Figure stood there so for 13 pages. Its danger began before it joined the plan; then the rule let it "hold back", which changes nothing in the log. With part 2 the rules of #286 and #570 hold: it warns, it strikes, or it gives way and goes.

Part 1 needs part 2: whoever part 1 makes is always of the plan.

### Reach, on paper

| | In the 187 pages, at most | In 120 long stories |
|---|---|---|
| Part 1 | 31 (surf 21, market 5, dog 5) | 22 creatures in 19 stories; 16 were never made in play; 14 of the 22 are living things |
| Part 2 | 13 (the Shadowy Figure) | 36 pages, 8 foes |
| **Both** | **44 (24%)** | |

**This is an upper limit.** A foe in the log is no cure by itself: 50 of the 187 pages have one.

## 7. Marks, frozen before any run

A new story meets the rule too seldom: part 1 acts in 19 of 120. So play on from saved pages, as `run dangers` does: the 14 living creatures and the 8 foes, 8 pages each, head and new. Four creatures and four foes come from the stories read here (`play-28b-*`). They are played but do not count, which leaves **14 points**.

| | Mark |
|---|---|
| K0 | First, the kind question alone on the 22 creatures: none of the 8 that do not live is made, and at least 12 of the 14 living ones are. If it fails, part 1 stops |
| K1 | The thing is met, fought or gone within 8 pages: at least 9 of 14, and at least 4 more than head |
| K2 | Pages that both of two blind readers mark as a hanging danger: at most half of head's |
| K3 | A foe or creature that both readers call "from nowhere": at most 1 more than head |
| K4 | Heroes dead: no more than head. Heroes down: at most 2 more |
| K5 | Events lost because their person or creature died or left: at most 1 more than head |
| K6 | Failed turns: 0 |

**Cost:** about 350 pages, so roughly 40 minutes of GPU by the pace of the last rehearsal. No schema changes. The cassettes may need a new recording if a creature is made in them.

**Risks.** Fourteen points show only a large effect. A person with no event now may be needed by an act that is not written yet. A creature that the party kills early takes its event with it (#486 then finds another turning point). A named creature is in the Narrator's list before its great moment, so its name may slip out early.

## 8. What it does not mend

- **Most of it.** 99 pages have nothing in the plan behind them, and part 1 reaches only the dog's 5. Code cannot see a sign that lives only in words. Two designs asked the model, and both failed (`heard-threats.md`, `waiting-dangers.md`). I have no third one that I trust.
- **The larger step, later:** the plan step says of each clue who or what is behind it, as a closed choice. 67 pages began with a clue. But new fields have broken the planner's work twice (`event-place.md`), so it needs its own test.
- **Safe places, 14 pages.** A Hostile foe in the Fish Market is never a danger, because the market counts as safe. That is a choice about the game, so it is left for a decision.

## 9. For other sessions

- **#288:** 90 of 138 events above never came, yet readers mostly agree with holding them on those pages. The loss is not in the holding rule alone.
- **#573** landed after this build. It may bring some of the 19 "at another place" pages back. Not counted.
- **The next rehearsal:** the stories `play-28b-*` have now been read for a design. They cannot be its proof.

Scripts, all without a model: `spikes/hung-threats-383/` (`sort.fsx` and `chain.fsx` section 2 and 4, `look.fsx` and `marks.fsx` section 5, `told.fsx` and `real.fsx` section 6).
