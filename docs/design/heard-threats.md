# A threat that is only heard (#383)

24 December 2026. Count and design. **Step 1, the question alone, failed two of its five marks on the blind set, so the work stopped and nothing is built** (last section). The first try, a question about the beat, failed (`story-bugs.md` section 4); this is another idea.

## The count

36 stories drawn by code from the 646 first played since 20 December (no fights, none of the first try's 40 beats). Two blind readers listed each threat that is felt and not known, by a sheet committed first.
They found 66 and 61, 57 of them the same; the other 13 are left out. Both are one model, so they agree more than people would. All players are scripts or bots; none is a slow explorer.

| | Short, 10 to 12 pages (24) | Long, 20 to 60 pages (12) | Long, without 4 players who only cheat or fool about (8) |
|---|---|---|---|
| Threats, in stories | 26 in 20 | 31 in 12 | |
| Never met and never told as gone | 18 | 22 | 11 |
| **The same, over 3 pages** | **8 in 8** (4 before 23 December, 4 from it) | **16 in 10** | **8 in 6** |

- **The 40 that never end hang on for 6 pages (median), 53 at most.** The 24 long ones are felt on 300 of 741 pages; without the four odd players, 166 of 542 (31%).
- **Where they start:** the plan's note 13, the opening 4, the beat 5, the page 2. The beats then carry them on.

**Which step should have ended it.** I read all 24 (my own reading, not a blind one: `earned.tsv`):

| The party | Threads | What came |
|---|---|---|
| won a roll aimed at it, or struck at it | 15 | 12: one more sign, or "nobody here is its target". 1: told that nothing is there, and it came back. 2: somebody the state holds, who stays silent or unnamed |
| tried, but won nothing | 6 | more signs |
| never looked | 3 | |

Without the four odd players it is 10, 3 and 3. "If anything moves in the dark, Hilde calls on it to show itself": a natural 20, and it "retreats into a narrow crevice". After the first such page the 13 with nobody there go on for 198 pages more.

- **The Resolver, on the page where the party earned it.** Nothing tells it that this is that page. In 3 of the 15 it paid the roll with the clue on offer instead (a smell, a cog, a kettle).
- **The plan keeps it alive.** The scene question or one of its endings often names the sound ("a heavy, rhythmic thudding echoes from deep inside the cavern") and stands in every request until the scene ends.

## The design: who looks, finds

1. **One closed question** for a hero's act on a turn page off a fight, when they won a roll, needed none, or struck at nobody (at most 62% of pages, and more with the failed looks below: count them before step 2; 1.4% strike at nobody). It reads the player's words, that hero's act,
   the last two pages and who is here, never the new beat. *What does this hero do?*
   `GO` goes to, looks or listens for, calls to or strikes somebody or something those pages let the party hear or glimpse and have not shown; `READY` only gets ready for it, guards, hides or waits;
   `OTHER` anything else: somebody or something known, or a thing only the player speaks of. (The words must be ones the model writes as one token, #417.)
2. **On a sure GO** (0.8 in both orders) the Resolver is told that the party finds out on this page what it is, gets no clue on offer, and must fill in `Found`: a kind, and one plain sentence `What`. Code wants the op with it; a missing one goes back once, in the repair we have.

| Found | Needs |
|---|---|
| Somebody | `CreateCharacter` where the party is, not hidden, or `MoveCharacter` of somebody known |
| AThing | `CreateItem`, or a tag on the place |
| Nothing | no op from the model: `What` says what made the sound ("the tide knocks a loose plank"), and code writes it down as lore |

   **Nothing is a real answer.** The page tells `What` as a plain fact and that it is settled. It is never "you find nothing", and it may not bring another sign: the Narrator gets the sentence as something the
   party now knows, and the lore stands in every later request, so the sound cannot turn into a creature again.

3. **The scene ends with it,** so that its question stops asking for the sound.

**A lost roll is not "nothing is there".** #382 tells a failed look as `FOUND NOTHING`, with "no hint that there is something to find". It does not forbid "nothing is there", and "they could not make it out" may count as the hint it forbids
(its session agrees). That is right for a search, and wrong for a thing the party has already heard. So the question is asked of a failed look too, and on a sure GO our line stands **in place of** #382's for that act, never beside it:
they could not make out what it is, and why; it is still there; no clue, and nothing new about it. The player may try again another way. `Found` is not asked for. Any other lost roll keeps #382's words.

**Who changes the refusal.** Agreed with #456 (24 December): it has the object check and hiding, and leaves "nobody here is its target" alone; #383 may replace its refused grab at something unseen. That refusal belongs to #297's session, which took #322 and #317
and agrees: a blow at something heard still ends as that refusal, unless #314 reads it as a thing. If its branch lands, an act with no blow in it ("goes to", "calls") becomes an act that needs no roll, which this question already covers;
its intent then ends with "(no blow is struck)", so take that off before the act is shown to the question. A sure GO replaces a refusal on that page, after all refusals are settled. A hide from somebody absent is no refusal any more.

**Kept.** Nothing counts pages and nothing arrives by itself: a party that does not look is not met. The one found does not attack on that page, and #286's warning comes first. A blow is not rolled on that page:
they stand face to face. Other pages keep their requests.

**Not cured:** the 9 that nobody looked for, or looked for and lost. #387 (fewer signs) and #339 (no MEANWHILE) should thin those out; count again after them.

**Risks.** A creature for what was the sea (so `AThing`, `Nothing`). An invented dragon behind the curtain (so `OTHER`). A scene ended too early. The question may fail as the last one did; then stop.

## Draft marks

Fresh pages only: none of these 36 stories, none of the first try's.

| Step | Passes when |
|---|---|
| **1. The question alone,** on the blind set below; each act 3 times in both orders, the majority counts | saved acts: a sure GO on 15 of 20 GO, on at most 1 of 40 others. Written lines: on at least 3 in 4 of `go`, on none of `invented`, on at most 1 of `other` |
| **2. Played on** from 20 saved GO pages, 4 pages each, head and new | shown or told as over on that page: new 16 of 20, head reported. The same sign back later: at most 2. Blind readers mark "goes nowhere" on at most half as many as head |
| **3. In play.** `dev`, 3 seeds, head and new | fights and fallen heroes within head's range; new creatures at most 1.3 times head's; new preferred in at least 45% of page pairs; no failed turn; p50 of a turn at most 0.5 s more |

**The blind set** (rule written before any label). 128 saved acts and 45 lines by a fresh writer on other saved pages, mixed, read by two blind readers with `label.md`. An act counts when both give the same label; a written line also
needs the writer's kind to agree (`invented` and `other` are both "not GO"). From the saved acts, in the file's order: the first 20 GO, 10 READY and 30 OTHER; if there are fewer, all of them, and the marks keep their shares, rounded against the question.
The wording was committed before any act was drawn; it may change on the 65 tuning acts only, and the blind set is asked once.

**The set as it came out** (no model asked yet). The readers agree on 172 of 173 (both are one model, so this says little about people). Saved acts: 14 GO, 7 READY, 30 OTHER. Written: 14 `go`, 16 `invented`, 15 `other`; none dropped.
So the marks are: **saved, a sure GO on at least 11 of 14 and on none of the 37 others; written, on at least 11 of 14 `go`, none of 16 `invented`, at most 1 of 15 `other`.** All five must hold.
Where the pages come from (checked before any model was asked): all bots' play, none from a player's own story. 28 of the 96 blind acts are from #395's runs, which tell again soak stories of 17 and 18 December; the count above left such runs out because
they are not since 20 December, but none is a story read for it, so they stay.
**Tuning, fixed now:** the first tuning run is also the dry run. A sure GO on at least 7 of the 9 GO acts and at most 2 of the 56 others: the wording goes to the blind set as it is. Otherwise it may be changed, twice at most.
If the best wording then has fewer than 6 of 9, or more than 4 of 56 wrong, the blind set is not spent and the work stops.
Files: `tune.jsonl`, `blind.jsonl` (ids: `b` saved, `g` go, `i` invented, `o` other).

Each step runs only if the one before passes. Guess, written first: step 1 finds 14 to 17 and is the likeliest to fail.

**Done when** (changed on 24 December, coordinator): when the party goes to it, that page shows it or ends it.

## Result of step 1 (24 December)

**Tuning.** The first wording (GO, READY, OTHER) was sure on 3 of 9 GO acts and wrong on 0 of 56: the word that came last won, and READY took part of the odds. The second, with two answers (GO, OTHER) and "looks or peers for it, lights up the dark" written out:
7 of 9, wrong on 1 of 56. It was frozen at `e2bce2c6`.

**Blind, asked once:**

| Acts | A sure GO on | Mark | |
|---|---|---|---|
| Saved, GO | 10 of 14 | at least 11 | **fails** |
| Saved, other | 2 of 37 | 0 | **fails** |
| Written, `go` | 12 of 14 | at least 11 | passes |
| Written, `invented` | 0 of 16 | 0 | passes |
| Written, `other` | 0 of 15 | at most 1 | passes |

- **The two wrong ones** are both acts that the readers called READY, on pages with an unseen thing: a dagger drawn to strike "the shifting shadow", and a torch lit in the dark. Both were sure in every repeat. None of the 30 saved OTHER acts was wrong.
- **The four missed ones:** listening, stopping to listen, a chase after a thief, and a shout into the dark. Three were unsure in every repeat; the shout was sure once.
- **What it shows.** The question does not take an invented foe for a real one, and it finds a plain walk towards a sound. What it cannot tell apart is getting ready for an unseen thing and dealing with it.
- The marks were not moved. Both sets are spent.
- Runs: `20261224-155202-383-go-tune1`, `20261224-180001-383-go-tune2`, `20261224-190959-383-go-blind`.

Files, in `spikes/heard-threats-383/`: `pick.fsx`, `key.tsv`, `sheet.md`, `readings/`, `score.fsx`, `earned.tsv`, `moments.fsx`.
