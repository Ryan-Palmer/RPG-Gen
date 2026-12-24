# The first mystery has nothing behind it (#380)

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

**Step 1, plans only: head, A, and A with B, each on the same 40 starts** (#469's 28 written worlds, 6 typed briefs, the three samples twice; `plans.fsx`). At most 40 minutes, eval mode. Two arms at a time, ten starts a turn, so that each arm works under the same load (`plans.sh`).
It runs only when #469's blind worlds have passed, with #469's newest tip as head. At #444's 25 s a plan it may not finish: no plan starts after 37 minutes, and only the starts that all three arms have are scored, and each bar counts as a share of them.
Two new blind readers on mixed cards (`plans-sheet.md`, `plans-score.fsx`). A card counts when both say so.

| Mark | Passes when |
|---|---|
| T1 the first secret says who or what | 34 of 40 (now 1 in 10) |
| T2 it says why too | 28 of 40 (now none) |
| T3 whole plans, kept by code's checks | at least head less 1 |
| T4 scenes that are a deed of the party, or more than one thing | head plus 2 at most, of 160 |
| T5 causes that are alike: the same kind of doer and the same reason | at most 4 of 40 share one |
| T6 time to plan, p50 | at most 2 s more |
| T7 clues that tell the whole truth, of 120 | at most 6 |
| T8 secret and scene fit each other | at least head less 2 |
| T9 turning points with a good place (#469's M2), of 120 | at least head less 3 |
| B1 (arm B) the first secret is what the opening shows | 30 of 40, and 5 more than arm A |

Reported: clues that are only a noise; events that name their place (#469's rule); beats left with no truth of their own. **If only T9 fails, the one rewording is `Place` before `Truth`.**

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

## As built (24 December, coordinator: go; no model run yet)

The order is put to #469's session, which has not answered yet. On #469's tip `a18ff648`: arm A is `claude/beat-truth-380`, arm B one commit more on `claude/beat-truth-380-b`.

- **The order:** a turning point is `Truth, Place, What, Lead, Needs, Barrier`, a node beat `Truth, What, Lead, Needs`. #469 found that the place must come before the event; that stays. T9 tests whether the truth may come before both.
- **Who sees a truth:** the calls that plan (an act's beats, the clues, the reviser). Not the calls that write words which players read (#486's lead, night events, job offers), nor the Resolver or the storyteller. A spoken reply that holds an untold truth is caught by the check that already catches secrets.
- **Side quests** keep their leads as secrets: another request, another ticket.
- Beats of older stories have no truth and keep their lead. So does a beat whose truth an earlier beat already has: a secret is found by its truth, so two beats may not share one.
- **Known gap:** when the reviser rewords or recasts a beat, its truth stays as first written.
- `compass` and `skirmish` do not replay on #469's tip already: the same 17 tests fail there and here. They are recorded once, when all of this lands.

## With #444's `Hides` as one change?

**One landing, yes; one measurement, no.** Both open the same request and both need the cassettes, so they should be recorded once.

- **They help each other.** #444 found that a person's `Role` carries the secret to the Resolver on every page. With a truth behind each beat that hurts more: the role "a smuggler who stole the bell" gives away what the truth now holds. My change does not cure that; #444's new meaning of `Role` (who anybody can see they are) does.
- **As designed they would clash.** The cast is there for the beats, so what a person hides is mostly the truth of a beat they are in. `Hides` as a notebook secret of its own would put one fact there twice, earned by different clues, and the notebook has only two places for open secrets.
- **What I would try:** take #444's new `Role`, and let the beat's truth hold what they hide. A `Hides` field stays only if people turn out to hide things that no beat's truth tells. The plans of step 1 can show how often that is, with no more GPU time.
- **The order:** this ticket's step 1 first. Then #444's `Role` on top of the arm that passed, by #444's own marks 1 to 3. Then one play run and one recording for both. If this fails, #444 goes on alone as designed.
