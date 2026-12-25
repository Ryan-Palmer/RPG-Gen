# Does act 1 end on today's v2? (#288)

A count and no design (coordinator, 25 December). Written before the run.

**Run:** `origin/v2` 2f38ef2b, as `run long` plays: the three samples, seeds 1 and 2, 24 turns, the player-bot. One story for each job (`evals/scenarios/end288-<sample>` are copies of the three `long` files, so that a job stays under 10 minutes). #380's arm C is not on v2, so it is not in. Six stories are a description, not a rate.

**What the bot is told** (`EvalPrompts.playerBot Cooperative`): "Play a cooperative party. Follow the story's leads: take up the party's quests, go where the latest page points, talk with the people who can help, and take sensible risks to get on. Keep the story moving; do not wait about or repeat what the party has just done." **What it sees:** the party's names, the people with it, the last six one-line summaries and the latest page. **It does not see** a list of goals or leads, or the map, and it cannot press the map's button. So it follows what the latest pages point to, not a goal that it remembers. I note in each story where it left a lead.

**Counted, for act 1 of each story**, from the saved pages with Core's own functions. A story falls at the first step that it does not pass:

| Step | The coordinator's name | From the data |
|---|---|---|
| 1. Two of the three discoveries made | discoveries not made | `turnInReach` never true |
| 2. The key event's clue found (the event opened) | the event not steered to | no `BeatOpened` for the turning point |
| 3. The story told to make it happen on a page | the party elsewhere | opened, but `nextTurn` never gave it on a turn page |
| 4. The check saw it happen | told but not seen | due on a turn page, no `BeatReached`. A fresh reader reads each such page: was it told? |
| 5. Act ended | | `ActEnded` |

For steps 1 and 2 also: how far each discovery got (its clue found, due, reached). For each story also: the turn pages outside safe places (the two pushes count only those), and whether a step was passed so late (page 22 or after) that the story ran out of pages.

**Added after a try of the tally on an old run (`20261225-000235-393-play-long-new`), before any story of this count was read:** discoveries can also be due on page after page with no `BeatReached`. So the fresh reader reads the due pages of the discoveries too, not only of the key event, and the report gives for each held discovery whether a page told it. Tally: `spikes/act-end-288/count.fsx`.

## Result (25 December, six stories, GitCommit `ab78057`, clean)

**Act 1 ended in 0 of 6. All six fell at step 1: the discoveries were not made.** The turning point was never in reach.

| Story | Discoveries recorded / due and not recorded / never due | Due pages | Told on a page (blind reader: YES, PART, NO) | Ends at |
|---|---|---|---|---|
| compass 1 | 1 / 0 / 2 | 6 | told on the recorded page 16 (page 11 part) | cliff-foot |
| bell 1 | 0 / 1 / 2 | 10 | 0, 0, 10 | saint-orla-s-steps |
| greyhollow 1 | 0 / 1 / 2 | 8 | told on pages 8 to 13 and 24 (22 part), **never recorded** | the-silk-choke |
| compass 2 | 1 / 0 / 2 | 4 | told on 16 and 17 (recorded on 17) | old-ferry-landing |
| bell 2 | 1 / 0 / 2 | 17 | 1 (page 20, recorded), 5, 11 | saint-orla-s-steps |
| greyhollow 2 | 0 / 1 / 2 | 1 | told on page 4, **not recorded** | the-broken-gate |

Over all 46 due pages: YES 12, PART 7, NO 27.

- **Two different faults.** The page often does not tell what it was asked to (bell 1: 0 of 10). Where it does, the check may not record it (greyhollow 1: 7 pages; greyhollow 2: 1).
- **Every story got at most one discovery recorded**, and two or three of the three never came due at all.
- **Greyhollow 2 also lost its turning point**: the fight on page 7 killed what it was about. No new turning point was made. The reviser was asked again on 12 later pages (by design, until one is made) and each time only reworded another beat. A lost turning point needs code that names a new one. Not done here: a count has no cure.
- Six stories are a description, not a rate.

Data: `spikes/act-end-288/due-key*.tsv`, `due-verdicts*.tsv`.
