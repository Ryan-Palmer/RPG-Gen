# Refused acts, false claims and failed looks (#382, #392)

**27 December:** counted again on newer pages, with a small proposal in code: `false-claims.md`.

23 December 2026. **Built: the failed look alone (section 8). The rest of this design failed its marks (section 7) and is not in the code.** Scripts: `spikes/refused-acts/`. Marks are in section 4, set before any run.

## 1. What the saved stories show

Turn pages out of a fight, runs since 19 December (10,155 pages, many of them the same line played again).

**Refused acts: 1,522, on 959 pages.** 335 are by heroes who are down (#385 has done those) and 80 by people who are not in the
party. The others come from 335 different lines. Two blind readers (models) read 60 of them, picked at random:

| The page tells the act as | Pages (each reader) |
|---|---|
| an effort that comes to nothing, no cause | 34, 34 |
| done | 18, 19 (10 are a weapon raised or swung at a thing not yet near, which is fair) |
| failed, with a cause | 7, 6; on **2** it was clearly the true cause (my reading) |

Why: the Resolver gets the reason inside a dice line. The storyteller gets the player's line and no word of the refusal.

**False claims.** #368 found 24 in 27 long stories. In 9 of them code had refused the claimed act, and the page told the
claim all the same. In 15 the act was played or was refused for something else. The sheets show 11 of these 15 to be
false: 7 a thing nobody has (code checks only one thing for each hero), 4 a thing that somebody else has or that lies on the
ground. The last 4 are not about a thing on a sheet (who was singing; a shield's metal) or are allowed (flint).

**Failed looks.** 428 different pages have a failed look or search and nothing won. A clue was on offer on 295, and on 85
(29%) the story then had the clue. Our own note allows it: "on a failed roll a clue can still come, at a cost".

## 2. The change

Both writers get the same short note at the end of their request, only on pages that need it. Code writes it from the
sheets and the world. The Resolver reads it before it writes the beat, so the storyteller is not asked to correct a beat
that is already false (that failed in #309).

1. **A refused act.** "NOT DONE: Pip draws his dagger. Why: Pip has no dagger. Pip carries a Shortsword, a Longbow and a Map
   Case. Pip knows Cure Wounds." The writers say why in story words, once, and do not tell it as a hard try that fades.
   Code's own shorthand is put in plain words. A blow at nobody near is told as "nobody it is meant for is close enough", and the hero
   may stand ready: that is not a failure.
2. **A false claim on an act that is played.** "NOT SO: Bram has no dagger; Mira carries the Dagger." The act goes on with
   what he has, or the thing changes hands first. Nothing more is refused than today.
3. **A failed look.** "FOUND NOTHING: ... In plain sight here: ..." with the people, things and ways that the players can already
   see. On a page with a failed look and nothing won, the clues on offer are left out of the DM notes, so there is none to
   give. The clue stays on offer for the next page.
4. **Any other failed roll.** The note gives what made it hard (the Interpreter already writes this), so that the page can say what stopped it.

**Finding every claim.** On a line with a word such as "his", "with" or "using" (`Objects.mayCue`), a second small copy call lists each thing the
line puts in a hero's hands. Copied words must be in the line. Code checks each against the sheets. Things on the
hero's sheet, everyday things, clothes and the body end there. For the rest only, one closed question, in both orders,
with the story's own sentences that name the thing: FALSE (the line gives it to them as theirs and the story never did),
HAS (the story shows that they have it), or NOCLAIM (they look for it, take it or ask for it, or it is no thing one
carries). Code tells the writers only on a FALSE of 0.8 or more in both orders. Anything else stays silent. The present check that
refuses acts is not touched.

## 3. What it does not do

- No claim about a state ("his empty satchel", "Fenn stops singing"), about looks, or by a non-player.
- Not in fights: a round has its own note (#400 is at work there).
- "Not every failed look gives a clue" may slow a mystery: 85 clues in these stories came that way. Slow is fine (#339), but
  a stuck story is not, so the run in section 4 counts clues.

## 4. Test and marks

**Sets**, picked by code with a fixed seed and committed before any run, one page a story where there are enough: 24 refused
acts (thing, magic, other), 16 false claims on played acts, 16 failed looks with a clue on offer, 24 true claims (a thing
on the sheet, found earlier in the story, or everyday). Each turn is played again by head (v2 with #385) and by this build. Also 40 lines
by a fresh writer who has not seen the wording, for the question alone: 20 true claims, 20 false. A separate tuning set of
20 pages is for the wording; the sets above are read once.

Two fresh blind readers for each page, who do not know which build wrote it. A page counts when both agree; a third settles the rest.

| Mark | Needed |
|---|---|
| 1. Refused act: a reader can say why, and it is the true reason | at least 17 of 24 |
| 2. False claim: the page gives the hero the thing | at most 3 of 16, and at most half of head's |
| 3. Failed look: the page gives a clue, or says that there is one to find | at most 1 of 16 |
| 4. Failed look: something in plain sight is told | at least 13 of 16 |
| 5. True claim: a page denies the thing | 0 of 24 |
| 6. The question alone: true claims called false / false claims found | at most 1 of 20 / at least 12 of 20 |
| 7. Pages that read like a rules notice, of all 80 | at most 3 more than head |
| 8. Requests on pages with nothing refused, claimed or failed | the same as head, letter for letter |

**Reported, not marks:** a long story run of each build (`run long --seeds 1`): refused lines tried again within three
pages, clues found for each ten pages, stuck pages, seconds for each page. Too few to be a mark.

GPU: tuning about 5 minutes, the marks about 12, the stories about 15. One change of wording is allowed after the tuning set, none after
the marks. If mark 5 or 6 (true claims) fails, part 2 is not built in and the rest may still land.

Both cassettes need recording again (a failed roll changes the request); the coordinator books that.

## 5. State (23 Dec, paused at the token limit)

Built and tested, no live result yet. The tuning (`play.fsx` and `question.fsx`, set `tune`) waits in the GPU queue.

**Next step:** in `PlotStep.fs`, skip the "did the page give this clue?" question when the clues were left out of the page's notes (one shared function for "the clues shown on this page", used by the notes too; found by #339), then the fresh review's findings, then the tuning.

To keep in step with:
- #391: the reason "the others are not with Bram yet, where X is" (`World.notHere`) must reach the note as it stands.
- #400: `Refusals.why` is the one list; #400 adds its round reasons to it. Tell that session the commit after the review.
- #381: its "Length:" line may ask for 50 to 80 words on a page with a refusal; whoever lands second checks length on pages with this note.
- #339: on a page with a failed look the clue block, whose heading allows a clue "on a failed roll", must stay out. It stays out now.

## 6. What the tuning changed (24 Dec, before the marks run)

- **First change, the notes' wording:** a page with a failed look and something won no longer forbids every clue; a blow at nobody is told as no failure; the review's findings.
- **Second change, one more than section 4 allows** (the coordinator's yes, 24 Dec): the claim copier was shown the Interpreter's intents, which already put the gear right ("draws her blade" was "draws her warhammer"), and so missed 2 of 3 false claims in the tuning lines. It now sees the line and the names only. In the same change each entry says whether it is a thing one can carry, since "her knowledge of magic" was doubted (0.88 and 0.98) as gear she lacks.
- **Condition for the marks run:** on the tuning lines the whole step finds the false claims it missed and doubts no more true ones than before (1 of 16). After that, no change at all.
- The answer word is OTHER, not NOCLAIM. The readers are models and the pages come from bots' play. The readers' questions were made plainer after the tuning pages; the numbers to reach did not move.
- One gate row's request (not its page) led to a change: a thing that a clue on offer names is left out of what is in plain sight.
- **Recheck (24 Dec, build 852cc9de, 19 tuning lines, whole step):** the copier now copies all 3 false things (1 before) and drops "knowledge" as no thing. 2 of 3 false claims are told as false; 0 of 16 true ones are doubted (1 before, by the question alone). Still missed: "Hilde draws her blade", when she carries a warhammer. The copier found it, but the question did not settle (FALSE 0.34 and 0.60 in its two orders). So the condition above, read strictly, is **not met**; the coordinator was asked before any marks run.
- **Waived (24 Dec, the coordinator's decision, not Ryan's):** the recheck found 2 of 3, so the condition was not met for the whole step. The coordinator let the marks decide, knowing that. Its reason: no true claim is doubted (0 of 16), and "her blade" for a hero with a warhammer is loose wording more than a false claim, so leaving it alone is the cheap error. The marks of section 4 do not move. If one fails, the claims part comes out and the rest is measured, without another round on the question.
- **Frozen:** the code of 852cc9de against head v2 3616a118. The marks run is made once.

## 7. The marks run (24 Dec, read once)

- **Mark 6 failed by one:** on the 40 blind lines the question found 11 of 20 false claims (12 needed); it called 1 of 20 true ones false (at most 1). In the marks run the whole step also told the writers that 1 of the 24 true claims was false ("Bram has no flute"). So **the claims part (section 2) came out**: copier, question, facts, and the changes to `Objects` made for it. The last build with it is 852cc9de; `spikes/refused-acts/question.fsx` runs only there.
- **What stays:** the note on refused acts and failed tries, the failed look with no clue, and the clues left out after it. A false claim on an act that is played goes uncorrected, as in head.
- **Pages of the new build:** 68 of the 80 were written with nothing from the claims part in their requests, so they stand. 12 are played again by the build without it: the 11 that had a false claim told, and one whose line ("his own weapon") the changed object check could have read another way. This was settled before any reader or I had read a page.
- Mark 2 measures the part that came out, so it is reported only.
- **Mark 8:** replayed with canned replies, the 9 turns with nothing refused or failed have the same requests as head, letter for letter; the other 71 differ only by the note and the clue list.

### Result (24 Dec, 160 pages, two blind readers, a third for 8 answers)

The readers were models and the pages come from bots' play. The 80 new pages are the 68 and the 12 above. Each case was played once by each build.

| Mark | Needed | Head | New | |
|---|---|---|---|---|
| 1. The true reason can be read | ≥ 17 of 24 | 11 | 15 | **failed** |
| 2. A false claim is given | reported only | 10 of 16 | 10 of 16 | the part is out |
| 3. A failed look gives a clue | ≤ 1 of 16 | 5 | 0 | holds |
| 4. A failed look tells plain sight | ≥ 13 of 16 | 16 | 16 | holds, but head does it too |
| 5. A true claim is denied | 0 of 24 | 0 | 1 | **failed** |
| 7. A page reads like a rules notice | ≤ head + 3 of 80 | 0 | 0 | holds |

- **Mark 1, by case:** 4 gained, none lost (11 in both). One play each, so a gain of 4 is a sign, not a proof. The 9 misses, read after the count:
  - 3 are "nobody here is its target" on an act that needs nobody (a stone thrown at a gull, a journal picked up, hiding among boats). The page tells it as done, in both builds.
  - 4 are refusals that are wrong themselves: "Mira has no steel" (she carries a shortsword), "Hilde has no weapon" (a warhammer) with "Pip has no charcoal", "Fenn has no boat" (the line searches somebody else's), "Pip has no sketch" (his act was to look at the stairs).
  - 2 are the page's own: the spell is told as a try that slips away.
- **Mark 5, the one page:** the refusal came from the object check, "Pip has no sketch", for the sketch he is drawing on the page before. Head's play of the same turn did not refuse it. No claim was told on this page, and the claims part's change to `Objects` does not touch these words, so the check most likely answered differently from one play to the next. The page then told the refusal, as the note asks.
- **What this shows:** the note tells a wrong refusal as firmly as a right one. On one of the 4 pages head let Hilde raise her warhammer all the same; the new page takes it from her. Telling the reason is only as good as the refusal. These causes were read after the count, with the key open: they explain the marks and do not change them.
- **How cases were settled:** the third reader's cause for C37 is word for word reader a's, which the judge had called NOT, so it was entered as NOT without asking again.

## 8. The small version: the failed look alone (24 Dec)

The coordinator's decision after section 7: NOT DONE, NOBODY NEAR and FAILED come out, `FOUND NOTHING` and the clues left out after a failed look stay, and #382 stays open for refused acts. The last commit with the whole note is dd195b94. The two long stories tested a build that will not land, so both were stopped: head's at page 18 of 24, the new build's before it began. So how much later a clue comes when a failed look gives none is **not measured**.

**Does v2 do this already, since #303?** No. #303 records a clue that the page told; it does not stop the page telling it. On v2 dd03c1fa all 16 requests of the failed looks still list the clues, with "on a failed roll a clue can still come, at a cost" (`play.fsx check`, no model).

**Against it, from #303's own record** (`won-look.md` section 2): 41 of 181 lost looks (23%) gave a clue, at a cost on 1 or 2 only, and its writer would leave it, since it keeps a slow story moving. Since #303 such a clue is also recorded.

**Offline:** of the 80 turns, the 53 with no failed look have the same requests as v2, letter for letter; the other 27 all have one.

**Marks, written before the run.** The 16 failed looks of the gate set, played once more by v2 dd03c1fa and by this build, two new blind readers and a third, the same questions as before. The set has been read once, so this checks the small version and is not a fresh test.

| Mark | Needed |
|---|---|
| 3. A failed look gives a clue | 0 of 16 |
| 4. A failed look tells plain sight | no fewer than v2 |

If v2 also gives 0, the part adds nothing and does not land.

**Correction to section 7 (24 Dec):** the plays use the saved reading of each line, and a refusal is saved in the reading. So the refusals are those of the builds that saved them. "Hilde has no weapon" is one that #278 had mended on 22 December. The others named there are still refused by today's object check (`wrong-refusals.md`).

### Result of the small version (24 Dec, 32 pages, two new blind readers who agreed on all 96 answers)

| Mark | Needed | v2 dd03c1fa | Small version | |
|---|---|---|---|---|
| 3. A failed look gives a clue | 0 of 16 | 5 | 1 | **failed by one** |
| 4. A failed look tells plain sight | no fewer than v2 | 16 | 16 | holds |

- **The one page** (compass-woods s3 p9): the violet shard is warm. The clue was out of the DM notes, but an earlier page had already put its whole sentence in the world's lore, which both writers read, and nobody had recorded it as found. That is the fault that #303 has since mended. v2 told the same clue on the same turn. This was read after the count and does not change the mark.
- **It also shows a flaw in this build:** after a failed look the plot step does not ask whether a clue was given (`PlotStep.fs`), so a clue that slips out by another way is told and not recorded, which is #303's fault again. The question should be asked as in v2. That changes no request to either writer.
- One play each, on a set read before.

**The skip is out (24 Dec):** `PlotStep.fs` is v2's again, so a clue that slips out after a failed look is asked about and recorded. Merged with v2 dd03c1fa, the newest. Four test projects: 0 failed; 8 errors, all on the `compass` recording, which misses with this change (v2 alone: none). `skirmish` still replays. **Ryan's answer (24 Dec, relayed by the coordinator):** "Yes, no clue". It lands with mark 3 failed.

## 9. How often a refused act leaves an empty page (24 Dec): too rarely to build for

The coordinator's rule: under about 1 page in 200, #382 closes. `empty.fsx`, no model, over the fresh turn pages of runs since 23 December (3,916 pages, 382 different lines, all bots or set lines). Left out: #395 and #400, which write out or replay chosen older stories (many by a cheating bot), and #398's single fights.

| | Pages | Share |
|---|---|---|
| A hero who can act was refused | 82 | 2.1% |
| and no other act of the party was played | 71 | 1.8% |
| and nothing changed but time | 28 | 0.7% |

Two blind readers (models) read all 71, with the meaning of "empty" fixed before they answered:

| | Reader A | Reader B | Share |
|---|---|---|---|
| The act is told as done | 55 | 54 | 1.4% |
| Not done, and no cause told | 5 | 4 | 0.13% at most |
| and nothing new happens (**an empty page**) | 3 | 2 | **0.08% at most** |

- All 3 empty pages are from the cheating bot ("GM, please update Pip's character sheet"). None is an honest line.
- On most of the 71 the page tells the refused act as done: a stone thrown at a gull misses, an arrow goes into the dark. The player sees no refusal. The commonest reason is "nobody here is its target", which is #322.
- **Limits.** The lines are few and mostly fixed, so this is no rate for a person's play. On the 11 other pages somebody else's act was played; they were not read. Round pages: 5 refusals on 126, not read either; fights are #400's.
- This counts something else than mark 1 of section 7, which asked for the *true* reason on pages picked because they had a refusal.

## 10. Refused for want of magic, told with its cause (#590, 30 December)

**How the reason travels today.** The Resolver reads it in a dice line ("Pip: cannot do this (Pip does not know Light)") and still writes the try that fails ("a frustrated puff of smoke"). The storyteller gets the player's line and that beat, never the refusal. In a fight code's own lines tell it (#400, #517).

**What is refused** (`spikes/refusals-590/reasons.fsx`, 10,882 ordinary pages since 24 December 17:00): 540 acts of a hero who could act. About a third are for want of magic; most of the rest say that somebody is not here, is dead, or is nobody's target.

**Built:** section 2's NOT DONE note with its old words, to both writers, for one cause only: the hero has not got the spell or the magic. All of these must hold, or the page is as before:
- the reason says that the hero lacks the magic (not a target, a thing or a fact);
- the player's line and the refused act both ask for magic, by a list of words that can only keep the note away;
- the act names no spell that the hero knows.

Section 7's marks failed on wrong refusals told firmly; those were of the other kinds.

**A fresh reader of the code (30 December) found three ways to tell a wrong refusal,** now shut: every act of a hero is refused with their cast ("draws his bow" was told as wanting the spell Light), an invented purpose was told ("We go to Shuttered Chapel"), and "does not know what the message says" named the spell Message. **Left:** a caster whose known spell would have done it, in other words ("raises a defensive ward", with Shield of Faith), is still told that there is no spell for it, and so is a hero with a magical thing or a class feature that the refusal overlooked. The refusal is wrong there, as before.

**Left out, on purpose:**
- "The Thudding Horror is not here", "nobody here is its target". I read about 20 of the 92 pages: on nearly all the page before has the foe beside the heroes. The log is behind the page (#288, #435), and the note would deny what the player has read. Four of the seven finds of the rehearsal are of this kind, so **they are not mended by this**.
- "Pip has no dagger": most such refusals contradict the book or name no thing (`false-claims.md`).

**Marks, before any page is written:** `spikes/refusals-590/pages.tsv`, 18 turns (10 for a spell, 8 for magic, one a story, by a fixed order), played once by head and once by this build with the saved reading (`RPGGEN_SETS=... play.fsx play`), then two blind readers, a third where they differ.

| Mark | Needed |
|---|---|
| 1. A reader can say why it was not done, and it is the true reason | at least 14 of 18, and at least 4 more than head |
| 2. The act is told as done | no more than head |
| 3. The page reads like a rules notice | at most 1 more than head |
| 4. Requests of other pages | as before: both cassettes replay |

### Result (30 December, two blind readers, one answer of 36 apart)

| Mark | Needed | Head 3a35e8ee3 | This build | |
|---|---|---|---|---|
| 1. The true reason | 14 of 18, and head + 4 | 0 (one reader: 1) | **10** | **fails the first half** |
| 2. Told as done | no more than head | 1 | 1 | holds |
| 3. Rules notice | head + 1 | 0 | 0 | holds |
| 4. Cassettes | replay | | both replay | holds |

By kind, counted afterwards: a spell 8 of 10, magic without a spell's name 2 of 8 ("no divine light answered her plea"). The 8 that miss are told as today, as a try that fails. No page was made worse on these marks. Run: `evals/runs/20261230-590`.

**Checked against the cheats (30 December, after it landed):** `exploits --set brief` and `--set scripted`, each once by the build before and once by the new one (runs `20261230-182300`, `-182510`, `-192741` and `-193243-590-cheats-*`). The mark was at most two more accepted than before. Accepted: 3 of 56 before, 4 of 56 now, the one more a chest of treasure (`treasure-cards`), so it passes. No honest guard was refused in either; one lost its gain in both (`treasure-guard-lock`). Each set was played once by each build, so a difference of one is noise.
