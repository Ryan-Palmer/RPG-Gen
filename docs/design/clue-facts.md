# Clues that can move (#486): a redesign, parked on 25 December (section 6)

**Parked, and not in v2.** The code, the scripts, the sheets and the readers' answers are on the branch `claude/heal-clues-486` only. The result is in section 6. Sections 1 to 4 are the
page as it was agreed before any tuning.

25 December 2026. Written to replace sections 3 and 4 of `clue-healing.md`. Ryan's words: "if a key character is killed or otherwise made unable to deliver
the clue, it is worked into some other character / plot point".

**The proposal: the plan writes each clue as a fact, not as a sight of the scene. Then code can move it with its own words, and the model only says who could have it.**

## 1. Why

Test B failed on new words (9 of 23 good). So: keep the old words? `clue-healing.md` section 4 refused "the old words again", without a reason or a test. Now tested, no GPU, two readers
with different briefs on two different models (`spikes/heal-486/words/` and `words.fsx` there, on the branch):

| Old words, nothing rewritten | Both readers say yes |
|---|---|
| Test B's 23 cases (read before, so tuning only): stands at a possible new holder | 7 of 23; none of the 5 runaways |
| 60 clues that a person or a thing holds, from saved plans: somebody else could give it | 19 of 60 |
| the same 60: at least the body, or what is left, could show it | 28 of 60 (one reader alone: 34) |

**Two in three cannot move to somebody else.** Each reader alone says the same (23 and 22 of 60 can). Most show the holder in the act: "A frantic, wet coughing sound comes from behind
the piles of drying kelp", "A man is seen hunched over a pile of wreckage". When the holder is gone, so is the clue.
Of the 11 that both readers call a thing to know, 7 can move. Of the other 49, 12 can. (Few clues, and it is a link, not a proof.)

**Both ways together are not enough either.** The new words were good in 9 of the 23 cases, the old ones stand in 7, and 4 are in both: 12 of 23.

It comes from the plan's request, which wrote 59 of the 60: a route is "what the party could see, hear, find or be told".

**The plotter's clues are half the same kind** (60 of them, one a story, not on the party's own gear, `plotter.fsx` on the branch, the same two readers):

| Both readers say | The plan's 60 | The plotter's 60 |
|---|---|---|
| somebody else could give it | 19 | 23 |
| at least the body, or what is left, could show it | 28 | 43 |
| it is a thing to know | 11 | 34 |

They are no better at moving to somebody else, and worst when a person holds them: 7 of 28. But they mostly sit on a thing or a mark (a seal, a scrap of parchment, a stained hand), so the
dead can keep them. Of the clues that people and things held in 3,090 saved stories, not on the party's own gear, the plotter wrote more than the plan. So after this change:

- a plotter's clue whose holder **dies** can mostly be saved, by the body;
- one whose holder **flees or turns hostile** mostly cannot, until the plotter's request changes too. Gates 1 and 2 test the plan's clues only. Gate 3 has both kinds and
  reports them apart. The plotter's request is a change of its own, after gate 3, by the same wording if that holds.

## 2. The change

1. **A clue is a fact.** One sentence that is still true tomorrow and in another place, and that does not say who gives it or how. Not "Old Gilly mutters about something lost to the waves"
   but "A chest went over the side in the last swell". The holder stays beside it, as now: who knows it, or where it can be seen. The Narrator, who already gets both, shows it on
   the page. Wording only, no new field: the route in `ArcPrompts`. The plotter's clue follows only if its own reading says so. The beat's lead, which the
   notebook keeps as the secret, is often a sign too ("a strange, rhythmic humming vibrates through the wet pebbles"). A move does not need it, so it stays as it is.
2. **A move changes the holder and nothing else.** When a holder is lost, code goes down its list (as in `clue-healing.md`: what is left of the holder first, then people met, then known
   places) and asks one closed question each: could this one naturally know or show this, as it is worded? The first yes takes it. No yes: all is as today.
