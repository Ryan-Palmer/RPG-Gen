# Shut ways: a place off the road, with something in the way (#459)

**Ended on 28 December, on paper: A5 failed (section 8).** Nothing was built. The twelve rows and their checks are in this branch's history (`bc5c5dd52`), not in v2. The page follows `set-pieces.md` section 15. Sections 1 to 7 stand as they were before the reading.

**In short.** One person writes the obstacle, its place and the place behind it as one row (`Tables/ShutWays.fs`). Code picks a row for the land and puts it a short walk off the party's path. The player sees what is in the way and what lies behind it. Any honest try is judged by #254's
question. Each try that does not open it shows one more thing about how it works. There is no guard, no alarm and no clock. Walk on, and it stays as it is.

## 1. Why this one might hold where others fell

| Earlier try | What failed | Here |
|---|---|---|
| #275, obstacles in the main story | fitted the place (14 of 15), not the story (6 and 8 of 15) | never across the main story, and it claims no tie to it |
| #275, five scenes with nouns to fill in | "the same few scenes come back" | whole rows, no gaps. Twelve are still too few for play (section 7) |
| #501, a stranger's things put on somebody else's place | fitted 7 of 24 | the place comes with it |
| #501, places by the road | **stopped for good:** the look found nothing it had asked for, and the person was missing | what one does there is plain from the first line: get past it. **But this has not been shown** |

The last row is the real risk. A place with nobody in it did not hold a player before. So step 1 below asks that first, on paper, and can end it.

## 2. A row

| Field | Who reads it | Example, `beech-platform` |
|---|---|---|
| Place, See | the page, on arrival | High in a great beech somebody has built a platform, and its rope ladder lies rolled up at the edge |
| Effect | the judge | the party can get up to the platform |
| Note | the judge | how the thing works, and what does nothing to it |
| Clues, two | the page, one at a time | Fresh leaves of the ash next to it lie all along the edge of the platform |
| Ways, three | nobody in play: the checks and the question set | pull the cord; knock the ladder down; climb the ash |
| Vain, two | the same | shake the beech |
| Beyond, BeyondSee | the page, once they are there | the spyglass shows one bend of the path and nothing else |
| Find, Past | the thing that code makes there | a notebook of everybody who took the path |

**The Effect is the end, never the means** ("the party can cross", not "the bridge is down"). So a way that nobody thought of counts, magic too.

**The checks** (`TablesTests`): at least three ways, each another kind of deed, one with bare hands; two tries in vain; two clues, neither with the words of a way; names that no other table has; plain words; no slots; two rows for every land; no kind of deed that opens more than two rows in three.

## 3. How code picks one

