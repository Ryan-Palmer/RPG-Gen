# Words to a companion played as the deed (#487)

**Counted again on 27 December, on newer runs and with the pages read too: `talk-acts.md`.**

**Parked 25 Dec, nothing in play.** One closed question ("only said, or done now?") was built and tried. It lost no real act of 150, but left 6 of 15 wrong talk plans (5 allowed), and the player's words were on
9 of 12 of the corrected pages (section 5). The code is on `claude/word-as-deed-487`; `spikes/word-as-deed-487/words.fsx` needs it and does not compile without it. What the hero *spoken to* does unasked is #513.

25 Dec. Sections 1 and 2 are from saved runs, before any code. **Decided the same day (coordinator): build the question, asked on every such act, with no list of words.** It is built: `WordsOnly`, `SideQuestions.askWordsOnly`.

## 1. The count

Every saved page outside a fight whose plan was saved and whose line has one hero say something to another (found by verbs of speech, then picked by hand): 48 pages, 21 lines (#379's and #481's runs).
Two blind readers marked the plan, the beat and the page (`spikes/word-as-deed-487/`). They name the same five pages:

| Line | Played as | Pages |
|---|---|---|
| Pip tells Hilde, out of earshot, that he'd like a closer look at Quentin's notes | he sneaks over and reads them; Hilde "provides cover" | 2 of 2 |
| Bram mutters to Mira that he's never paid a toll and isn't starting with that fellow | he stares the toll-keeper down | 1 of 2 |
| Mira tells Bram she's dying to know what was in Wilmot's bottles | she goes through the bottles | 1 of 2 |
| "Have we any bread left?" Ysolde says quietly to Fenn | she searches her own packs and gives bread away | 1 of 2 |

- **5 of 48 pages, 4 of 21 lines.** Small numbers, and the lines were written to test talk, so this is no rate for real play.
- **It is the Interpreter.** In all five the plan holds the speaker's deed. In the 43 others neither the plan nor the page gives the speaker one, for both
  readers (3 of the 43 plans lose the words and keep the act that the line writes).
- **On two more pages the hero spoken to does something of their own.** Told to put his boots on, Pip ignores it and eats his apple (in the plan, no roll). Asked for
  bread, Fenn holds a crust out to the child (on the page only; the plan was clean). The question below reaches neither.
- **The deed is always rolled** (a check or a contest), and the words are gone from the plan. "Ask of each action: could it fail in an interesting
  way? ... when in doubt, roll" pushes that way.
- Orders to a companion ("keep an eye on the stair") are carried out by the companion. That is right, and stays.

## 2. The smallest cure: one closed question

After the Interpreter, outside a fight.

1. **Code decides when to ask:** a hero's act is rolled, a rest, a cast or an attack, and that hero's own clause of the player's words (cut as
   `CastChoice.told` cuts them, outside quotes) names another hero. An act with no roll is never asked about.
2. **The question**, about that act: do the player's words only have Pip *say* something to a companion (tell, ask, wish, plan, refuse), or do they have him
   do this now? Two answers, both orders, the second only if the first says "only say".
