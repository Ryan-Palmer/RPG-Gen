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

- **#339** (25 Dec): the clocks are gone: no front moves by a count of pages, and no stall nudge comes. Nine stories an arm: pages that answer the player 85% against 79 to 80%, stuck pages 5% against 7%; the first run missed by one page and stands. **Left:** the pushes, until a turn can start at its place. `docs/design/clocks-339.md`.
- **#484** (25 Dec): the places that the three sample worlds tell of are there from page 1, and "the customs house" is the Customs House. The first run failed mark M4 and stands; with a mark that counts the state against the page, on new lines, all pass (named place wrong 6 to 0 of 15). **Left:** #502, the page swaps one place for another. `docs/design/missing-place.md`.
- **#476** (25 Dec), parked: a hero who is only a spell's target may still get a refused order. The closed question dropped 2 of 37 true acts (1 allowed); 60 unseen lines are left. `docs/design/stray-orders.md`.
- **#393** (25 Dec): both writers read the whole last page, except on a round page, and contradict it less: 18.5 of 102 pages against 46 (6.5 against 45 in the first gate). All marks pass, in play too. #381 and #388 failed: the stock words are Gemma's own. First words come no later. `docs/design/same-pages.md`.
- **#400** (25 Dec), not in play: code writes the lines of tries and losses (branch `won-tries-400`). The pair passes seven marks of eight; won tries told wrongly are 3 of 37 against 11 of 42, one too many. Not merged as it is. The Resolver also drops or doubles a line on 7 of 118 pages. **Next:** mend that; a new pair needs new fights. `won-tries.md`.
- **#499, #500, #501** (25 Dec), not in play: failed looks stay empty. Wording did not mend it, nor hidden things rolled beforehand (they answer 5 of 24: a look is about the last page), nor places of their own with nobody there. Finds are kept already; a failed look at a known thing spoils it. **Next:** a last paper test with somebody there. `exploring.md`, `hidden-things.md`, `road-places.md`, `finds-kept.md`.
- **#492** (24 Dec): somebody already there no longer arrives again. **Left:** a guard strikes resting heroes without a word; a prompt line is wanted.
- **#482** (25 Dec): a later story in the same world gets another kind of trouble, picked by code: 6 of 48 pairs are the same story against 32. A live start waits 2.7 s more. `docs/design/another-story.md`.
- **#499, #500, #501** (25 Dec), not in play: failed looks stay empty. Wording did not mend it, nor hidden things rolled beforehand (a look is about the last page), nor places of their own by the road (#501 stopped for good). Finds are kept already; a failed look at a known thing spoils it. **Next:** road people who hold one thing back. `exploring.md`, `road-places.md`, `finds-kept.md`.
- **#511** (25 Dec): a failed look is noticed after all when a hero's passive score reaches the DC. 40 looks: something definite on 31 against 3. Built on `claude/slow-exploring-511`, not landed. **Next:** whole stories (35 GPU minutes), then **Ryan decides**, since clues come faster. `docs/design/slow-exploring.md`.
- **#288** a book can end: the act as a journey (#469) is parked, since no code can tell a shut-in opening from a free one (`docs/design/act-journey.md` § 14; the slip that says how far a journey is stays). **Next:** a count on today's build: does act 1 end in 24 pages, and which step is missing if not?
- **#480** (24 Dec): the second walk as a new player, desktop, phone and keyboard; `tests/e2e/walk.spec.ts`. The library's form is kept over a reload, and somebody deleted in another tab can be saved as somebody new. **Left:** three matters of taste for Ryan.
- **#440** (24 Dec): two heroes at one act roll once, with help (`Core/Rules/Helping.fs`, `docs/design/one-roll.md`). The new Interpreter sentence against acts nobody wrote does not land; Backlog.
- **#433** (24 Dec): page 0's record tells the event the book opens with, to every later step; #386's line is gone. Mark 4 failed (92 of 96), Ryan accepts it with the corrected name check. `docs/design/story-bugs.md` § 3. **Left:** #434, the crate or boat itself.
- **Bug hunt 2** (merged 24 Dec): 14 bugs in travel, nights, trade and rewards, each with a test. #464 to #468 followed the same day. Left: in #465, goods newly made and refused are still paid for.
- **#456** (merged 24 Dec): a missing thing refuses an act only when the act needs it; hiding with no opponent here is a DC 15 check. The cheating check beside head found no harm (scripted cheats 5 of 44 on both, honest guards refused 0 of 45, head 2); only 1 refusal was let go, an honest one. `docs/design/wrong-refusals.md`. Left: #473, counted at 1 in 1,900 answers and parked (`docs/design/refused-changes.md`).
- #449 a told gift goes to the hero it was given to (24 Dec; `docs/design/new-thing-holder.md`; mark 7 failed, Ryan accepts it). **Left:** with #379 2 of 36 gifts are lost, before it 3 (#474).
- #329 gold only, 1 gold is the smallest, with #382's part: a failed look gives no clue (24 Dec; mark 2 failed, Ryan accepts it). **Left:** #328 step 3, #414's panels, #382's refused acts.
- #272 side jobs from the place (`docs/design/jobs-in-play.md`). One job in play (#334) passed every mark on 25 Dec; no job is offered in play yet. The pay run missed two marks: 4 of 18 honest reports refused, 4 paid too much; the land mark was missed too (45 of 48). **Next:** three mends, 18 new reports, then six stories (22 minutes); landing with the land mark is Ryan's decision.
- **#507** (25 Dec): built, tested, failed; does not land. Asked for, an earned truth was told on 27 of 40 pages (today 12; 32 needed); six marks failed. **Next:** three fixes, 40 new places and whole stories as a measurement, then **Ryan decides**. Code: `claude/earned-told-507`; `docs/design/earned-told-causes.md`. #506 waits for it.
- **#287** (25 Dec): a price somebody names is no longer kept as their promise: passes on seen lines. **Next:** 30 unseen lines, 18 GPU minutes. `docs/design/ask-or-pay.md`.
- #442 people fight with their own things, or bare hands (24 Dec, live; `docs/design/own-things.md`). Last set: no stray club in 20; the thing is named on 8 of 20 (15 needed, failed), as only 9 fights began.
- #434 the opening's crate or boat: closed, nothing built; on today's build a player could notice something wrong in 3.5 of 39 tries, 13 before (24 Dec; `docs/design/opening-thing.md`).
- #414, #362 smaller web page, Core and Engine: parts 1 to 4 of #414 and groups 1 and 2 of #362 are live; the panels and `api.ts` wait for #319, and #362 for the branches that change `Pipeline.fs`, `Resolve.fs`, `Settle.fs` and `Combat.fs`.
- #328 trade in real stories, step 1b and step 3 (24 Dec; `docs/design/trade-1b.md`). The plot step asks what a new person sells; the next page is told of the deals; a finished deal is not charged again; a sale in words to a shopkeeper pays what the counter pays. Marks 1 to 5 pass, mark 4 on its limit; mark 6 holds for priced things. **Next:** Ryan tries the screen; the deal's line could say plainly who paid.
- #365 a map for each act (24 Dec, live; `docs/design/map-acts.md`). Nothing opens a second map until #327 does.
- #381, #387, #393 why every page sounds the same (23 Dec, offline part live; `docs/design/same-pages.md`). `RPGGen.Eval sameness <run>` measures it. The wordings are being tried on the branches below.

