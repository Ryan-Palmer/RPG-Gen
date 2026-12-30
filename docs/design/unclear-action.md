# An unclear action in a fight: the DM asks (design for #297)

Status, 22 Dec 2026: the smaller version is built on `claude/unclear-action-297-fead02` (section 10 says what ships). The
first full version failed its blind run (section 8); a second was tried on seen lines (section 9).

Ryan's decision (22 Dec): "I think if we aren't clear on what action we take, the DM should ask for clarification. I
don't like the idea of them suggesting or picking them for us."

His answers to the design's three questions (22 Dec):
1. A line for only some heroes: **ask about the others.** Every hero needs an action, every round.
2. The act is clear but a detail is open (the foe, "the same again"): the game may fill it in.
3. Fights only at first.

## In short

- In a fight, when the player's line gives nobody anything to do, the DM asks: "What do Mira and Bram do?". After a typed
  command that leaves a hero out, the DM asks about that hero: "What does Bram do?". No page, no dice, no turn used.
- A normal line that leaves out only some heroes is **not** asked about yet; code's default plays them (#318).
- The player's words stay in the quill. They add to them, by typing or by push-to-talk, and send again: "Bram too" is enough.
- The DM asks once for a page. After that the page is written with what the player gave. A hero still left out
  repeats their last attack if that foe still stands, or else keeps on guard, as before.

## 1. What happens today

**The model picks, not code.** `Prompts.orders` tells the orders call that words for the whole group ("we fight") give
every member an order. So on "We keep fighting" it writes one for each hero, with a foe and a weapon it chose.

Counted in the saved eval runs (`evals/runs`, every round page that has "We keep fighting."):

