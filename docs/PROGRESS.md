# Progress

[![CI](https://github.com/Ryan-Palmer/RPG-Gen/actions/workflows/ci.yml/badge.svg?branch=v2)](https://github.com/Ryan-Palmer/RPG-Gen/actions/workflows/ci.yml?query=branch%3Av2)

Read `CLAUDE.md`, then this file, then the current phase in `docs/PLAN.md`.

This page holds only open work, in about 80 lines. A new entry goes first under "Open now", three lines at most, with its design page. When its ticket closes, or is parked, it becomes one line in `docs/history/progress-2026-12.md`; a parked one also gets one short row below. Pages named here without a folder are in `docs/design/`. Decisions: `docs/DECISIONS.md` (index at the top).

## Current phase: 6 — Long stories and quality

The storybook can be played in full: pictures, voices, music, fights, spells, travel and a map, a story arc, side jobs, sequels. Ryan has not held a play checkpoint yet.

- [ ] Play checkpoint: Ryan plays the full storybook (#155).
- [ ] A book can end: act 1 is seldom left (#288).

## Open now

- **#582** the plan's dangers can be fought (`real-dangers.md`): real stat block, attacks after a warning, one or two of its own on the road; a turning point pays each hero a High award once.
  **Next:** when `claude/deed-turns` comes in, `Xp.turningPointXp` pays on a deed or a won fight, nothing when the heroes just leave. Then: few plans have a danger that attacks (section 20), and what is seen beside it (section 21).
- **A great moment waits for a deed** (evening 5): a design with counts, nothing built (`deed-turns.md`). 58 of 67 turning points came with no act of the heroes. **Next:** two decisions in its section 7.
- **#582** the plan's dangers can be fought (`real-dangers.md`): a turning point pays each hero a High award once. **Next:** the danger of an act gets a real stat block and attacks; then threats on the road from it.
- **A great moment waits for a deed** (evening 5): built, gated on `claude/deed-turns`, measured in `deed-turns.md` section 5. The act ends by what the heroes do, and the last page answers from the log. **Left:** six last acts beside head for a blind reader (marks 4 to 6); how a last act ends in Ryan's play; joined with experience on `claude/acts-and-dangers`.
- **#288** stories that get stuck: events are told on arrival, and typed words that set out for a told place are the map's button (`typed-go.md`; missed its mark, 9 of 22 unseen wordings, and none moved wrongly). **Left:** the place is reached and nothing comes (`event-due.md`: that design was too weak), one hero goes and the other stays (#574).
- **#560** a place made inside a place: live for places not entered at once. **Left:** copies that the party enters on the page that makes them (`place-in-place.md`).
- **#486** another event becomes the turning point when its person dies: live. The dead one's part given to somebody else failed both wordings and is parked (`lost-part.md`).
- **#365** a land for each act, with the journey between them: live (`map-acts-build.md`). The end of act 1 now mostly says why to go on (7 of 9 plans, two of them weakly). **Left:** Ryan judges it in play.
- **#328** trade: live. **Next:** Ryan tries the screen. **Left:** the deal's line could say who paid (#471, parked).
- **#582** ready for the full play test: 108 of 165 lines of the mechanics sheet right, played once; 32 faults, worst first, in `mechanics-sheet.md` section 5. **Next:** mend them by cause, several sessions at once, after 12:00 UTC on 30 December; then the sheet three times, then a bug hunt.
- **#516** a new story in a known land, by name or by "Surprise me": live, eleven lands; acts 2 and 3 go to other known lands of the same world (`known-lands.md` section 11). **Left:** no whole story has been played in one.
- **#362** smaller Core and Engine: groups 1 to 5 are live (5: `Resolve.fs`). **Left:** `Pipeline.fs` (`writeTurn`, about 700 lines), after #365.
- **#515** a story from a campaign file: live. **Left:** pages go against the file in 2 of 3 stories, mostly after a failed look; the direct ways to an event that the file does not have; a page that wrongly shows a person with the heroes counts as having brought them (`campaign-file.md`). **#531** part B, a robber who takes a fallen hero's gold: after Ryan has played part A.
- **#337** the goal the party believes: `claude/belief-337` cannot land as it is (`book-shape.md`).

## Counted or tried, then parked

Read the page before you take one up. The figures are there, or in the history file under "Parked, the figures".

Folded on 29 December (closed; the kept ticket has their counts and next steps): #317, #322 into #520; #440, #476, #487, #513 into #232; #552 into #435; #372, #378 into #371.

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
| #383 a danger neither comes nor goes | `hung-threats.md` § 12, `left-out.md`, `waiting-dangers.md` | Why pages hang even when a danger began; an unseen list for the kind question. Pages that leave a foe out are not the cause to mend (`left-out.md`: 3 faults in 149 pages read) |
| #383 whoever follows a sign finds somebody | `signs-followed.md` § 9 | Not another question about the player's act: two have failed on unseen sets |
| #383, #568 "nobody is there", told as a fact | `signs-nobody.md` | The next rehearsal, with the sound filter in, still has as many hung pages. Marks and an unread set are ready |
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
| #568 a line after a lost look | `lost-look.md`, `lost-look-reacts.md` | Ryan misses it in play; then "somebody who is there reacts", judged by which page players choose |
| #574 a roll swallows a walk (91 of 266 going lines) | `swallowed-walk.md` | A question that tells one hero from all; it failed its harm mark twice |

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
