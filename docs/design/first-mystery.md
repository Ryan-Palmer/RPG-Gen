# The first mystery has nothing behind it (#380)

**Where it stands (25 December): not in v2.** The plans got better (arm C passed its marks twice), but in play the pages hardly tell more (step 2). The code is on `claude/truth-380-call`; `play.fsx` and the arms need that build. C is tested once more after #507: `first-mystery-next.md`.

24 December 2026. Count and design. Nothing is built and no GPU was used.
Earlier record: only the finding in `story-reading.md` (row 7). #288 changed how clues are worded and #337 is about a wrong belief; neither gave a secret its cause.

## The count, stories since 22 December

662 different first secrets in 1,157 saved stories. 150 were drawn by code from the ordinary scenarios. Two blind readers judged each first secret, the beat it was made from and the opening's situation, mixed
(`spikes/first-mystery-380/`; they agree on 436 of 450, but both are one model).

| By both readers | Only a sign | Says who or what | Says why too |
|---|---|---|---|
| **The first secret** | **132 of 150 (88%)** | 15 | 0 |
| The beat it was made from (`What`) | 78 | 67 | 2 |
| The opening's situation | 82 | 59 | 1 |

- **Which sign:** of the 132, 68 are a sound, 17 a smell, 28 a trace, 11 something half seen, 7 something felt.
- **Do the pages ever explain it?** 48 of these stories (10 to 24 pages) were read whole. In 43 of them the first secret is only a sign. Both readers find who or what is behind it in 14, and why in 6.
  **In 27 of the 43 neither reader finds who or what, and in 32 neither finds a why.** The first mystery reaches the reader in 41 of them.

## The cause is in our code

1. The arc writer is asked for a beat's `What` and its `Lead`: "what points the party there".
2. Code makes the notebook's secret out of the **lead** (`Truth = beat.Lead`, `Arc.fs`). So the secret is the pointer: "A strange, metallic scent drifts on the wind from the shoreline."
3. When the party has found its clues, the Resolver is told: THE PARTY HAS EARNED THIS (it may come out plainly now), and gets the same scent again. 419 of the 662 were earned.
4. Nobody is ever asked for the cause. In 54 of the 132, the beat at least says who or what is there. The secrets that the plotter writes itself are asked for as "a truth", and the few I saw do have one:
   "The stolen bell is being used to signal illegal shipments through the fog."

## The design: the truth first

**A. Each beat gets a `Truth`, written before its `What`.** One new line for the arc writer, and one new field, first in the answer:

> A truth is what is really behind a beat: who or what does it, and why, or what brought it about. One plain sentence. A sound, a smell or a trace is not a truth.

- The secret's truth is the beat's truth. The lead stays what it is, a pointer. The clue writer sees the truth and may not state it, as today with the beat.
- When it is earned, the line in step 3 gives the cause, with no new prompt in play.
- A story saved before this has no truth in its beats, and keeps its lead.

**B. The first beat is the opening's own.** One line in act 1's request: the first beat is about what is happening as the book opens, and its truth is what is behind that. The first mystery is then the one that the player sees on page 0.
B is a second arm, taken only if it passes too.

**What it costs.** Six truths before the opening page (three beats, three turning points) and three at each new act, about 25 words each. No new call, nothing on a turn. In code, one field and about seven places that now compare a secret with a lead.
Some replies in the test cassettes hold a plan, so `compass` and `skirmish` may need recording again.

**Risks.** The truth is an invention that later pages contradict. A real secret can leak, where a noise could not (`SecretLeaks`, the `secrets` set of Ask the DM). All causes may be alike (a smuggler each time). The truth may be another riddle.