**Counted or tried, then parked. Read the design before you take one up:**

| Ticket | Record | What would reopen it |
|---|---|---|
| #273 chained checks | `chained-checks.md` § 10 | #428 mended, then new marks and a new blind set |
| #276 ordinary ties | `ordinary-ties.md` | the question's noise measured first |
| #490 asking a price buys it | `ask-or-pay.md` | A design that does not ask the Resolver twice (it then makes things of its own) |
| #384, #391, #410 who moved | `who-moved.md` § 7, 8 | pages from new player lines |
| #412, #430 promises paid twice or by another | `promise-once.md`, `paid-again.md` | #412's small rule waits for a decision |
| #420 told gains | `told-gains.md` | a reader that may say "somebody not listed" |
| #444 a secret told unearned | `untold-secret.md` | #507 lands: then its `Hides` field |
| #380 the first mystery has nothing behind it | `first-mystery.md` (code on `claude/truth-380-call`): better plans, but the pages tell it hardly more often (10 of 24 stories, head 8) | #507 lands: then one test with a player who asks, marks in `first-mystery-next.md` |
| #415 nobody made | `nobody-made.md` | harm seen in play |
| #455, #450 what a hero picks up or puts down | `picked-up-put-down.md` § 8: 4 of 16 let-go things leave the hero | finds go missing in play; then a yes/no question and a wider trigger |
| #493, #497 somebody arrives twice; talk pages built alike | `arrives-again.md`: two forms each | #493: a way to show the last page that cannot be copied |
| #425 a creature made twice | `made-twice.md` | none seen so far |
| #428 a shot after a lure | `blow-at-thing.md` § 7 | seen in Ryan's own play |
| #478 targets only described | `described-targets.md` (branch `claude/described-targets-478`) | met in Ryan's own play |
| #371, #372 the shot line from the page | `picture-moment.md` | another design, on new pages; #372 alone perhaps |
| #376, #377, #378 portraits | `portraits.md` | a shot line that knows who does what (#371 failed) |
| #351 names of checks | `one-check-list.md`, `forced-names.md` | a cure that also stops the needless roll |
| #317, #322 getting ready to strike | `ready-question.md` (code on `claude/ready-is-not-attack-317`) | lines from stand-offs like the failed ones, and a new blind set |
| #283 breath under water | `breath.md` | count again since #277, #281 and #293 |
| #253 people as their own agents | `npc-agents.md` § 13 | — |
| #298 options panel | `options-panel.md` § 10 | Ryan's five questions, after play |
| #387 pages that end on a noise | `docs/design/page-endings.md`: two designs; the second passed seven gate marks and failed the place | A design that quiets the beats (#472's did not); then "end where the beat ends" (`efb60fad`) with something that keeps the place |
| #383 threats only heard | `docs/design/heard-threats.md`: the question failed two of five blind marks | Count again now that #339's clocks are gone (#472 changed nothing); then a different design |
| #436 small acts no page tells | `lost-acts.md` § 9: the note leaves 6 of 57 against 8 | A count that head loses enough of them now (4 of 47 pages); the unseen set is unread |
| #426 people point to places that are nowhere | `local-names.md` § 10: 7 of 33 against 11 of 28, 4 secrets told; only the one rule for the same place landed | A design that chooses the place first, as a closed choice, by a writer who does not see what the DM hides |
| #486 a clue whose holder is lost moves to a new one | `clue-healing.md`, `clue-facts.md` § 6 (code on `claude/heal-clues-486`) | #380's arm C lands: a beat then has a cause for a clue to tell |
| #492 a foe who can speak says what they want | `dangers.md` § 15: 31 of 39 against 8 of 38, but 3 of 11 plain answers were struck | #509 is mended: an answer needs no roll |
| #502 the page goes to another place than the one named | `swapped-place.md` § 7: a question on the move sends back 1 of 43 wrong ones | A design that knows how the ways run, or play shows it often (1 in 22 of the moves asked about in saved play) |
| #472 beats that end on a noise | `docs/design/beat-noise.md` § 4: shorter beats end on a noise as often | A design that is not about length, with a mark on the page's own ending; 120 unread pages wait in `gate-pages.json` |
| #471 who paid at the counter | `trade-1b.md` § 11 (code on `claude/deal-payer-471`) | the page told that the sold thing is the trader’s for good, on a new set |
| #474, #454 a gift told and never made | `never-made-gift.md` (code on `claude/never-made-474`) | such a gift lost in real play |
| #435 moved, but still on the way | `on-the-way.md` § 7, `on-the-way-cause.md` | the Storyteller's line and "did they all go?" both failed; #336 tries it without a question |
| #327 the world first: a story planned over rolled parts | `world-first.md` §§ 14 to 16 | another way to stop today's plans of one world from being nearly all one story |

