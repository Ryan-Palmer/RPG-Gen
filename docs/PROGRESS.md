# Progress

[![CI](https://github.com/Ryan-Palmer/RPG-Gen/actions/workflows/ci.yml/badge.svg?branch=v2)](https://github.com/Ryan-Palmer/RPG-Gen/actions/workflows/ci.yml?query=branch%3Av2)

Read `CLAUDE.md`, then this file, then the current phase in `docs/PLAN.md`.

This page holds only open work, in about 80 lines. A new entry goes first under "Open now", three lines at most, with its design page. When its ticket closes, or is parked, it becomes one line in `docs/history/progress-2026-12.md`; a parked one also gets one short row below. Pages named here without a folder are in `docs/design/`. Decisions: `docs/DECISIONS.md` (index at the top).

## Current phase: 6 — Long stories and quality

The storybook can be played in full: pictures, voices, music, fights, spells, travel and a map, a story arc, side jobs, sequels. Ryan has not held a play checkpoint yet.

- [ ] Play checkpoint: Ryan plays the full storybook (#155).
- [ ] A book can end: act 1 is seldom left (#288).
- [ ] Long-story soak of 50 pages or more (#32), and the story judge calibrated on Ryan's scores (#33).

## Open now

- **#531, part A** (28 Dec): robbers ask for half of the party's gold and leave once it is paid. Built on `claude/ransom-531`. M1, M2, M5 and M6 pass; M3 and M4 have no failure but are two paid fights short (`run ransom-three`, 4 GPU minutes). **Not for v2 until then** (no switch). Part B, a robber who takes a fallen hero's gold, waits until part A has been played. `docs/design/robbers.md` sections 7 to 10.
- **#561** (28 Dec), not in v2: the plotter writes aims, not clocks that move, and reads about 145 tokens less a page. The story plan's half passed its marks and is parked. **Next:** gate and land `claude/plotter-aims-561`; no recording is needed. `docs/design/plan-steps.md`.
- **#319** (25 Dec, live f6ef29d0): an animal can join the party with its own stat block; mark 6 failed, accepted by Ryan. `docs/design/animals.md`.
- **#339** (25 Dec): the clocks are gone: no front moves by a count of pages, and no stall nudge comes. Nine stories an arm: pages that answer the player 85% against 79 to 80%, stuck pages 5% against 7%; the first run missed by one page and stands. **Left:** the pushes, until a turn can start at its place. `docs/design/clocks-339.md`.
- **#484** (25 Dec): the places that the three sample worlds tell of are there from page 1, and "the customs house" is the Customs House. The first run failed mark M4 and stands; with a mark that counts the state against the page, on new lines, all pass (named place wrong 6 to 0 of 15). **Left:** #502, the page swaps one place for another. `docs/design/missing-place.md`.
- **#476** (25 Dec), parked: a hero who is only a spell's target may still get a refused order. The closed question dropped 2 of 37 true acts (1 allowed); 60 unseen lines are left. `docs/design/stray-orders.md`.
- **#393** (25 Dec): both writers read the whole last page, except on a round page, and contradict it less: 18.5 of 102 pages against 46 (6.5 against 45 in the first gate). All marks pass, in play too. #381 and #388 failed: the stock words are Gemma's own. First words come no later. `docs/design/same-pages.md`.
- **#482** (25 Dec): a later story in the same world gets another kind of trouble, picked by code: 6 of 48 pairs are the same story against 32. A live start waits 2.7 s more. `docs/design/another-story.md`.
- **#288** acts in another shape (Ryan, 25 Dec): an act's event waits at its place and finds tell the way, in every act (#469, live 27 Dec; `event-place.md`, `way-on.md`). Act 1 ended in 1 of 12 stories. **Next:** one page, no GPU: why does act 1 not end? Known gaps: #549, #550.
- **Rehearsal** (25 Dec): six long stories on e137a9f7b beside six of 22 Dec, blind readers. No crash and no hero lost. 3 of 6 stop in one scene, 5 of 6 hold a danger that never comes, tries find nothing in all six, and two people die against the player's words. `docs/design/rehearsal.md` section 5.
- **#435** (25 Dec): the map's button moves the party to a place near by in code: 21 of 24 presses, 14 before. A question for typed lines failed three tests and is gone (`where-the-line-goes.md`, section 14): about half of the typed lines that take the party away move it. **Next:** whole stories need a reason to go on (#469). One hero goes and all are moved: always so, about one page in two stories, rests (`one-goes.md`).
- **#480** (24 Dec): the second walk as a new player, desktop, phone and keyboard; `tests/e2e/walk.spec.ts`. The library's form is kept over a reload, and somebody deleted in another tab can be saved as somebody new. **Left:** three matters of taste for Ryan.
- **#440** (24 Dec): two heroes at one act roll once, with help (`Core/Rules/Helping.fs`, `docs/design/one-roll.md`). The new Interpreter sentence against acts nobody wrote does not land; Backlog.
- **#433** (24 Dec): page 0's record tells the event the book opens with, to every later step; #386's line is gone. Mark 4 failed (92 of 96), Ryan accepts it with the corrected name check. `docs/design/story-bugs.md` § 3. **Left:** #434, the crate or boat itself.
- **Bug hunt 2** (merged 24 Dec): 14 bugs in travel, nights, trade and rewards, each with a test. #464 to #468 followed the same day. Left: in #465, goods newly made and refused are still paid for.
- **#456** (merged 24 Dec): a missing thing refuses an act only when the act needs it; hiding with no opponent here is a DC 15 check. The cheating check beside head found no harm (scripted cheats 5 of 44 on both, honest guards refused 0 of 45, head 2); only 1 refusal was let go, an honest one. `docs/design/wrong-refusals.md`. Left: #473, counted at 1 in 1,900 answers and parked (`docs/design/refused-changes.md`).
- #449 a told gift goes to the hero it was given to (24 Dec; `docs/design/new-thing-holder.md`; mark 7 failed, Ryan accepts it). **Left:** with #379 2 of 36 gifts are lost, before it 3 (#474).
- #329 gold only, 1 gold is the smallest, with #382's part: a failed look gives no clue (24 Dec; mark 2 failed, Ryan accepts it). **Left:** #328 step 3, #414's panels, #382's refused acts.
- #442 people fight with their own things, or bare hands (24 Dec, live; `docs/design/own-things.md`). Last set: no stray club in 20; the thing is named on 8 of 20 (15 needed, failed), as only 9 fights began.
- #434 the opening's crate or boat: closed, nothing built; on today's build a player could notice something wrong in 3.5 of 39 tries, 13 before (24 Dec; `docs/design/opening-thing.md`).
- #362 smaller Core and Engine: groups 1 and 2 are live; it waits for the branches that change `Pipeline.fs`, `Resolve.fs`, `Settle.fs` and `Combat.fs`.
- #328 trade in real stories, step 1b and step 3 (24 Dec; `docs/design/trade-1b.md`). The plot step asks what a new person sells; the next page is told of the deals; a finished deal is not charged again; a sale in words to a shopkeeper pays what the counter pays. Marks 1 to 5 pass, mark 4 on its limit; mark 6 holds for priced things. **Next:** Ryan tries the screen; the deal's line could say plainly who paid.
- #365 a map for each act (24 Dec, live; `docs/design/map-acts.md`). Nothing opens a second map until #327 does.
- #381, #387, #393 why every page sounds the same (23 Dec, offline part live; `docs/design/same-pages.md`). `RPGGen.Eval sameness <run>` measures it. The wordings are being tried on the branches below.
- **#288** an act's event waits at its place, in every act (#469, live). Act 1 ended in 8 of 21 long stories, 2 of 12 in generated worlds; the causes are spread, and no one change ends it (`act-unended.md`). **Waits for a yes:** a pressed way brings the event with it, a small gain.
- **#551** every event gets a place, so that the old push can go: counted, and not shown yet that it can (`act-places.md`).
- **#560** a place made inside a place: part 1 is live; part 2 is one closed question on paper and waits for a yes (`place-in-place.md`).
- **#486** another event becomes the turning point when its person dies: live. **Left:** the dead one's part given to somebody else, by the reviser (`clue-moves.md`).
- **#365** a map for each act: the sheet and the road are live. **Left:** a land for act 2 to stand on (`map-acts-build.md`).
- **#328** trade: live. **Next:** Ryan tries the screen. **Left:** the deal's line could say who paid (#471, parked).
- **#362** smaller Core and Engine: groups 1 to 4 are live. **Left:** `Pipeline.fs` and `Resolve.fs`, after #515, #531 and #560.
- **#515** a story from a campaign file, **#531** robbers take gold (`robbers.md`), **#459** obstacles written by hand: in progress, see the tickets.
- **#337** the goal the party believes: `claude/belief-337` cannot land as it is (`book-shape.md`).

## Counted or tried, then parked

Read the page before you take one up. The figures are there, or in the history file under "Parked, the figures".

| Ticket | Record | What would reopen it |
|---|---|---|
| #273 chained checks | `chained-checks.md` § 10 | #428 mended, then new marks and a new blind set |
| #276 ordinary ties | `ordinary-ties.md` | The question's noise measured first |
| #283 breath under water | `breath.md` | Count again since #277, #281 and #293 |
| #288 pointing again; going-away words | `act-end.md`, `event-waits.md` | Another design; 80 blind lines are unread |
| #298 options panel | `options-panel.md` § 10 | Ryan's five questions, after play |
| #317, #322, #520 getting ready to strike | `answers-and-attacks.md`, `ready-question.md` | #520 seen in Ryan's play; #322's plain moves counted again (not done since #509) |
| #323 the plan makes mostly men | `plan-people.md` | Code can tell what names suit a world |
| #351 names of checks | `one-check-list.md`, `forced-names.md` | A cure that also stops the needless roll, against today's build; the blind set is unread |
| #371, #372, #376 to #378 pictures and portraits | `picture-moment.md`, `portraits.md` | A shot line that knows who does what, on new pages; #372 alone perhaps |
| #380 nothing behind the first mystery | `first-mystery-next.md`, `earned-shown.md` | Truths made to be told or shown from the start: on paper first |
| #383 a danger neither comes nor goes | `waiting-dangers.md` | A new idea on paper; "it waits" was the answer that failed |
| #387, #472 pages that end on a noise | `page-endings.md`, `beat-noise.md` § 4 | A design not about length that quiets the beats and keeps the place; 120 pages are unread |
| #412, #430 promises paid twice or by another | `promise-once.md`, `paid-again.md` § 6 | #412: a decision on its small rule. #430: seen in Ryan's play |
| #425 a creature made twice | `made-twice.md` | Seen in play, or doubles that are fought become common |
| #426 people point to places that are nowhere | `local-names.md` § 10 | The place chosen first, as a closed choice, by a writer who does not see what the DM hides |
| #428 a shot after a lure | `blow-at-thing.md` § 7 | Seen in Ryan's own play |
| #435, #384, #391, #410, #552 page and log disagree on the place | `page-place.md` § 8, `walk-stays.md` § 11, `who-moved.md` § 7, 8, `on-the-way.md` § 7 | A design that carries what earlier pages said, or has the page name its place |
| #435 one hero goes and all are moved | `one-goes.md` | Ryan minds it in play |
| #436 small acts no page tells | `lost-acts.md` § 9 | A count that head loses enough of them now; the unseen set is unread |
| #450, #455 what a hero picks up or puts down | `picked-up-put-down.md` § 8 | Finds go missing in play; then a yes/no question and a wider trigger |
| #453 a journey by typed words | `typed-journeys.md` | Ryan types a journey and the page does not go |
| #471 who paid at the counter | `trade-1b.md` § 11 | The page told that the sold thing is the trader's for good, on a new set |
| #474, #454 a gift told and never made | `never-made-gift.md` | Such a gift lost in real play |
| #486 a clue moves to a new holder | `clue-healing.md`, `clue-facts.md` § 6 | #380 gives a beat a cause for a clue to tell |
| #490 asking a price buys it | `ask-or-pay.md`, `ask-or-buy.md` § 9 | A design in which answer, beat and spoken words all leave the deal out |
| #492 a foe who can speak says what they want | `dangers.md` § 15 to 17 | The next step at the end of § 16; "an answer needs no roll" was built and failed |
| #493, #497 arrives twice; talk pages built alike | `arrives-again.md` | #493: a way to show the last page that cannot be copied |
| #495, #527 a torch burns again; somebody who left is there | `state-forgets.md` | Seen in Ryan's own play |
| #498 a thing told is missing on arrival | `told-places.md` § 4 | A different question, and new pages |
| #502 the page goes to another place than the one named | `swapped-place.md` § 7 | A design that knows how the ways run, or play shows it often |
| #506 people on the road hold one thing back | `travellers-tell.md` | Places that come with their kind and people (#327, #514) |
| #440, #476, #487, #513 an act or an order nobody wrote | `talk-acts.md` § 4, `invented-acts.md` § 8, `stray-orders.md` | A player meets it; then the one question of `talk-acts.md`, marks fixed, not run. #476: 60 lines are unseen |
| #528 a bad wound never mentioned again | `bad-wounds.md` § 8 | Ryan misses it in play, or a yes to one line written by code |
| #561 the story plan without steps | `plan-steps.md` | A set of plans large enough to tell a small harm |

## Next step

The board has the order: https://github.com/users/Ryan-Palmer/projects/1. New ideas go to GitHub as issues, not here: https://github.com/Ryan-Palmer/RPG-Gen/issues.

For every run: never judge a mark across a change of LM Studio's engine (`docs/evals.md`, #427); after a change to a prompt, schema or Core rule, record `compass` and `skirmish` again once, on the merged branches.

SRD text: `.run/srd/srd.txt` (if missing, extract it again with `.run/tools/Scripts/python.exe` and pypdf).

## For Ryan

- #360: the choices of play still open in `srd-audit.md`, "For Ryan". #480: three matters of taste from the second walk as a new player.
- Holly: since the `HF_HOME` move, start Holly once to see that it still finds its models.

**To watch in play:**

- Secrets and scenes: does a secret come too early, on a mere smell or sound (#303)? Do scenes still get their answer without the clocks, 16 against 24 in the test (#339)?
- Fights: does a clever act feel worth it (#398)? Do near foes strike fairly as the party leaves (#397)? Does it matter that one hero left out of a fight line is not noticed (#318)?
- Pages: are the evenings you write played (#338, #436)? Does a page repeat the page before it almost word for word, as 1 of 411 did after the same failed act (#393)? Does the next book feel like a repeat (#223)?