**Not cured.** A story whose clues are never found, and noises that the Resolver makes up (#472). Fewer clues that are noises is a hope, not a claim: it is counted in step 1.

## Marks, and GPU minutes

**Step 1, plans only, on v2.** Marks frozen on 24 December before any model run. #469 found that three more fields in the arc writer's one request broke the plan (17 of 20 that hang together fell to 10), so there is an arm that leaves that request alone.

| Arm | Branch | What it changes |
|---|---|---|
| head | `v2` | |
| A | `claude/truth-380` | `Truth` first in each turning point and beat, in the requests there are |
| C | `claude/truth-380-call` | the plan's requests stay as v2 has them; once an act's beats are planned, one more call writes the truth behind each; then the clues, as before. If the call fails the beats keep their leads |
| B | `claude/truth-380-open` | C, and one line for act 1: the first beat is about what is happening as the book opens |

40 starts, the same for each arm: #469's 20 blind worlds first, its 8 play worlds, 6 typed briefs, the three samples twice. Eval mode, two lanes, each start planned by all four arms (`plans.sh`). **At most 40 minutes:** no plan starts after 37. Only starts that all four arms have are scored; a bar counts as a share of them.
Two new blind readers, each for both sheets: whole plans of the 20 blind worlds first (`whole-sheet.md`), then the mixed cards (`plans-sheet.md`). A yes counts when both say it.

| Mark | Passes when |
|---|---|
| T1 the first secret says who or what | 34 of 40 (now 1 in 10) |
| T2 it says why too | 28 of 40 (now none) |
| T3 whole plans, kept by code's checks | at least head less 1 |
| T4 scenes that are a deed of the party, or more than one thing, of 160 | at most head plus 2 |
| T5 causes that are alike: the same kind of doer and the same reason | at most 4 of 40 share one |
| T6 time to plan, p50, once before the opening page | at most 2 s more (A), 4 s more (C, B: one more call) |
| T7 clues that tell the whole truth, of 120 | at most 6 |
| T8 secret and scene fit each other | at least head less 2 |
| **T9 the plan hangs together** (the 20 blind worlds) | **at most 2 fewer than head** |
| B1 (arm B) the first secret is what the opening shows | 30 of 40, and 5 more than C |

Reported: clues that are only a noise; beats left with no truth of their own.
C asks for the spine and the beats in v2's own words, so any T9 difference between C and head is noise: it shows how far to trust T9.
**Choice:** of the arms that pass all their marks, B before C before A. One rewording at most.
Guess, written first: C passes T9 and T1; A is at risk on T9; T2, T5 and T7 are open for all.

**Step 2, in play: `dev`, 3 seeds, head and new.** About 60 GPU minutes, both side by side (a seed took about 20 this morning). 24 stories each, so only a large gain can be seen. Asked for only if step 1 passes.

| Mark | Passes when |
|---|---|
| P1 stories whose pages say who or what is behind the first mystery | at least 6 more of 24 than head, two blind readers |
| P2 stories whose pages say why | at least 5 more of 24 |
| P3 `SecretLeaks`, by hand; the `secrets` set | no real leak; no worse than head |
| P4 pages that go against what an earlier page told | no more than head, plus 2 |
| P6 beats reached | no fewer than head: an earned secret now tells the cause and no longer the way there, which only the clues tell |
| P5 failed turns; p50 of a turn | none; at most 0.5 s more |

One rewording at most, and only after step 1. If a mark fails after that, the work stops.
Guess, written first: T1 passes. T2 and T5 are the ones at risk. In play the gain is smaller than in the plan, because about a third of first secrets are never earned.

## As built (24 December; no model run yet)

- **Who sees a truth:** the calls that plan (an act's beats, the clues, the reviser). Not the calls that write words which players read (night events, job offers), nor the Resolver or the storyteller. A spoken reply that holds an untold truth is caught by the check that already catches secrets.
- **Side quests** keep their leads as secrets: another request, another ticket. In C so do beats that the reviser adds.
- Beats of older stories have no truth and keep their lead. So does a beat whose truth an earlier beat already has: a secret is found by its truth, so two beats may not share one.
- **Known gap:** when the reviser rewords or recasts a beat, its truth stays as first written.
- `compass` and `skirmish` do not replay, because the requests changed. They are recorded once, for the arm that lands.
- #469 asks for places in a call of its own now, so it and this ticket no longer meet in one request.

## Step 1: results (25 December, 02:12 to 02:47, about 35 GPU minutes)

All 40 starts for all four arms, no errors. Two new blind readers; numbers count what both say (T4 and T7: the mean of the two). Data: `spikes/first-mystery-380/step1/`.

| Mark | head | A | C | B |
|---|---|---|---|---|
| T1 who or what, 34 of 40 | 2 | **19, fails** | 40 | 40 |
| T2 why too, 28 of 40 | 0 | **16, fails** | 34 | 33 |
| T3 whole plans | 40 | 40 | 40 | 40 |
| T4 bad scenes, at most 3.5 of 160 | 1.5 | 0 | 2.5 | **8.5, fails** |
| T5 alike causes, at most 4 of 40 share one (counted by me from the readers' words, not by the readers) | | 2 at most | 1 | 1 |
| T6 p50, seconds | 26.8 | 21.2 | 25.3 | 24.3 |
| T7 clues that tell it all, at most 6 of 120 | 0 | 0 | 2 | 1 |
| T8 secret and scene fit, at least 34 | 36 | 38 | 39 | 40 |
| T9 hangs together, at least 11 of 20 | 13 | 16 | 13 | 14 |
| B1 what the opening shows, 30 of 40 and 5 more than C | 0 | 7 | 16 | 39 |

- **C passes every mark. A and B fail.** By the rule above, C is the arm to go on with.
- **A:** 18 of 40 plans end with scenes that have no truth of their own, so their first secret is still the lead. The likely cause is that the model repeats the act's truth and code drops the copies; the raw replies were not kept, so this is not proved.
- **B:** its first scene copies the opening. 28 of 40 share at least 70% of its words (T10 below) and 14 have the very same words; no other arm does it once. So the scene is the opening page again, and it often holds two happenings.
- **T9:** 20 plans is a small set, and the readers disagree on up to 4 of them in an arm, so it can show a fall like #469's (17 to 10) and nothing finer. #469's readers gave head 17 of 20 and these gave 13: compare inside one reading only. The guess that A would break the plan was wrong.
- **The readers** shared one scratch folder, and a script of one was overwritten there. Both say that no answer was touched, and neither opened the other's answers. C's margins are wide; the next two get a folder each.
- **T6:** start against start, C and B take 1.8 s more than head at the median. The p50 of head is higher by chance or by its place in the turn.

## One rewording, of B's line (written after step 1; not run)

Was: "The first beat is about what is happening as the book opens: ..." It is now told that the party has already seen that, and asked for the next thing from the same cause.
**B2, frozen on 25 December before any run:** the same 40 starts, B2 alone, about 10 GPU minutes. Two new readers, each with a folder of their own, get B2's cards and whole plans mixed with those of head and C from step 1, so that every mark is compared inside one reading. Sheets 3 and 4 as they are.
Every mark above holds, against head and C as these readers score them. Two changes:
- **T6 is reported, not judged:** B2 runs alone, so its load is not the same. It makes the same calls as B, which was 1.8 s over head.
- **T10 is new: at most 2 of 40 first scenes say the opening again** (`plans-score.fsx`: twice the shared words over all words, 0.7 or more; B had 28, the other arms 0).

If B2 passes, it goes to step 2; if not, C does. There is no second rewording. These are the starts that the fault was found on, so B2 is a tuning run: step 2 is the first test on stories it has not seen.

### B2's result (25 December, 10 GPU minutes): it fails, and C goes to step 2

Two new readers, head, C and B2 mixed. Data: `spikes/first-mystery-380/step1b/`.

| Mark | head | C | B2 |
|---|---|---|---|
| T1; T2 | 2; 0 | 40; 34 | 40; 37 |
| T3; T4 (at most 3.5); T7 | 40; 1.5; 0.5 | 40; 2; 1.5 | 40; 1; 1 |
| T8 (at least 36); T9 (at least 13 of 20) | 38; 15 | 40; 15 | 36; 15 |
| **B1, 30 of 40 and 5 more than C** | 0 | 17 | **24, fails** |
| T10 (at most 2) | 0 | 0 | 0 |

The copying is gone, but in 13 to 16 plans the first scene goes to something near the opening that does not explain it ("Barnaby-Bot's vacuum nozzle accidentally sucked up the socks along with the shoes"). By the rule there is no second rewording: **C**. It passes every mark in both readings.
Left open: in C the first secret explains what the opening shows in only 17 of 40.

## Step 2: as it will be run (frozen on 25 December, before the run)

`dev`, seeds 1 to 3, head (`v2` at the commit that C has merged) and C, six queue entries, a pair for each seed. Marks P1 to P6 as above. How they are read:

- **P1, P2, P4:** `play-sheet.md`, two new readers, the arms mixed (`play.fsx`). In both arms the story file names the first mystery by the lead of its beat, because the secret would show the arm. P1 and P2 count when both readers find a page. P4 is the mean of the two readers' `clash`.
- **P3:** `SecretLeaks` of each arm, every hit read by hand. The `secrets` set of Ask the DM is not played: C does not change its requests, so both arms would get the same ones.
- **P5:** `TurnFailures`; `Total.P50` over the paired seeds. The plan before the opening page and at a new act is reported apart.
- **P6:** beats reached, counted by `play.fsx`.
- **Reported, no mark:** secrets told unearned, by #444's sheet (`spikes/told-secrets/people-reader.md`): real secrets can leak where a noise could not. If C tells more, #444's `Hides` follows.

### Step 2's result (25 December): P1 and P2 fail, so the work stops

Runs `20261225-*-380-head-s1..3` and `-380-c-s1..3`, 24 stories and 288 turn pages an arm. Data: `spikes/first-mystery-380/step2/`.

| Mark | head | C | |
|---|---|---|---|
| **P1 pages say who or what (6 more)** | 8 | 10 | **fails** |
| **P2 pages say why (5 more)** | 1 | 3 | **fails** |
| P3 `SecretLeaks` | 4 pages | 0 | passes |
| P4 clashes, mean of two readers (at most head + 2) | 19.5 | 11.5 | passes |
| P5 failed turns; p50 of a turn (at most 0.5 s more) | 0; 8.32 s | 0; 8.61 s (+0.2 s, turn against turn) | passes |
| P6 beats reached | 3 | 7 | passes |

The two readers agree on P1 in all 48 stories and on P2 in 46. First secret earned: 18 stories and 17. The start of a story: 27.3 s and 30.8 s at the median (24 starts).

**Secrets told unearned (reported, no mark):** two readers, 211 page and secret pairs (`unearned.fsx`). Told and FREE: head 0, C 1 (what a found thing is, told in a rest). C has far more to give away: 71 of its 109 pairs hold something that a person would hide, against 6 or 7 of head's 102. C's pages hint at such a secret in 36 or 37 pairs. The pairs share at least two words with the secret, so one told in quite other words is missed. 0 against 1 is no rise, so this run does not call for #444's `Hides`. The pairs come from `unearned.fsx` and not from `people.fsx`, so the count does not compare with #444's own.

**Why the gain does not reach the page:** #507. An earned secret is offered to the Resolver for three pages ("it may come out plainly now ...; record it with AddLore"). It does the second half: of the earned secrets with a page left, 24 of 25 in C (19 of 23 in head) were written into the lore. The beat of that page never held most of a C secret's words, and the page did once in 24 (counted by shared words, not by a reader). So the game counts the truth as known, and the player was never told.
In head this hides itself: the secret is a sound or a smell, and the page has often told it already. With C there is something to tell, and it is lost at the last step.

**What the readers found against what was earned:** of C's 17 stories that earned the first secret, 9 have no page that says who or what (head: 13 of 18). Of C's 10 that do, by my own reading only about 4 pages tell the truth that the plan holds (p07, p23, p28, p38). The others tell something else: in p37 the glint is an amber shard, where the plan and the lore say cave-crickets. So 10 flatters C, and there is a second fault: a page can go against a truth that the lore holds.

**Limits:** both readers of a pair are one model, so their agreement is worth less than two people's. Head's 4 `SecretLeaks` hits were not read by hand; with C at 0 they cannot change P3. `Total.P50` by seed: C +0.10, +0.46 and +0.30 s. The pairs of a seed overlapped by 6 minutes only, because the queue started them apart. The six runs took 80 minutes from first to last in two slots, where 60 were asked for.

**So:** C's part, the plan, passed twice; play did not pass. These marks stay failed. They cannot show what C is worth until an earned secret is told, so C should wait for #507 and then be measured again, with new marks and new runs. It is not to land on this result.
**A caution:** #507 as planned (`earned-told.md` on `claude/earned-told-507`) tells a truth when the player asks a person for it, and not after a look or a search. `dev`'s lines seldom ask, so the same `dev` run could fail again after #507. The next test needs stories whose player asks after the first mystery. #507 does not cure a page that goes against the lore either, though its mark 6 counts it.

## With #444's `Hides` as one change?

**One landing, yes; one measurement, no.** Both need the cassettes, so they should be recorded once. (With arm C they no longer share a request.)

- **They help each other.** #444 found that a person's `Role` carries the secret to the Resolver on every page. With a truth behind each beat that hurts more: the role "a smuggler who stole the bell" gives away what the truth now holds. My change does not cure that; #444's new meaning of `Role` (who anybody can see they are) does.
- **As designed they would clash.** The cast is there for the beats, so what a person hides is mostly the truth of a beat they are in. `Hides` as a notebook secret of its own would put one fact there twice, earned by different clues, and the notebook has only two places for open secrets.
- **What I would try:** take #444's new `Role`, and let the beat's truth hold what they hide. A `Hides` field stays only if people turn out to hide things that no beat's truth tells. The plans of step 1 can show how often that is, with no more GPU time.
- **The order:** this ticket's step 1 first. Then #444's `Role` on top of the arm that passed, by #444's own marks 1 to 3. Then one play run and one recording for both. If this fails, #444 goes on alone as designed.