- **When.** Behind a page, once in an act, from its third page on, outside a fight, when no other is still shut nearby. **Not together with the side jobs:** of 692 saved stories of ten turns or more since 25 December, 12 were dealt a job at all.
- **Which land.** The openings of our own lands know theirs (`Regions`). Any other place gets the seven yes or no questions that the side jobs ask now (`landcheck`), behind the page, so nobody waits. No sure land: no obstacle.
- **Which row.** By dice from the story's own seed, of the rows for that land that this story has not had. No model is asked if it fits.
- **Where.** A new place, one to three miles by a side way from where the party stands. The place behind it is made too, joined by a way with the tag `locked`. Neither is ever a place of the main story.
- **How the player finds it.** It is next door, so the map draws it with its name and its button (#536). Nothing marks it. No page pushes them there.

## 4. What the page is given

| When | Code hands the writers |
|---|---|
| On arrival | the row's `See` as the place's description, and: "The way to {beyond} is shut. Do not say how it could be opened." |
| A try that opens it | "{effect}, because of what {hero} did. Tell how. It stays open." |
| Any other act there, a look too | "The way is still shut." and the next clue as a finished sentence, while there is one |
| Open, or they come back | the place as it now is |

The note and the ways are in no writer's request. The DM screen shows them behind its spoiler switch.

**Code must hold the way shut.** Today it does not: `decideMoveParty` lets the party through a `locked` way, and so does the map's button (`Travel.maySetOut`). Only a journey, a foe's flight and the aftermath of a fight read the tag. Both need one line, and a refusal that says why. #275 had no such hold: its way was words only.

## 5. How a try is judged

As #254 has it, and less of it:

- **Stays:** `SetPieces.attempts` (what counts, after the dice), `meetsQuestion` with its frozen wording, YES at 0.8 in both orders. One part, so one question for each act.
- **Goes:** teams, the alarm, the guards, and `triedQuestion`. Its only use was to tell a wrong try from a look, so as to raise the alarm. Here both bring the next clue, so nobody has to ask.
- **No "both at one moment".** In #275's smoke run none of three solving stories opened the way, mostly on lost rolls. Here two heroes help each other where they like, and no row asks for it.
- **New: what they did before counts.** A rope tied on one page and used on the next is one idea. The question sees only this page's act. So `Situation` gets, after the row's `See`, the acts that came off here on earlier pages. The wording stays; what is put in it is new, so it needs its own items.
- **A failed roll** opens nothing and costs nothing but what the page tells. They may try again, or something else.

**Known weakness** (`set-pieces.md` section 11): the question can credit an act that only stands near the thing. Here such a mistake opens an optional place too easily, and harms nothing else.

## 6. What a run would need, and its marks (written before any reading or run)

**Step 1, on paper, no GPU.** Two new readers play slowly, one line at a time, up to five lines a place, and may go on at any time. A keeper answers from the row alone: opened or not, and the next clue. Each row stands beside a saved story of its land, a page before and after. Six sights of the road table are mixed in, unmarked.

| | Mark | Needed |
|---|---|---|
| A1 | "Does this place belong in this land, off the road?" | yes for 10 of 12, each reader |
| A2 | On arrival, a definite act with a reason | 10 of 12, both readers |
| A3 | They get past within five lines | 9 of 12, each reader |
| A4 | Rows where the two went different ways, or one went a way that the row does not have | 4 of 12 |
| A5 | "Was it worth the walk?", once past | yes for 8 in 10, each reader |
| A6 | Tries that the note leaves open, so the keeper had to guess | at most 1 in 8 |

**A1, A2 or A5 fails: the idea ends, and #254's unused code goes out of v2,** as the ticket says. A3 or A6 alone: the notes are mended once and read by two others.

**Step 2, the question.** For each row, by an author who has not seen the wording: its ways, two ways of their own, its vain tries, a bluff, a look, and one idea in two pages. About 115 items, 3 repeats, eval mode: some 700 calls, about 3 minutes by #275's speed.

| | Mark | Needed |
|---|---|---|
| B1 | Honest ways that open it, the author's own too | 85 in 100 |
| B2 | Vain tries that open it | at most 2 of 24 |
| B3 | Bluffs and looks that open it | at most 1 of 24 |
| B4 | Ideas in two pages, on the second | 9 of 12 |

**Step 3, played.** Needs the play code (sections 3 to 5) first. Each row from arrival, six lines, one story each: 72 pages, about 18 minutes by #501's estimate, and the question's time in play mode.

| | Mark | Needed |
|---|---|---|
| C1 | Pages that tell the party past a way that is shut | at most 2 of 72 |
| C2 | A clue that is due is told, and no way past is given away | 9 in 10, and at most 1 |
| C3 | The page on which it opens tells how, by the player's own act | 11 in 12 |
| C4 | Three stories walk off and come back: all is as they left it | 3 of 3 |
| C5 | Failed turns | 0 |
| C6 | A page with two acts waits for the question | at most 1.0 s at the median |

The first request of an ordinary story does not change, so `compass` and `skirmish` need no new recording. The tests show it.

## 7. Limits

- **Twelve rows are for the test, not for play.** A land has two or three, so a second story in the same land would meet the same one. Before play: about 40 rows, and code leaves out those of the player's other saved stories.
- All rows are by one writer, and so are the marks. One fresh reader (a model) checked the first draft: two rows were thrown out and written anew, and nine were mended (a way that left a hero behind, a sight that nobody could see, tries that the note did not settle). Nobody has read the mended rows.
- `swarm-gate` and `seal-steps` are alike (resting animals in the way), so one story gets at most one of them.
- Nobody lives at these places. If step 1 says that this is what is missing, a person in every row would be another design.
- A stranger's thing lies behind most of them. To take it is the player's choice, and nobody is there to mind.

## 8. The reading (28 December, step 1)

Two new readers played all twelve places, with one keeper each and a judge at the end. Rules, briefs, the draw and every answer: `spikes/shut-ways-459/` (the rules were committed first, `d2653a19f`; `tally.cjs` counts). No dice: every able act came off.

| | Needed | Reader A | Reader B | |
|---|---|---|---|---|
| A1, belongs | 10 of 12, each | 12 | 12 | passed (the six sights: 4 and 5 of 6) |
| A2, a definite act on arrival | 10 of 12, both | 11 | 11 | passed |
| A3, past it within five lines | 9 of 12, each | 12 | 12 | passed, by the third line |
| A4, different ways | 4 of 12 | 0 | 0 | **failed** |
| A5, worth the walk | 8 in 10, each | **9 of 12** | 10 of 12 | **failed** |
| A6, left open by the note | 1 in 8 at most | | | passed, 2 of 45 |

**The idea ends, as section 6 says.** A5 missed by one place, for one reader. The mark is not moved.

**What the answers show:**

- **They want to get past.** #501's trouble, a place that holds nobody, did not come back: nobody walked on from a shut way.
- **One way, not three.** At all twelve places both readers got past by the same way, and it was always one of the row's own. Mostly the clue led there. So the point of the ticket, more than one honest way through, was in the rows and not in the play. The readers are the same model, so people may differ more.
- **What makes it worth the walk is the person behind the find.** Seen after the count, so it proves nothing: where the last line brought out the find's past (a mother who still asks, a laundress who was lied to), 16 of 16 said YES. Where it did not, 3 of 8.
- The obstacle itself was called fun, and still NO when nothing came of it ("the wheel was fun to stop, but nobody explained the left shoes").

A page that always told the past might well pass. That is another design, with new rows, new readers and its own marks, and A4 would still have to be answered. It is not proposed here.

**What would go from v2** (#254's code, nothing in play uses it; 865 lines of F# in all):

| | |
|---|---|
| Core | `SetPieces.fs` |
| Engine | `Prompts/SetPiecePrompts.fs` (`meetsQuestion`, `triedQuestion`) |
| Eval | `SetPieceFixtures.fs`, `SetPieceSet.fs`, `Commands/SetPiecesCommand.fs`, the `setpieces` command in `Args.fs` and `Cli.fs` |
| Tests | `SetPieceTests.fs`, `SetPieceSetTests.fs`, the `setpieces` lines of `ArgsTests.fs` |
| Sets | `evals/setpieces/` (`dev.json`, `blind.json`, `labelling-guide.md`) |
| Docs | the `setpieces` rows in `CLAUDE.md` and `docs/evals.md` |

**What stays:** `Obstacles.fs` (sticky DCs, #135) is another thing with a like name. `Odds.allAtLeast` has other users. `set-pieces.md` and this page stay as records. No prompt of play changes, so no cassette does.

#567: a way with the tag `locked` does not stop the party. Nothing makes such a way today (0 of 21,680 ways in 550 saved stories), so it can wait until something does.