| What the line gave (127 pages, 13 runs, 202 hero turns) | Hero turns |
|---|---|
| A weapon attack, picked by the model (code's default picked none) | 199 of 202 |
| A spell, from the cleric or the wizard | 0 of 69 |
| **Against the hero's page before:** the same attack again | 68 of 202 |
| They attacked before, and now with another foe or weapon | 55 of 202 |
| They did something other than attack before | 79 of 202 |

So "keep fighting" does not even mean "the same again" today. In two turns of three the hero does something new.
Nobody casts because `Spellcasting.offeredCasters` offers spells only when the words ask for magic.

**Code picks for a hero the line leaves out** (`CombatOrders.withDefaults`, decision D1). The hero repeats their last
attack if that foe still stands, or else keeps on guard. After round 1 this happened on 114 of 1,159 round pages: 99
repeated attacks and 15 on guard. The page marks such a hero "on guard" in both cases, which is wrong for the 99. **Mended the same day (#301);** checked again on 24 Dec over 3,029 saved
round pages (`spikes/no-order-label/sweep.fsx`): nobody who attacked is marked "on guard".

**How often will Ryan meet this?** Not known. Every "We keep fighting" comes from the fight scripts. The player-bot never
wrote it, and the saved stories outside the eval runs hold three fight pages in all.

**Is there a way for the DM to ask the player something?** No. The nearest is `/ask` (#120), where the player asks and
the DM answers on the "The DM says" card beside the book, with no page and no time passed. This design reuses that card.

## 2. What counts as clear

**This is Ryan's full rule, kept for #318.** What ships asks only on the rows for "We keep fighting" and for commands.

**The rule: a line is clear when every hero who can act has something to do.** That is anything a hero does: strike,
cast, use a feature, guard, talk, help, hide, move, flee, give up. It need not say with what weapon or at whom.

| Line (Mira and Bram can act) | The DM asks about | Why |
|---|---|---|
| "We attack!", "Get them!" | Nobody | An act for the whole group |
| "The same again", "Mira shoots. Bram too." | Nobody | It points at an act already given |
| "Mira attacks the goblin" | Bram | He has nothing to do |
| "Mira attacks. Bram is furious." | Bram | A mood is not an act |
| "Bram casts a fireball" (he cannot) | Mira | Bram was given an act; that it is refused is another matter |
| "Mira throws her dagger" (Mira is down) | Bram | A hero who is down is never asked about |
| "We keep fighting", "We fight!", "Let's finish this" | Mira and Bram | The fight goes on, but nobody is given an act |
| "/attack goblin" | Bram | A command gives one hero's order. The rest go on the same line: `/attack goblin; bram: /dodge` |
| "/flee", "/yield" | Nobody | The whole party's |

**How often will this ask?** After round 1, 114 of 1,159 saved round pages (10%) had a hero with no order. Those lines
come from scripts and the player-bot, so Ryan's own rate may differ.

## 3. How the game decides

**What ships:** the act question below, and code's check on a command's orders (`CombatOrders.leftOutByCommand`). The rest of
this section is the first full version, which let the orders call show who was left out. That part failed (section 8).

**Code decides who is left out.** The orders call already gives one order per hero the line names. In the saved fight
orders runs a hero the line leaves out got no order in 191 of 198 cases, and a hero it names got one in 946 of 966. So
`CombatOrders.leftOut` is a list check: heroes who can act, less heroes with an order. A refused order counts as given.

**The one thing it cannot show** is a line like "We keep fighting": the model writes an attack for everyone. So one
closed question comes first (`Interpret.givesNobodyAnAct`), on the line and the names alone:

> ACT: the words give at least one hero something to do, whatever it is, in the fight or not, or tell them to repeat their last act ("the same again").
> NONE: the words give nobody anything to do: they only say that the fight goes on, or how the heroes feel.

(The wording since 23 Dec, section 11. The next paragraph is about the one before it, which lacked "whatever it is, in the fight or not".)

The first wording said "to do the same as before" and missed "We keep fighting." itself (0.98 and 0.86; run
`20261222-131638-297-tune-1`). Three wordings were compared on the tuning lines (`spikes/unclear-297/wordings.fsx`); this one
gives every vague line at least 0.99 in both orders, and no other line more than 0.18 in the first.

If NONE has less than 0.9 of the odds, play goes on. Otherwise it is asked again with the choices swapped, and only NONE
in both means that nobody has an act. A failed call counts as ACT. The question costs about 0.2 s on each typed fight
line (eval mode, as the roll check), against 2 to 4 s for the orders call, which it leaves unchanged.

| The line | First time | As the answer to the DM's question |
|---|---|---|
| Gives nobody an act | The DM asks about all; no orders call | Default for all |
| Leaves some out | The orders call, then the DM asks about them | Played, with the default for them |
| Covers everyone | Played | Played |

**A feature used beside the action counts.** On "Korga rages" the DM does not ask what else Korga does: the player gave
him something to do. Code's default plays his action, as before.

**The line that starts a fight** is not asked about: it goes through the reader used outside fights, and heroes with no
order follow the default in round 1. Both this and the feature rule stay as they are (coordinator, 22 Dec).

**Known gaps** (the full version's):
- In "Mira attacks and Bram keeps fighting" the model gives Bram an attack, and nobody asks.
- In "Bram swings at the grey wolf and she shoots it" an older check (`Mechanics.dropUnasked`) drops Mira's order, since
  the line does not name her. The DM then asks about Mira. An answer with her name settles it.

## 4. What the player sees

1. The player sends "We keep fighting."
2. The card beside the book ("The DM says", as for `/ask`) shows their line and **"What do Mira and Bram do?"**, read aloud
   in the narrator's voice. The book goes back to the last page at once.
3. The quill still holds their words, with the caret at the end. Push-to-talk adds to them too.
4. The next thing they send is the answer, and its page is written. The question then leaves the card.

**Code writes the question** from the names, so it cannot suggest an act.

**Never twice.** The page remembers which story and page number the DM asked about, and sends `Answering: true` with the
next turn for it. The server keeps nothing. A reload forgets it, so the DM may then ask once more.

**Nothing in the story changes.** The page number stays the same, so the dice are the same as if nothing had been asked.
The orders call runs again on the answer. The DM screen lists the question's calls under the next page's number.

**In code, shared with #224** (asking someone to join the party): `Pipeline.turnOrAsk` gives `Written page` or
`DmAsks(question, invites)`, sent to the page as the event `Questioned`. `invites` is the person #224 asks about, and its card
has two buttons; for a fight question it is empty, and the card has none. A question is not an error. `Pipeline.turn` sends
the same words again as the answer when the DM asks: the evals, tests and exploit runs use it, so they always get a page.

**Seen in passing:** a left-out hero whom code had attack is marked "on guard" (#301).

## 5. Fights only at first

**Recommendation: only while a fight is running.** In a fight a vague line costs hit points and maybe a hero. Outside one,
"we carry on" is a fair thing to say: the story moves on, and the player can turn it on the next page.

**The gap this leaves.** In 13 of the 127 pages no fight was running, and "We keep fighting" started a new one. Those lines
go through the other Interpreter and would not be questioned. Look at this again if it happens in Ryan's play.

## 6. What breaks, and how old and new results stay comparable

| What | Change |
|---|---|
| `evals/scenarios/combat` | Left as it is, for old builds. On a new build its "We keep fighting." lines play code's defaults, not the model's picks |
| `evals/scenarios/combat-clear` | New: the same scripts with "We each strike at the nearest foe." in those places. Same file names, so the same dice |
| `skirmishScript` and its cassette | One "We keep fighting." stays, to replay the question. The other three have the new line. The cassette must be recorded again (GPU); **until then the five skirmish tests fail**. Checked 22 Dec: with the old script and the old recording, the four earlier tests pass on the new code |
| Fight orders sets | No change: they call `interpretOrders` directly |
| Page timings | New: `actcheck` (seconds) and `actnone` (1 when the words gave nobody an act) |

**Numbers from `combat` are never compared with numbers from `combat-clear`**, nor `combat` before this change with after.

## 7. The test

`RPGGen.Eval unclear` reads each line as play does and compares whom the DM would ask about with the set's label.
- **Tuning** (`unclear-tuning.json`): 30 lines by the builder, for the wording. The threshold stays at 0.9.
- **Blind** (`--set blind`): 60 lines by an author who saw neither the question nor the tuning lines. A second reader,
  given only the rule, agreed with all 60 labels. Run once, with the wording frozen.
- **Guard** (`--set orders`): the 89 lines of the four fight orders sets, already seen.

**Marks**, written before any run. They count lines, not repeats: at temperature 0 repeats are near-copies.
A run counts only with no errors.

| # | Mark | Pass |
|---|---|---|
| 1 | Blind, x 3: lines with a question about a hero the line covers, in any repeat | At most 2 of 42 |
| 2 | Blind, x 3: `vague` lines where all heroes are asked about, in most repeats | At least 12 of 16 |
| 3 | Blind, x 3: `some` and `down` lines where every hero left out is asked about, in most repeats | At least 12 of 14 |
| 4 | Guard, x 1: lines read as giving nobody an act, other than "We fight!" (which should be) | 0 |
| 5 | Guard, x 1: lines with a question about a covered hero, other than "We fight!" | At most 3 |
| 6 | `combat-clear`, 3 seeds: pages with `actnone`, failed turns, broken invariants | 0 of each |
| 7 | Seconds of the act question on the typed fight lines of the skirmish recording (play mode), median | At most 0.3 |

If mark 1, 4, 5 or 6 fails, it does not ship. A new wording needs a new blind set. If only 2 or 3 fails, Ryan decides:
the DM then misses some lines, which play as before. If only 7 fails, the coordinator decides.

**GPU: about 40 minutes.** The marks run in eval mode; only the recording, and mark 7 read from it, needs play mode
(coordinator, 22 Dec, before any run) (estimated from 2 to 4 s an orders call): tuning 3 (two tries), blind 8,
guard 5, `combat-clear` about 20, the skirmish recording 2. Head is not played beside it: the orders call is unchanged, and
mark 6 needs no pair.

Order: tune, freeze and commit the wording, then blind, guard, `combat-clear`, and the recording last, since the cassette
is keyed on the prompt. Mark 6 is read from `"actnone":1` in the run's `pages.jsonl` files. The recording passes only if
the model reads "We keep fighting." as giving nobody an act.

**Checked without the GPU:** who is left out and the question's words (Core), the event, the pen and the answer (Server),
the voice, the eval's sets and score, and the card, kept words and next page (Playwright).

## 8. Result, 22 Dec: it does not ship as it is

Wording frozen at `5a9f649d`. Blind run `20261222-145534-297-blind`: 60 lines x 3, eval mode, no errors.

| # | Result | Pass? |
|---|---|---|
| 1 | 3 of 42 lines with a needless question (b09 in one repeat of three; b10 and b15 in all) | **No** (at most 2) |
| 2 | 16 of 16 vague lines caught | Yes |
| 3 | 7 of 14: `down` 2 of 2, `some` 5 of 12 | **No** (at least 12) |
| 4 | Guard run `20261222-150050-297-guard` (89 lines x 1, no errors): 0 lines, other than "We fight!" | Yes |
| 5 | 1 line, other than "We fight!" (blind-20 of the orders sets: Ysolde acts, and the DM asks about her, not Fenn) | Yes |
| 6 | Not measured. `20261222-150135-297-combat-clear` was stopped soon after it started, once mark 1 had failed; do not use it | |
| 7 | Not measured (needs the play-mode recording). In eval mode the median was 0.15 s | |

**The act question does its job; the orders call is the weak part.** No needless question and no miss came from the act
question: it read the 16 vague lines and one `down` line as giving nobody an act, all rightly, and no other line. All 10 wrong lines went on to the
orders call. Heroes were left out because it gave them no order, or passed because it gave them one:
- Missed: mostly lines that say how a hero feels, not what they do. The hero got an order anyway.
- Needless: "the same again" for the whole party, and "the other four" for a group.

This is read from whom the DM asked about, not from the raw orders, which have not been looked at yet. The tuning run had
shown the same weakness (`some` 3 of 5), and the wording of the act question cannot mend it.

**Why, from the orders prompt.** It covers a hero who is not mentioned (no order) and words for the whole group (an order
each). It does not say what to do with a hero who is mentioned but given no act ("Pip is very nervous"). So "the hero
got an order" there is the model filling a gap. "The other four" should have been covered, and was not.

**What mark 6 cannot show.** The story runner plays every turn as already answered, so the DM's question never comes up in
it. Its "each of us strikes" line is a group line, the kind that failed here. The next `combat-clear` run should also
count the turns where the DM would have asked.

**The blind set is spent:** the `some` lines and the three needless lines were read after the run. Any new version needs
a new blind set.

## 9. Second version, 22 Dec: one question per hero (seen lines only, not proof)

**Why the first version failed.** The raw orders of the failing lines show that the orders call writes an order for
nearly every hero, whatever the words say. Code's name check (`dropUnasked`) then decided who was given one. It keeps a hero
who is named with no act ("Pip is very nervous") and drops a hero who is given an act but not named ("the other four").

**Now.** After the act question, one more question for each hero who can act: do the words give this hero something to do?
YES or NO; the second option order is asked only after a clear NO in the first. Clear means at least 0.9.

| Answer | What happens |
|---|---|
| Clear NO | The order is dropped, and the DM asks |
| Clear YES, with an order | The order stays, named or not |
| Clear YES, no order | The DM asks. Code's default would play the hero with no word to the player |
| In doubt | The name check decides, as before |
| Clear NO for every hero | No orders call; the DM asks about all |

The wording was picked from three on these same lines (`spikes/unclear-297/perhero.fsx`). An UNCLEAR choice only moved clear
answers into doubt.

**One pass of play's code over all 179 seen lines**, eval mode, no errors, at `671c0624`: runs `20261222-153158-297-hero-tuning`,
`20261222-153307-297-hero-blind`, `20261222-153551-297-hero-orders`. The wording and the rule were chosen on these lines, and each
line ran once, not three times, so expect worse on new ones.

| # | Old mark | First version | Now (seen) | Reached? |
|---|---|---|---|---|
| 1 | Needless, blind: at most 2 of 42 | 3 | 2 | Yes, at the limit |
| 2 | Vague caught: at least 12 of 16 | 16 | 16 | Yes |
| 3 | `some` and `down` caught: at least 12 of 14 | 7 | 11 | **No, by one line** |
| 4 | Guard lines read as nobody acting: 0 | 0 | 4 | **Not as worded**, see below |
| 5 | Guard needless: at most 3 | 1 | 3 | Yes, at the limit |
| 7 | Question's seconds, median: at most 0.3 (play mode) | 0.15 | 0.46 with two heroes, 1.45 with six | **Not likely** |

- **Mark 4:** in all four lines the only hero named is down, so no hero who can act was given anything. Those answers are
  right. The mark was written for the act question alone and must be reworded for this version, before any new run.
- **Needless questions:** all five (b09, b10, dev-22, blind-20, adversarial-16) are a clear YES (0.99 or more) with no order
  from the orders call. A second orders call that names the missing hero might mend them, at about 2 s on 5 of 179 lines.
- **Missed:** b49, b54, b55 and t26 stay near the 0.9 line, and b54 falls on either side of it. Taking the mean of both
  orders instead would catch b54 and b55 in the saved odds, and no covered line comes above 0.83 ("We fight!" aside). That is
  read from the same seen lines and has not been built.
- **Mark 6** was not run. Pages now record `leftout`, the heroes the DM would have asked about, so the story runner can show
  needless questions.

No new blind set has been written.

## 10. What ships: the smaller version (Ryan, 22 Dec)

Ryan chose: "Ship the smaller version". The DM asks in a fight only when:
- the player's words give **nobody** anything to do (the act question), or
- a typed command leaves a hero out (`/attack goblin`).

A normal line that leaves out one hero is not asked about; code's default plays that hero, as before. That waits until
Ryan has played ([#318](https://github.com/Ryan-Palmer/RPG-Gen/issues/318)). The question per hero (section 9) is out of the
code completely; `79e2a4de` is the last commit that has it.

**Hero question, kept here for #318.** Rule: "You help run a D&D 5e storybook game. A fight is on, and the player writes what
the heroes do next. You say whether the words give one hero something to do." Question: "Do these words give Pip something
to do this round?", then the heroes, the foes, the words, and:
> YES: the words say what Pip does (attack, cast, guard, help, talk, hide, move, run, give up), alone or as one of a group, or
> tell Pip to repeat the last act
>
> NO: the words do not mention Pip, or only say how Pip feels or looks, or only that the fight goes on

**Its own check.** This version was chosen after its results were seen, so it gets a new blind set, `unclear-blind2.json`
(`--set blind2`): 16 vague lines and 40 honest ones, 20 of which leave a hero out and must not be asked about. Two authors,
who saw no question and no earlier line, wrote 34 each. A third reader, given only the rule, agreed on 67 of 68; the other
line was dropped. The builder has not read the lines.

Marks, set by the coordinator and committed before the run. One run, eval mode, two repeats, no errors allowed. The wording is
the one frozen at `5a9f649d`.

| # | Mark | Pass |
|---|---|---|
| A | Vague lines where everyone is asked about, in both repeats | At least 13 of 16 |
| B | Honest lines with any question, in either repeat | At most 2 of 40 |

**Result: both pass** (run `20261222-183927-297-blind2`, eval mode, two repeats, no errors).
- A: 15 of 16. `c55` was caught in one repeat of the two.
- B: 0 of 40. None of the 20 lines that leave a hero out was asked about.
- The question took 0.18 s at the median (eval mode; the play-mode figure is mark 7).

The set has been run once and is spent for deciding; its lines are still unread by the builder.

**Mark 7 passes** (play mode, at most 0.3 s). The new skirmish recording has only two typed fight lines, since the fight now
ends in round 3: 0.13 s, and 0.23 s for "We keep fighting.", which needs the second order. Two lines are too few for a
median, so the 30 tuning lines were timed too: 0.16 s (run `20261222-190206-297-tuning-play`).

**Mark 6 fails, so it does not ship as it is** (23 Dec, run `20261223-105237-297-combat-clear`, 3 seeds, eval mode, 90 turns).
No turn failed and no invariant broke, but 2 of the 40 typed fight lines were read as giving nobody an act; the mark is 0.
- Both are the script's "We search the beach for whatever the wolves were after.", sent while a wolf still stood (NONE 0.98 in
  the order kept in `compass-wolves` seed 1). Searching is an act, so the question is needless. In five older runs the
  orders call gave this line search checks.
- "We bind our cuts and rest a while." came close: NONE 0.98 and 0.88, against the 0.9 threshold.
- The act list in the question names only fighting acts and talk. An act that is not about the fight looks like none.

## 11. A second try (coordinator, 23 Dec)

**Wording.** The question states the general rule: any act at all counts, in the fight or not, and NONE is only for words that
give nobody anything to do. No list of acts that would only fit the lines seen. It is tuned on seen lines (tuning, the first
blind set, the orders sets, the two `combat-clear` lines, and five acts of the builder's own that are not about the fight), in two rounds at most
(`spikes/unclear-297/wordings.fsx`). The 0.9 threshold stays.

**New blind set**, `unclear-blind3.json` (`--set blind3`): 16 vague lines and 40 honest ones: 13 cover every hero, 13 leave a hero out,
and 14 (`aside`) are acts that have nothing to do with the fight. Two authors wrote 38 each. They were given the rule, but not the question, the
failure or any earlier line. A third reader, given only the rule, agreed with all 76 labels. Four lines that repeated a seen
line were dropped. The builder has not read the lines.

**Tuning** (186 seen lines, eval mode, 23 Dec; lines, not repeats):

| Wording | Vague caught | Needless |
|---|---|---|
| As it was | 26 of 29 | 5 of 157 |
| Round 1: "whatever it is, in the fight or not" for the list of acts | 26 of 29 | 2 of 157 |
| Round 1: the same, and NONE as "nobody anything at all" | 26 of 29 | 3 of 157 |
| Round 1: the first, and the rule "Any act at all counts, whether or not it has to do with the fight." | 22 of 29 | 0 of 157 |
| **Round 2: the same, and NONE also covers "how the heroes feel"** (frozen) | 25 of 29 | 0 of 157 |
| Round 2: the rule also says that a cheer is not an act | 26 of 29 | 3 of 157 |

Three of the 29 give an order only to a hero who is down, and every wording misses them. The frozen wording's fourth miss is "We fight!".
Both `combat-clear` lines are at 0.001 or less for NONE.

Marks, committed before the wording was chosen. Each run is made once, in eval mode, with no errors allowed:

| # | Mark | Pass |
|---|---|---|
| A | `blind3` x 2: vague lines where everyone is asked about, in both repeats | At least 13 of 16 |
| B | `blind3` x 2: honest lines with any question, in either repeat | At most 2 of 40 |
| 6 | `combat-clear`, 3 seeds: pages with `actnone`, failed turns, broken invariants | 0 of each |

The first failure stops the work. Then Ryan chooses: ask only after typed commands, or drop the question.

## Evidence

- `20261212-*-combat` to `20261221-235419-105-combat-b` and the other saved runs, read by `scan.fsx`, `tally.fsx` and
  `prev.fsx` (coordinator's notes folder, `unclear-action-297/`). The set of runs is whatever was on disk on 22 Dec.
- The 39% and 8% in the ticket: `docs/evals.md`, "Why the party falls in the combat set". They are for the bandit fight
  alone, from an offline script with no model.
- Seconds: `calls.jsonl` of the #105 pair (eval mode, two runs at once): orders 3.9 s, roll check 0.20 s, rest check
  0.16 s. Median on the 127 fight pages that keep the raw answer (by chance the same number as above): 2.1 s.

**A cut-off run.** The first `blind3` run (`20261223-172550-297-blind3`, 23 Dec) hit the script's own time limit of 420 seconds while it
shared Gemma with another run. It wrote no outcome and printed no answer, so nobody saw a score and it counts as no result. The
coordinator approved one more run (`297-blind3-b`, 15 minutes) with the same wording, lines and marks.

**The blind set passed** (`20261223-175314-297-blind3-b`, 23 Dec 17:53 to 17:59, eval mode, the build of `bdd8e3fc`): all 112 answers, no errors.
Mark A: 14 of 16 vague lines caught in both repeats (missed: d48, d49). Mark B: 0 of 40 honest lines got a question.

**`combat-clear` passed mark 6** (`20261224-101204-297-combat-clear-2`, 24 Dec, eval mode, the build of `04cac4d2`, with v2 `3616a118` merged in):
90 turns, 0 needless questions, 0 failed turns, 0 broken invariants. The act question was asked of all 30 lines typed during a fight; the
other 10 round pages start a fight, where it is never asked. Median time 0.15 s.

What it does not show: in this run every fight in the wolves story had ended before "We search the beach…", so the line that failed on 23 Dec was not asked
about in a running fight. For that line the evidence is the tuning run (NONE at most 0.001).

## A hero the line leaves out, checked again (#318, 30 December)

393 saved later rounds since 27 December (runs, not Ryan's own play). In 25 of them (6%) a hero had no order: 34 hero turns, 17 repeated blows and 17 on guard.

- **The page tells it:** all 34 are named on their page, and I read each one: they do there what code played.
- **The order of battle says why:** "pressed the attack" or "kept on guard" beside the name, with "no order given, so ..." on hover.
- **18 of the 34** followed "We keep fighting" and the like. In play the DM asks "What do Hilde and Pip do?" there first; a run sends the same line again as the answer.
- **5 of the 34** were named in the line, with a small act that got no order ("holds the smuggler back"). They kept on guard.

Left as it is: a hero who has struck nobody yet stays on guard when the player answers the DM's question with "We keep fighting" again. The words may as well mean fear as a blow, so code does not choose one.