## Next step

The board has the order (`gh project view 1 --owner Ryan-Palmer --web`). Work in progress on 24 December, with its branch (`claude/…`):

| Work | Branch |
|---|---|
| #335 the turning point at its place; #336 events that wait; #337 a wrong belief; #339 no clocks | `act-one-arrival-288`, `events-336`, `belief-337`, `clocks-go-339` (must not land; `clocks-alone-339` did) |
| #272, #334 side jobs | `side-jobs-272` |
| #319 animal companions | `animals-319-74497b` |
| #382, #392 refused and false acts | `refused-acts-392` |
| #399, #400 fights on the page | `round-pages-400-224423`, `won-tries-400` |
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
- #393: does a page ever repeat the page before it almost word for word? 1 of 411 turn pages did, after the same failed act was tried again.
- #339: do scenes still get their answer without the clocks? 16 against 24 in the test, but it varies a lot between runs.

## Later (ideas outside the current phase)

New ideas go to GitHub as issues, not here: https://github.com/Ryan-Palmer/RPG-Gen/issues and the board https://github.com/users/Ryan-Palmer/projects/1 (lanes Backlog, Next, In progress, Waiting on Ryan, Done; labels `decision`, `rules`, `eval`, `pictures`, `ui`, `voice`, `infra`, `phase-N`).