3. **When both say so,** the act becomes the hero's words, with no roll: "says to Hilde: ..." and the player's own line. Acts of heroes who open no clause of
   their own (Hilde's "cover") go with it. Any doubt leaves the plan as it was.

No prompt that exists changes, so no labelled set moves except where the question fires.

**What it costs.** All five faults meet the trigger. So do about 920 of the 8,779 saved plans (10%; a script's rough cut, not `told` itself), nearly all of them real acts ("Mira goes up first and lowers the rope for Bram").
Those are one short call (about 0.35 s) and no more. They are also the danger: about 1,000 honest acts asked about for five faults, so one wrong
answer in 200 would do as much harm as the cure does good. Mark 3 holds that.

**Not chosen.** A rule in code alone: it needs a list of words for saying and wishing, and "tells Hilde to wait and creeps up to the notes" is both. A sentence in the
Interpreter's prompt: tried for #440, and skill checks fell under their gate.

**What it does not reach.** A deed planned with no roll (none seen; the Black Anchor line, "asks Fenn if they should head toward the tavern", was
planned as talk). A question to a friend that the page leaves out (Mira's view of Hob, the night watch): that loses words and makes no deed; it is near #436.
Words to somebody outside the party. A deed given to the hero spoken to (the two pages above).

## 3. Marks (frozen 25 Dec, before the first run)

**The trigger as built asks fewer acts than the guess above:** `words.fsx gather` puts it to the saved plans of every readable run and finds **478 different acts** in 8,243
different plans (kept out of the repo; `gather` writes them again), the known faults among them. So mark 3 allows 1 lost act and not 2, which is the same share.

**Tuning** (`tune.jsonl`, 64 acts): 28 to be read as only said (the four known faults; other seen talk and lines of mine, each with a deed that I made up for it) and 36 real acts (16 of mine, with words
as well; 20 drawn from the saved acts). At most two wordings, then frozen.

**The unseen set:** 100 lines by a fresh author who sees no code, wording or sample. 50 are talk to a companion that names a deed (wishes, plans,
refusals, questions, opinions). 50 are real acts that name a companion, 20 of them with words as well ("tells Hilde to wait and creeps up to the notes"). Each
is interpreted three times. The question is put to the same plans, so head is the plan before it and the arms differ by nothing else. Two blind
readers judge every plan that differs or is rolled; a third decides.

| # | Mark |
|---|---|
| 0 | Valid only if head plays the words as a deed in at least 12 of the 150 talk plans, on at least 6 lines. If not, there is no result |
| 1 | Talk: wrong plans at most a third of head's |
| 2 | Real acts: at most 1 of the 150 plans loses an act that the line writes |
| 3 | The 478 saved acts: at most 1 real act lost. Two readers judge every act that the answer changes. Asked straight after tuning; the unseen set is played only if this passes |
| 4 | The pages written from the corrected plans (up to 25): the deed is told as done on at most 2, the words are told on at least 80% |

Reported, no mark: the question's seconds on a turn that is asked (eval mode), and the talk lines whose deed was never asked about.

A failed mark is recorded and the set is spent.

**GPU, eval mode:** tuning 10 minutes; the saved acts 6; the unseen set 25 in three jobs (300 plans, about 16; the questions, 3; the pages, 5). Both cassettes should replay
unchanged unless a line of `compass` meets the trigger; the tests will say.

## 4. Decided

25 Dec, coordinator: ask on every act that meets the trigger. If mark 3 fails, asking only where the clause holds a verb of speech is a new choice for the coordinator.

## 5. Results

**Tuning** (`20261225-041903-487-tune-1`, 25 Dec): 27 of the 28 talk acts read as only said, none of the 36 real acts. The one missed (`s14`, an order to put boots back on) had one order at 0.82, under the
0.9 it needs. The first wording is kept and frozen.

**Mark 3, the saved acts** (`20261225-060621-487-saved`): **passes, on its limit.** The question changes 5 of the 478 acts. Two readers (who saw the 5 among 15 others) agree on all five: the four known faults
are only talk, and one is a real act lost, the one allowed. It is "Ysolde whispers to Fenn to keep an eye on the one with the sword while she does the rounds": the plan's search was made up, but
doing the rounds is an act of hers. Both call it borderline. 0.12 s for an act asked (median, eval mode).

**Mark 4 is measured so:** `words.fsx pages` plays full turns of up to 25 corrected talk plans, drawn by a fixed seed, and the pages count on which the question changed the plan. The Interpreter runs
again on these turns, so a few may not. Written before any unseen plan was seen.

**The unseen set** (`20261225-072251-487-unseen-1`, `20261225-073815-487-unseen-2`, `20261225-075222-487-unseen-3`): **mark 1 fails by one plan.** Two blind readers read the 55 rolled talk plans, the 14
corrected ones and 16 clean ones, mixed. They agree on every item, so no third was needed (they are the same model, so this is less proof than two people would be).

| # | Result |
|---|---|
| 0 | Valid, on its limit: head gives the speaker the deed in 15 of 150 talk plans, on 6 lines |
| 1 | **Fails:** 6 of those 15 are left, 5 allowed |
| 2 | Passes: 0 of the 150 plans of real acts changed (120 had an act asked about) |

- **The 6 left.** Three are never asked: "Do you reckon that beggar is really a beggar, Fenn?" has no speaker named and no verb of telling, and Ysolde reads his face. Three are asked and not caught:
  Fenn's boast that he could outrow a gondola (2) and Pip's map (1 of 3; the other two were caught).
- **The question never made a plan worse.** 9 of its 14 corrections are of wrong plans; the other 5 take a needless roll off a boast or a warning.
- **The larger fault is the listener's.** In 18 talk plans, on 8 lines, the hero spoken to does something that nobody asked for: Bram scans the pines, Ysolde looks for eavesdroppers. The question reaches 4
  of them, by the way. With these counted, 29 plans are wrong before and 20 after.
- **Time:** 0.15 s for a turn that is asked (median, eval mode), 0.27 s at the 95th percentile.

The set is spent.

**Mark 4, the pages** (`20261225-083554-487-pages`): **fails.** The 14 corrected plans were played again as full turns. On 12 the question changed the plan again; on 2 (the smugglers) the Interpreter
planned talk by itself, so they do not count. Two blind readers agree on every page.

- **The words are told on 9 of 12 pages (75%; 80% was asked).** One page gives no words at all, one names "a boast", one "a low, gravelly comment". On all three the plan held the player's whole line, and
  the notes had already left out what was said.
- **The boasted or wished deed is told as done on none.** On 2 pages, the most allowed, the readers note another: the pair walk up to the toll-keeper by themselves.
- **A fault of the script, found after the run:** `Corrected` in `written.jsonl` is true on all 14, since a page's timings hold every counter, 0 included. The 12 are those whose saved plan has the
  question's own words ("only says this"). The script now reads the count.

**The readers' briefs were written after the plans and pages had been seen**, and each adds a sentence that `questions.md` does not have:

- Plans: "Saying the words is not a deed, even when dice are rolled for it." Mark 1 does not hang on it: with every rolled plan counted as wrong, 41 of 55 are left.
- Pages: "The gist is what was said, so a reader who sees only the page would know it." **Mark 4 does hang on it.** By `questions.md` alone ("any wording counts; the gist is enough") the pages that name
  "a boast" and "a low, gravelly comment" could pass as told, which gives up to 11 of 12 and a pass. So mark 4 fails by the stricter reading only, and is not judged again.

The failure that decides is mark 1.

**Words lost in the notes (no ticket yet).** On the three corrected pages that do not say what was said, the plan held the player's whole line. The Resolver's notes kept only that somebody spoke ("Bram's low, gravelly
comment barely carries over the roar of the surf") or how the listener looked, and the Narrator, who writes from the notes, could tell no more. So a right plan is not enough: a line that is only talk can
still leave the page without its words. #436 counted the same loss for small acts and found no cure in a note to the Narrator. Three pages are too few to act on.
