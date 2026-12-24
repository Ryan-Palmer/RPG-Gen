# Progress

[![CI](https://github.com/Ryan-Palmer/RPG-Gen/actions/workflows/ci.yml/badge.svg?branch=v2)](https://github.com/Ryan-Palmer/RPG-Gen/actions/workflows/ci.yml?query=branch%3Av2)

Read `CLAUDE.md`, then this file, then the current phase in `docs/PLAN.md`.

This page holds only open work, on two screens. A new entry goes first under "Last done", three lines at most, with its design document. When its ticket closes, it becomes one line in `docs/history/progress-2026-12.md`. That file also has every older entry, gate and result. Decisions: `docs/DECISIONS.md` (index at the top).

## Current phase: 6 — Long stories and quality

The storybook can be played in full: pictures, voices, music, fights, spells, travel and a map, a story arc, sequels. The work now on the board is Phase 6 in `docs/PLAN.md`. What the plan set out for phases 1 to 5 is in play, but no play checkpoint has been held, and #9 (the picture judge) and #14 (voice) are still open.

### Checklist

- [ ] Play checkpoint: Ryan plays the full storybook (#155; it replaces checkpoint 1, #3).
- [ ] A book can end: act 1 is almost never left (#288, with #335, #336, #337 and #339).
- [ ] The world is made first, and the story woven through it (#327).
- [ ] Side quests in play (#272, #334).
- [ ] Long-story soak of 50 pages or more (#32), and the story judge calibrated on Ryan's scores (#33).

## Last done

- **#477** (24 Dec): a plain attack on somebody not hostile was refused when the model's rewording left out their name. Code now reads the player's own words; no saved line strikes somebody not named. `spikes/lost-attacks-477/findings.md`. **Left:** #478, targets only described.
- **#379** (24 Dec): a person you speak to answers in their own words. Marks 3, 4 and 10 failed, Ryan accepts it ("Yes, put it in"). **Left:** #474 a gift told and never made, a repair is being built (`never-made-gift.md`); #454 parked. `docs/design/people-answer.md`.
- **#443** (24 Dec): a dragon's breath comes only after a page that shows it drawn in, at Normal and Hard, so never in round 1. All six marks pass on 36 pages. **Left:** when it meets #400 the signs must go into `Ending.Events`, and the set is played again. `docs/design/dragon-breath.md` § 5.
- **#445** (24 Dec): after each page a voice is made for everybody present who has none; a player who acts stops it. Marks 4 and 7 failed, 8 and 9 pass (9 narrowly), Ryan accepts it. A player who acts within 10 s still meets the pause. `docs/design/voice-ahead.md`.
- **#439** (24 Dec): an event in the night may say what someone feels, never what the party does, says, thinks or decides; every mark holds. **Left:** #437, an event the page leaves out (designed, not built). `docs/design/night-events.md`.
- **#479** (24 Dec): a hunt over the merges of the day; 18 bugs mended, each with a test. **Left:** #483, a person taken along stays at the roadside.
- **#480** (24 Dec): the second walk as a new player, desktop, phone and keyboard; `tests/e2e/walk.spec.ts`. **Left:** three matters of taste for Ryan.
- **#441** (24 Dec): a spell the player plainly casts is cast in a fight too; all marks pass on 48 unseen lines (`docs/design/plain-casts-441.md`). **Left:** #476, a spell's target also gets an order nobody gave.
- **#440** (24 Dec): two heroes at one act roll once, with help (`Core/Rules/Helping.fs`, `docs/design/one-roll.md`). The new Interpreter sentence against acts nobody wrote does not land; Backlog.
- **#433** (24 Dec): page 0's record tells the event the book opens with, to every later step; #386's line is gone. Mark 4 failed (92 of 96), Ryan accepts it with the corrected name check. `docs/design/story-bugs.md` § 3. **Left:** #434, the crate or boat itself.
- **#470** (merged 24 Dec): the status line on a phone, panel text on a large monitor, the page behind the trade counter; each with a browser test.
- **#461** (merged 24 Dec): 179 things to meet on the road, more ways to tell a journey; blind readers 6 to 7, before 4 to 5. Not seen in play. `docs/design/travel.md`.
- **Bug hunt 2** (merged 24 Dec): 14 bugs in travel, nights, trade and rewards, each with a test. #464 to #468 followed the same day. Left: in #465, goods newly made and refused are still paid for.
- **#456** (merged 24 Dec): a missing thing refuses an act only when the act needs it; hiding with no opponent here is a DC 15 check. The cheating check beside head found no harm (scripted cheats 5 of 44 on both, honest guards refused 0 of 45, head 2); only 1 refusal was let go, an honest one. `docs/design/wrong-refusals.md`. Left: #473, counted at 1 in 1,900 answers and parked (`docs/design/refused-changes.md`).
- #449 a told gift goes to the hero it was given to (24 Dec; `docs/design/new-thing-holder.md`; mark 7 failed, Ryan accepts it). **Left:** with #379 2 of 36 gifts are lost, before it 3 (#474).
- #329 gold only, 1 gold is the smallest, with #382's part: a failed look gives no clue (24 Dec; mark 2 failed, Ryan accepts it). **Left:** #328 step 3, #414's panels, #382's refused acts.
- #272 side jobs from the place: 58 of 149 places have a trouble, all marks of the second blind set pass (24 Dec, not in play; `docs/design/jobs-place.md`). **Next:** Ryan reads six jobs. One job in play and paid (`docs/design/jobs-in-play.md`): the first run is built and frozen, 6 stories of 8 turns, waiting for the GPU (`jobs play`).
- #442 people fight with their own things, or bare hands (24 Dec, live; `docs/design/own-things.md`). **Left:** 20 fight openings on the GPU.
- #272 side jobs from the place: 58 of 149 places have a trouble, all marks of the second blind set pass (24 Dec, not in play; `docs/design/jobs-place.md`). **Next:** Ryan reads six jobs.
- #442 people fight with their own things, or bare hands (24 Dec, live; `docs/design/own-things.md`). Last set: no stray club in 20; the thing is named on 8 of 20 (15 needed, failed), as only 9 fights began. **Next:** #477, a plain attack that starts no fight.
- #435 moved, but still on the way: the line for the Storyteller failed 3 of 5 marks and is taken out (24 Dec; `docs/design/on-the-way.md` § 7, `on-the-way-cause.md`). **Next:** one pass of the question "did they all go?", for #336.
- #272 side jobs from the place: 58 of 149 places have a trouble, all marks of the second blind set pass (24 Dec, not in play; `docs/design/jobs-place.md`). **Next:** Ryan reads six jobs; one job in play and paid, first run (`docs/design/jobs-in-play.md`).
- #442 people fight with their own things, or bare hands (24 Dec, live; `docs/design/own-things.md`). Last set: no stray club in 20; the thing is named on 8 of 20 (15 needed, failed), as only 9 fights began.
- #436 small acts the player writes that no page tells (24 Dec, counted, nothing built; `docs/design/lost-acts.md`). A third of the lines with several acts lose one. Proposed: one closed check between the beat and the page.
- #434 the opening's crate or boat: closed, nothing built; on today's build a player could notice something wrong in 3.5 of 39 tries, 13 before (24 Dec; `docs/design/opening-thing.md`).
- #414, #362 smaller web page, Core and Engine (24 Dec; two parts of #414 and groups 1 and 2 of #362 are live). Part 3 of #414 is in too; the rest waits for #319 and the branches that change `Pipeline.fs`, `Resolve.fs`, `Settle.fs` and `Combat.fs`.
- #328 trade in real stories, step 1b and step 3 (24 Dec; `docs/design/trade-1b.md`). The plot step asks what a new person sells; the next page is told of the deals; a finished deal is not charged again; a sale in words to a shopkeeper pays what the counter pays. Marks 1 to 5 pass, mark 4 on its limit; mark 6 holds for priced things. **Next:** Ryan tries the screen; the deal's line could say plainly who paid.
- #365 a map for each act (24 Dec, live; `docs/design/map-acts.md`). Nothing opens a second map until #327 does.
- #381, #387, #393 why every page sounds the same (23 Dec, offline part live; `docs/design/same-pages.md`). `RPGGen.Eval sameness <run>` measures it. The wordings are being tried on the branches below.

**Counted or tried, then parked. Read the design before you take one up:**

| Ticket | Record | What would reopen it |
|---|---|---|
| #404 always-prepared spells | `always-prepared.md` | #441 is in (24 Dec): taken up again |
| #273 chained checks | `chained-checks.md` § 10 | #428 mended, then new marks and a new blind set |
| #276 ordinary ties | `ordinary-ties.md` | the question's noise measured first |
| #287 a price question makes a promise | `npc-question.md` § 15, 16 | bar the promise and the payment on such a page |
| #384, #391, #410 who moved | `who-moved.md` § 7, 8 | pages from new player lines |
| #412, #430 promises paid twice or by another | `promise-once.md`, `paid-again.md` | #412's small rule waits for a decision |
| #420 told gains | `told-gains.md` | a reader that may say "somebody not listed" |
| #415 nobody made | `nobody-made.md` | harm seen in play |
| #455 finds that a hero picks up | `picked-up.md` | finds go missing in play |
| #425 a creature made twice | `made-twice.md` | none seen so far |
| #428 a shot after a lure | `blow-at-thing.md` § 7 | seen in Ryan's own play |
| #478 targets only described | `described-targets.md` (branch `claude/described-targets-478`) | met in Ryan's own play |
| #371, #372 the shot line from the page | `picture-moment.md` | another design, on new pages; #372 alone perhaps |
| #376, #377, #378 portraits | `portraits.md` | a shot line that knows who does what (#371 failed) |
| #351, #322, #317 names of acts and checks | `one-check-list.md`, `ready.md`, `forced-names.md` | a cure that also stops the needless roll |
| #283 breath under water | `breath.md` | count again since #277, #281 and #293 |
| #253 people as their own agents | `npc-agents.md` § 13 | — |
| #298 options panel | `options-panel.md` § 10 | Ryan's five questions, after play |
| #387 pages that end on a noise | `docs/design/page-endings.md`: two designs; the second passed seven gate marks and failed the place | The beats first (#472); then "end where the beat ends" (`efb60fad`) with something that keeps the place |
| #383 threats only heard | `docs/design/heard-threats.md`: the question failed two of five blind marks | Count again after #472 and #339; then a different design |
| #435 moved, but still on the way | `on-the-way.md` § 7, `on-the-way-cause.md` | the Storyteller's line and "did they all go?" both failed; #336 tries it without a question |
| #327 the world first: a story planned over rolled parts | `world-first.md` §§ 14 to 16 | another way to stop today's plans of one world from being nearly all one story |

## Next step

The board has the order (`gh project view 1 --owner Ryan-Palmer --web`). Work in progress on 24 December, with its branch (`claude/…`):

| Work | Branch |
|---|---|
| #335 the turning point at its place; #336 events that wait; #337 a wrong belief; #339 no clocks | `act-one-arrival-288`, `events-336`, `belief-337`, `clocks-go-339` |
| #272, #334 side jobs | `side-jobs-272` |
| #319 animal companions | `animals-319-74497b` |
| #382, #392 refused and false acts | `refused-acts-392` |
| #393 the last page's words | `funny-curie-c2ec0c` |
| #399, #400 fights on the page | `round-pages-400-224423` |
| In progress with no branch pushed yet | #441 |

Rules that hold for every run: never judge a mark across a change of LM Studio's engine (`docs/evals.md`, #427); after a change to a prompt, schema or Core rule, `compass` and `skirmish` are recorded again once, on the merged branches.

SRD text: `.run/srd/srd.txt` (if missing, extract it again with `.run/tools/Scripts/python.exe` and pypdf).

## Open questions for Ryan

- #360: the choices of play still open in `docs/design/srd-audit.md`, "For Ryan".
- Holly: since the `HF_HOME` move, start Holly once to see that it still finds its models.

**To watch when Ryan plays:**

- #303: does a secret come too early, on a mere smell or sound?
- #398: does a clever act in a fight feel worth it? #397: do near foes strike fairly as the party leaves?
- #338: are the evenings you write played (#436)?
- #223: does the next book feel like a repeat?
- #318: does it matter that the DM does not notice one hero left out of a fight line?

## Later (ideas outside the current phase)

New ideas go to GitHub as issues, not here: https://github.com/Ryan-Palmer/RPG-Gen/issues and the board https://github.com/users/Ryan-Palmer/projects/1 (lanes Backlog, Next, In progress, Waiting on Ryan, Done; labels `decision`, `rules`, `eval`, `pictures`, `ui`, `voice`, `infra`, `phase-N`).
