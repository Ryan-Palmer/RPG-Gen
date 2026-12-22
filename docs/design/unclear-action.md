# An unclear action in a fight: the DM asks (design for #297)

Status: design, 22 Dec 2026. No code yet; the build waits for the coordinator's yes. No GPU was used.

Ryan's decision (22 Dec): "I think if we aren't clear on what action we take, the DM should ask for clarification. I
don't like the idea of them suggesting or picking them for us."

## In short

- While a fight runs, one short closed question reads the player's line: does it name an act, or not?
- If it does not, the DM asks "What do Mira and Bram do?". No page, no dice, no turn used.
- The player's words stay in the quill. They add to them or change them, by typing or by push-to-talk, and send again.
- A line that gives at least one hero an act is clear. The heroes it leaves out act as they do today.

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
repeated attacks and 15 on guard. The page marks such a hero "on guard" in both cases, which is wrong for the 99.

**How often will Ryan meet this?** Not known. Every "We keep fighting" comes from the fight scripts. The player-bot never
wrote it, and the saved stories outside the eval runs hold three fight pages in all.

**Is there a way for the DM to ask the player something?** No. The nearest is `/ask` (#120), where the player asks and
the DM answers on the "The DM says" card beside the book, with no page and no time passed. This design reuses that card.

## 2. What counts as clear

**The rule: a line is clear when it gives at least one hero an act.** An act is anything a hero does: strike, cast, use
a feature, guard, talk, help, hide, move, flee, give up. It need not say with what weapon.

| Line | Clear? | Why |
|---|---|---|
| "I attack the goblin", "Bram holds the line" | Yes | An act |
| "We attack!", "Get them!" | Yes | An act, though it names no foe (question 2 for Ryan) |
| "The same again", "Mira shoots again" | Yes | It points at an act already given |
| "Bram guards the door" (Mira left out) | Yes | One hero has an act; Mira follows D1 |
| "Fenn throws his dagger" (Fenn is down) | Yes | The act is clear; it cannot be done, as today |
| "/attack goblin" and every other command | Yes | Never asked about |
| "We keep fighting", "We fight!", "We carry on", "Let's finish this" | No | The fight goes on, but nobody is given an act |

**A line for only some of the party: play it.** Asking about each hero left out would have stopped 114 clear pages in the
saved runs. That is about as many as "We keep fighting" itself (also 114 after round 1).

**A weak spot.** "The same again" is played as today: the model picks from the story so far, and a caster gets no spell.
Code could repeat each hero's last order exactly. That is left out of this ticket. A third answer in the question could
be confused with "Mira strikes again", and a wrong "same" would replace a clear order.

## 3. How the game decides

**Code cannot tell from what comes back today.** "We keep fighting" and "We attack!" both come back as attack orders with
a foe and a weapon. The answer is never empty either (0 of the 127 fight pages that keep the raw answer). So the model
must be asked. Two ways:

| | A field in the orders call | A closed question before it (**recommended**) |
|---|---|---|
| Extra call | None | One short one per typed fight line; two when the line looks vague |
| Time | A few more tokens | About 0.2 s (eval mode, like the roll check), against 2 to 4 s for the orders call |
| Can lean towards not asking | No: one pick, no odds | Yes: a threshold on the odds |
| Effect on clear lines | Changes the prompt and schema of every round | None: the orders call is byte for byte as now |
| Testing | All fight behaviour measured again | The question alone, plus one check run |

The brief prefers no extra call. The question is worth its 0.2 s because a needless question is the costly mistake, and
only the odds give a way to lean against it. It also leaves everything measured about fights in place.

**The question** goes through `askOdds`, as the roll and rest checks do. It sees the player's line and the names of the
heroes who can act and of the foes. Draft wording, to be settled on the tuning lines:

> A fight is on. The player says what the heroes do next.
> ACT: the words give at least one hero something to do, or tell them to do the same as before.
> NONE: the words only say that the fight goes on, and give nobody anything to do.

It is asked first in one order. If NONE is not at 0.9 or more, the line is clear and play goes on. If it is, the question
is asked again with the choices swapped, and the DM asks the player only if both say NONE. If the call fails, the line
counts as clear.

**Where:** in `Pipeline.interpretStage`, in the branch for a fight and no command, before `interpretOrders`. It is
skipped when no hero can act. Nothing has been rolled or stored by then.

## 4. What the player sees

1. The player sends "We keep fighting."
2. The card beside the book shows their line, and under it: **"What do Mira and Bram do?"**
3. The quill still holds their words, with the caret at the end.

**The words are written by code** from the names of the heroes who can act: "What does Mira do?", "What do Mira and Bram
do?". The model writes none of it, so it cannot suggest an act, a foe or a spell.

**On the web page.** The card is the `/ask` card (`TableTalk`): it already shows a line with the DM's words under it, and
screen readers already announce it. Today the page turns to a blank leaf as soon as a line is sent. On a question the
book goes back to the last page at once, without the 2.5 s wait and the "Something went wrong" of a failed turn. The
question leaves the card when the next page is written.

**Read aloud** in the narrator's voice, live and not saved. This is new work: only pages are read today, not `/ask` answers.
`Voice.fs` needs a way to speak one line. In `voice.ts` live sound plays only for the page on view, and not over saved
sound. So the question needs a message kind of its own, for the story and not a page. It is the last step of the build,
since the card works without it, but it matters to a player who speaks their turns.

**Answering.** There is no answer mode and nothing to remember on the server. The player sends a line as always.
- **Typing:** add to the words or replace them.
- **Push-to-talk:** hold F2 and speak. Dictation adds to what the quill holds, so it reads "We keep fighting. Mira casts
  Fire Bolt at the wolf and Bram guards her." That names acts, so it is clear.
- **The same vague words again:** the DM asks again. Playing them would be picking for the player.
- **A clear line wrongly questioned:** other words or a command (`/attack goblin`) get past it.

**Nothing in the story changes.** The page number stays the same, so the next page rolls the same dice as if nothing had
been asked. A reload loses the question. The DM screen lists the question's calls under the next page's number, as it
does for a failed turn.

**In code** a turn gets a third outcome beside a page and a failure, and one new `TurnEvent`. It must not travel as an
error: the page would say something went wrong, and the eval runner would count a failed turn.

**Seen in passing, for a ticket of its own:** a left-out hero whom code had attack is marked "on guard". "No order given"
would be true in both cases.

## 5. Fights only at first

**Recommendation: only while a fight is running.** In a fight a vague line costs hit points and maybe a hero. Outside one,
"we carry on" is a fair thing to say: the story moves on, and the player can turn it on the next page.

**The gap this leaves.** In 13 of the 127 pages no fight was running, and "We keep fighting" started a new one. Those lines
go through the other Interpreter and would not be questioned. Look at this again if it happens in Ryan's play.

## 6. What breaks, and how old and new results stay comparable

| What | Change |
|---|---|
| `evals/scenarios/combat` (two such lines in each of three scripts) | Left as it is, for old builds. A copy, `combat-clear`, has "We each strike at the nearest foe." in their place. Same file names, so the same dice |
| `skirmishScript` and its cassette (four such lines) | The same new line, then recorded again (GPU) |
| Fight orders sets | No change. They call `interpretOrders` directly, after the question, so "We fight!" and its label stay, and so does "we fight" in the orders prompt: both now cover a vague line that the question misses |
| `run` with a script | A questioned line uses up its turn. It is counted as `DmQuestions` in the scorecard, not as a failed turn |
| `run` with the player-bot | The bot is shown the question and answers once. A second question uses up the turn, and is counted |
| `play`, `exploits` | They print or record the question and go on |
| Fake engine | The canned fight asks once on "We keep fighting", for Playwright |

**The new line keeps the old shape:** the model already turned the old line into an attack by each hero in 199 of 202
turns. It still makes a new baseline. **Numbers from `combat` are never compared with numbers from `combat-clear`.** Before
the feature is judged, head plays `combat-clear` beside the new build. That run is the feature's baseline and the first
one for later fight work.

The new scripts and the runner's `DmQuestions` count each land in a commit of their own, before any run.

## 7. The test

**Lines**, in `evals/unclear/`, scored by a small new `RPGGen.Eval unclear` command. None comes from Ryan's stories.
- **Tuning set:** 30 lines (15 clear, 15 vague) by the builder, for the wording. The threshold stays at 0.9.
- **Blind set:** 60 lines (36 clear, 24 vague) by a fresh agent that sees section 2's rule and the fight fixtures, but not
  the question or the tuning lines. The clear half includes lines for one hero, "again" lines, attacks that name no foe,
  downed heroes and dictated run-on lines. It is committed before any run, and run once with the wording frozen.
- **Already there:** 88 of the 89 lines in the four fight orders sets are clear (all but "We fight!"), and 200 different
  player-bot fight lines from saved runs. Both have been seen, so they only guard against needless questions.

**Marks**, fixed once the design is accepted. The question runs at temperature 0, so repeats are near-copies, not new samples.
Marks 1 to 3 therefore count lines, each run 3 times.

| # | Mark | Pass |
|---|---|---|
| 1 | Blind clear lines questioned in any of the 3 repeats | At most 1 of 36 |
| 2 | Blind vague lines questioned in at least 2 repeats | At least 18 of 24 |
| 3 | "We keep fighting." in `wolves-fight`, `wolves-down`, `goblins-fight` and `bandits-fight` | Questioned in every repeat of all 4 |
| 4 | The 88 clear fight orders lines questioned, x 1 | 0 |
| 5 | The 200 bot lines, x 1; every questioned one is read | At most 2 that are clear by section 2 |
| 6 | `combat-clear`, 3 seeds, new build | 0 questions, 0 failed turns, 0 broken invariants |
| 7 | Time added to a clear line, play mode, median of 30 | At most 0.3 s |

Also reported, with no mark: the highest odds for NONE on any clear line, to show how much room the 0.9 leaves.

If mark 1, 3, 4, 5 or 6 fails, the feature does not ship. A new wording needs a new blind set. If only mark 2 fails, Ryan
decides: the DM then misses vague lines, which play as they do today. If only mark 7 fails, the coordinator decides.

**GPU: about 45 minutes**, asked for in advance:
- The lines, tuning included: about 600 short questions, 5 minutes.
- Head and new on `combat-clear`, side by side in eval mode: 32 minutes (what the #105 pair took).
- The time check in play mode, the skirmish recording and two mode changes: about 8 minutes.

**Without the GPU:** unit tests for the question's words (one, two and three heroes; one down) and for the odds rule. A
pipeline test that a questioned line gives no page and no dice. Playwright for the card, the kept words and the next page.

## 8. Questions for Ryan

1. **A line that gives only some heroes something to do ("Bram guards the door"): play it, or ask about the others?**
   Recommendation: play it. The others go on with their last attack or keep on guard, as now.
2. **When the act is clear but a detail is open, may the game fill it in, as today?** "We attack!" does not say which foe.
   "The same again" is not repeated exactly: the model reads it from the story so far. Recommendation: yes, play both. But
   "We fight!" and "We keep fighting" name no act, so the DM asks.
3. **Fights only at first?** Recommendation: yes. Outside a fight a vague line costs little, and questions would slow the
   story.

## Evidence

- `20261212-*-combat` to `20261221-235419-105-combat-b` and the other saved runs, read by `scan.fsx`, `tally.fsx` and
  `prev.fsx` (coordinator's notes folder, `unclear-action-297/`). The set of runs is whatever was on disk on 22 Dec.
- The 39% and 8% in the ticket: `docs/evals.md`, "Why the party falls in the combat set". They are for the bandit fight
  alone, from an offline script with no model.
- Seconds: `calls.jsonl` of the #105 pair (eval mode, two runs at once): orders 3.9 s, roll check 0.20 s, rest check
  0.16 s. Median on the 127 fight pages that keep the raw answer (by chance the same number as above): 2.1 s.