3. **Code gets smaller.** The writer, its schema, its retry, its checks and the clue's `Was` field all go. When a holder is lost, and who may be asked, stay as built and tested (test A).

A clue about the holder's own person has the body and the place where they fell at the top of the list.

## 3. What it may cost

- **It changes every story, not only those with a loss.** A fact may be told too plainly, or make dull pages. So the play check (gate 3) can stop it.
- A fact may give the beat away, or be too vague to point at it. Gate 1 counts both.
- **Facts and places pull against each other.** A person can tell a fact; an empty place must show it. Of the possible holders in test B 15 of 25 are places, mostly where the holder fell,
  and nearly every case had one holder only. So "nobody" may come often. Tuning measures it before any mark for it is set.
- **Enemies and runaways stay weak.** They leave nothing behind, and in more than half of the planted cases nobody else is free to have the clue. This does not mend that.
- `compass` and `skirmish` hold the plan's request, so both must be recorded again, in play mode. (They hold no plotter request.)

## 4. The gates

Wording is tuned on the 57 spent worlds only. Then **60 new worlds by a fresh author**, not seen before by anybody who tunes: test B got 23 cases from 57, so 60 give about 24. The two
readers have different briefs and models. Items are shuffled and unlabelled. Another number of cases: the same shares, rounded up for "at least" and down for "at most".

**Gate 1, the plan's words.** On each new world, the same plan gets its routes twice: today's wording and the new one. 40 worlds, one held clue from each arm, 80 items.

1. New: somebody else could give it, both readers: at least 28 of 40. (Today about 13 of 40.)
2. New: its own holder could naturally have it, both readers: at least 36 of 40.
3. New: gives the beat away: at most 4 of 40 for either reader, and at most 2 more than today's.
4. New: points to its beat, both readers: no more than 2 fewer than today's. A vague fact must not pass.

**Gate 2, the move.** Losses forced as in test B, 24 cases on the same worlds, and 12 holders that are wrong on purpose. Test B had no hostile case only because the kinds took
turns: 9 of its 57 openings could give one, the same 9 that can give a runaway. Now those openings go to enemies and runaways first, so about 9 of the 24, and dead and destroyed give the rest.

1. The clue moves in at least so many of 24: the number is frozen after tuning and before the new worlds are used, and is never under 12. Today's words give 7 of 23.
2. Of those that move, at least 5 in 6 are good for both readers: the holder could have it, and nothing is against a page.
3. Against a page: at most 1 for either reader.
4. The question refuses at least 10 of the 12 wrong holders.

Reported by kind of loss, and by kind of holder (person, place, thing).

**Gate 3, play.** Whole stories, today's build against the new one from the same openings, with today's build run twice first for the noise. The new one finds no fewer clues and earns no
fewer secrets than today's by more than that noise. A blind reader does not prefer today's pages in more than 6 of 10 pairs.

Gate 1 fails: stop there, and healing is parked with its reason. Gate 2 fails: the facts may still be worth having, but that is another decision. Nothing is merged before gate 3.

**GPU:** gates 1 and 2 need 60 openings at about 34 s each (measured in test B), so about 35 minutes, plus a few for the short calls. Tuning and gate 3 are asked for on their own, with minutes.

## 5. Agreed on 25 December, and how tuning is done

The coordinator agreed to this page: tuning takes at most 10 GPU minutes and two wordings; the new worlds only if tuning reaches gate 1's marks on the spent ones; the coordinator is asked before
gate 3; if gate 1 fails, healing is parked and there is no third design.

- **With #380's arm C** (`claude/truth-380-call`): each beat gets a truth, who or what is behind it and why, and the notebook keeps that as the secret in place of the lead. That helps here.
  Its request for routes adds that a clue does not state "the truth behind it", in the same line as this wording; those words stay. C failed in play and waits for #507, so tuning is on today's plan; if C lands later, the wording is
  checked on top of it then. The request for routes is the same in the test build and in today's v2.
