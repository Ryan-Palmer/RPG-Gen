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
| #317, #322, #520 getting ready to strike | `answers-and-attacks.md`, `ready-question.md` | #509's question is in play. "Draws a sword to strike" still counts as a blow; plain moves are still refused as attacks |
| #323 the plan makes mostly men | `plan-people.md` | Code can tell what names suit a world |
| #351 names of checks | `one-check-list.md`, `forced-names.md` | A cure that also stops the needless roll, against today's build; the blind set is unread |
| #371, #372, #376 to #378 pictures and portraits | `picture-moment.md`, `portraits.md` | A shot line that knows who does what, on new pages; #372 alone perhaps |
| #380 nothing behind the first mystery | `first-mystery-next.md`, `earned-shown.md` | Truths made to be told or shown from the start: on paper first |
| #383 a danger neither comes nor goes | `waiting-dangers.md` | A new idea on paper; "it waits" was the answer that failed |
| #387, #472 pages that end on a noise | `page-endings.md`, `beat-noise.md` § 4 | A design not about length that quiets the beats, marked on the page's own ending; then "end where the beat ends" (`efb60fad`) with something that keeps the place. 120 pages are unread |
| #412, #430 promises paid twice or by another | `promise-once.md`, `paid-again.md` § 6 | #412's small rule waits for a decision. #430: seen in Ryan's play, or a record of what each payer has paid and why |
| #425 a creature made twice | `made-twice.md` | Seen in play, or doubles that are fought become common |
| #426 people point to places that are nowhere | `local-names.md` § 10 | The place chosen first, as a closed choice, by a writer who does not see what the DM hides |
| #428 a shot after a lure | `blow-at-thing.md` § 7 | Seen in Ryan's own play |
| #435, #384, #391, #410, #552 page and log disagree on the place | `who-moved.md` § 7, 8; `page-place.md` § 8; `on-the-way.md` § 7; `on-the-way-cause.md`; `where-the-line-goes.md` § 14; `walk-stays.md` § 11 | A design that carries what earlier pages said, or has the page name its place |
| #435 one hero goes and all are moved | `one-goes.md` | Ryan minds it in play |
| #436 small acts no page tells | `lost-acts.md` § 9 | A count that head loses enough of them now; the unseen set is unread |
| #440 an act nobody wrote | `invented-acts.md` § 8 | The closed question of § 8, on paper only |
| #450, #455 what a hero picks up or puts down | `picked-up-put-down.md` § 8 | Finds go missing in play; then a yes/no question and a wider trigger |
| #453 a journey by typed words | `typed-journeys.md` | Ryan types a journey and the page does not go |
| #471 who paid at the counter | `trade-1b.md` § 11 | The page told that the sold thing is the trader's for good, on a new set |
| #474, #454 a gift told and never made | `never-made-gift.md` | Such a gift lost in real play |
| #476 a spell's target gets an order | `stray-orders.md` | An orders call that gives a mere target none; 60 lines are unseen |
| #486 a clue moves to a new holder | `clue-healing.md`, `clue-facts.md` § 6 | #380 gives a beat a cause for a clue to tell |
| #490 asking a price buys it | `ask-or-pay.md`, `ask-or-buy.md` § 9 | A design in which neither the answer, the beat nor the person's own words close the deal; the question itself is sound |
| #492 a foe who can speak says what they want | `dangers.md` § 15 to 17 | The next step at the end of § 16; "an answer needs no roll" was built and failed |
| #493, #497 arrives twice; talk pages built alike | `arrives-again.md` | #493: a way to show the last page that cannot be copied |
| #495, #527 a torch burns again; somebody who left is there | `state-forgets.md` | Seen in Ryan's own play |
| #498 a thing told is missing on arrival | `told-places.md` § 4 | A different question, and new pages |
| #502 the page goes to another place than the one named | `swapped-place.md` § 7 | A design that knows how the ways run, or play shows it often |
| #506 people on the road hold one thing back | `travellers-tell.md` | Places that come with their kind and people (#327, #514) |
| #513, #487 a hero spoken to acts; quiet words played as the deed | `talk-acts.md` | One question with fixed marks, not run |
| #528 a bad wound never mentioned again | `bad-wounds.md` § 8 | Ryan misses it in play, or a yes to one line written by code |
| #561 the story plan without steps | `plan-steps.md` | A set of plans large enough to tell a small harm |

## Next step

The board has the order and what is in progress: https://github.com/users/Ryan-Palmer/projects/1. New ideas go to GitHub as issues, not here (labels `decision`, `rules`, `eval`, `pictures`, `ui`, `voice`, `infra`, `phase-N`).

For every run: never judge a mark across a change of LM Studio's engine (`docs/evals.md`, #427); after a change to a prompt, schema or Core rule, record `compass` and `skirmish` again once, on the merged branches.

SRD text: `.run/srd/srd.txt` (if missing, extract it again with `.run/tools/Scripts/python.exe` and pypdf).

## For Ryan

- #360: the choices of play still open in `srd-audit.md`, "For Ryan". #480: three matters of taste from the second walk as a new player.
- Holly: since the `HF_HOME` move, start Holly once to see that it still finds its models.

**To watch in play:**

- Secrets and scenes: does a secret come too early, on a mere smell or sound (#303)? Do scenes still get their answer without the clocks, 16 against 24 in the test (#339)?
- Fights: does a clever act feel worth it (#398)? Do near foes strike fairly as the party leaves (#397)? Does it matter that one hero left out of a fight line is not noticed (#318)?
- Pages: are the evenings you write played (#338, #436)? Does a page repeat the page before it almost word for word, as 1 of 411 did after the same failed act (#393)? Does the next book feel like a repeat (#223)?