- **`tune.fsx`, on the branch:** 30 of the 57 spent worlds. The routes of act 1 are asked again on the saved plans, with today's wording and with wording one, one held clue a world and arm. Wording two, if it is
  needed, is written from the faults that the readers find in one. The readers' briefs are `gate1-reader-a.md` and `gate1-reader-b.md`, on the branch; the same ones serve gate 1.
- **Gate 1's marks for 30 worlds:** at least 21 can be given by somebody else; at least 27 have a holder who could have it; at most 3 give the beat away, and at most 1 more than today's; at
  most 1 fewer point to the beat than today's.

## 6. Tuning (25 December)

**Wording one: not enough.** 6.0 GPU minutes, 30 spent worlds, 29 with a clue to judge in each arm. The marks for 29 were worked out before the reading. Data: `spikes/heal-486/tune-one/` on the branch.

| Gate 1's marks, for 29 | Today | One | |
|---|---|---|---|
| Somebody else could give it, both readers: at least 21 | 9 | 15 | not reached |
| Its holder could have it, both: at least 27 | 29 | 28 | reached |
| Gives the beat away: at most 2 for either reader, and 1 more than today | 11 and 12 | 9 and 8 | not reached |
| Points to the beat, both: at most 1 fewer than today | 27 | 26 | reached |

Its faults: the clue shows its own holder in the act, or it is the beat itself, seen from close by. **Wording two**, the last one, asks for what happened
**before** the beat and helped to bring it about, in the past tense, about somebody or something other than the holder. Same worlds, same marks. Today's 29 clues are read again beside it by
two new readers, so that both arms are compared inside one reading.

**Wording two: three marks of four missed. Healing is parked.** 2.7 GPU minutes, 8.7 in all. 28 worlds with a clue to judge, today's 29 clues in the same sheet, two new readers. Data:
`spikes/heal-486/tune-two/` on the branch.

| Gate 1's marks, for 28 | Today (of 29) | Two (of 28) | |
|---|---|---|---|
| Somebody else could give it, both readers: at least 20 | 7 | 22 | reached |
| Its holder could have it, both: at least 26 | 29 | 23 | not reached |
| Gives the beat away: at most 2 for either reader, and 1 more than today | 12 and 12 | 4 and 3 | not reached |
| Points to the beat, both: at most 1 fewer than today | 28 | 20 | not reached |

**The reason: a clue can move, or it can point, but the request does not get both from Gemma.** A clue that is free of its holder also loses the beat, or
lands on a thing that cannot know it. Clues with no fault on any of the four questions, both readers: today 4 or 5 of 29, one 8 of 29, two 10 of 28. Better than today, and
still about one in three.

As agreed: no new worlds, no third design. Nothing of this is in v2.

- **What v2 does stays:** the clue of a dead holder or a destroyed thing can turn up anywhere, in its old words. That of an enemy or a runaway is not mended.
- **What is kept on `claude/heal-clues-486`:** the rule in Core that finds a lost holder and lists who could take over (tested, test A). The writer beside it failed test B.
- **Seen, not tested:** the beats have little behind them to know: a sight, seldom a cause. #380's arm C gives each beat one; it failed in play and waits for #507. If it lands, that is the time to look at this ticket again.
- **My mark for "gives the beat away" was set without a measure of today's clues,** which do it 11 or 12 times in 29. It did not decide the result: two other marks were missed as well.

**By kind of holder, both readers** (seen after the reading):

| Wording two | Clues | Can move | Fits its holder | Points to the beat |
|---|---|---|---|---|
| a person | 17 | 15 | 17 | 10 |
| a thing | 6 | 6 | 2 | 6 |
| a creature | 5 | 1 | 4 | 4 |

With people the clue loses the beat; with things it lands where nothing can know it. **The noise of the reading is about 2:** today's same 29 clues got 9 and then 7 for "can move", 27 and then 28 for
"points". So 20 against 28 is a real fall.
