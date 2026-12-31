# Powers beside a blow (#610)

**What stands (31 December): section 7.** Code adds no power, spell or blow that Gemma's orders leave out. The adds of sections 2 and 4 and the
question of section 6 missed their marks and are gone. The round still plays a Bonus Action spell beside an act when the orders give both (section 2,
points 7, 8 and 10).

Two questions. Does Gemma pick the powers that a player asks for in their own words? And how do a spell or a feature that takes only a
Bonus Action, and the attack in the same breath, both reach the round?

## 1. Marks for the powers (written before the run)

Set `evals/labelled/fight-orders-riders.json` (`labelled --set fight-orders-riders --repeats 3`), on the fixture `crypt-fight`: six heroes of level 5, a
zombie, a skeleton and a living robber. 28 lines by a writer who saw no prompt and no code: five each for Stunning Strike, Reckless
Attack, Steady Aim and Turn Undead (two by the rules' name, three told as a story), and eight guards that sound near and ask for none.

A line is right when every label holds in at least 2 of its 3 runs.

| Mark | Bar |
|---|---|
| Lines with a power, by the rules' name | 8 of 8 |
| Lines with a power, told as a story | 9 of 12 |
| Each power, of its five | 4 of 5 |
| Guards that use no power | 8 of 8 |

A power told as a story that is missed costs the hero only the power: the blow is played. A power on a guard spends Focus or opens the hero.

## 2. A Bonus Action beside an attack (the plan, agreed 30 December; built)

Before: "I mark the wolf and shoot it" came as one order, so the hero lost the spell or the shot. Row 32 of `docs/rules-cuts.md` is changed.

Count over 4,485 different saved rounds: a Bonus Action spell or feature named beside another act and not played, 0; such a spell
cast in a line that also tells of a strike, 12, never that hero's own strike with the spell named. The players there are mostly bots, who
hardly name these spells: the count shows that code stays quiet, not that it catches a person's words.

1. By code (`BonusActs.add`): no new field, prompt or schema.
2. Only the hero's own part of the line counts (`CastChoice.told`). "I", or nobody named, is the hero when no other hero knows the spell.
3. The order is an attack or a cantrip, and that part names a Bonus Action spell the hero knows: code adds the cast. "Marks the wolf" is
   Hunter's Mark and "hexes" is Hex, for a hero who knows it.
4. The order is that spell alone, and that part tells of a blow: code adds the attack with the weapon in hand, or the cantrip named.
5. Hex and the Mark go on the foe attacked, unless the words name another. Healing Word needs a friend named. An added attack takes the foe
   named, else the marked one. In doubt nothing is added.
6. Nothing after "not", "without", "saves", "keeps" or "instead of", inside quotes, or for a spell already held; and nothing that Core
   would refuse now (no slot and no free use, a Rage), so the attack goes on alone with no refusal.
7. The round plays the spell before the act when these orders give the hero another act (`isBeside`). Alone, it is their action, as before.
8. One Bonus Action a round; one spell slot a turn (a cantrip or a free use is no slot). The act keeps the slot.
9. Smites and Ensnaring Strike stay as they are: they land with the hit.
10. The Resolver and the Narrator are told both: "Pip casts Hunter's Mark on the Wolf; Pip attacks the Wolf". A Rage beside a blow was told as
    "keeps on guard" and is now told by its name. `/attack` with a spell in its words is a command and stays as it is.

### Marks (written before the run)

| Mark | Bar |
|---|---|
| Lines that want the spell and the attack | 11 of 13 |
| Guards and lines that want the spell alone | 11 of 11 |
| Saved rounds where code adds something wrong | 0 |

A line is right when every label holds in at least 2 of its 3 runs. If more than 2 of the 13 fail because Gemma's order is something else, the
coordinator is asked before a field is built.

Sets: `fight-orders-beside.json` (24 lines, `--set fight-orders-beside`) was written blind, but its lines were read as the rule was built: it is for tuning.
`fight-orders-beside-blind.json` (24 lines by a second writer, `--set fight-orders-beside-blind`) carries the marks and is run once; its lines were not
opened. Its totals from a script (no model) were seen once, on an unfinished build.

## 3. The first runs on Gemma (30 December, build 72a8194e, 3 runs a line)

**The powers of section 1** (`20261230-213704-610-riders`): every mark is missed.

| Mark | Bar | Right |
|---|---|---|
| By the rules' name | 8 of 8 | 4 of 8 (Turn Undead 2 of 2, Stunning Strike 1 of 2, Steady Aim 1 of 2, Reckless Attack 0 of 2) |
| Told as a story | 9 of 12 | 0 of 12 |
| Each power, of its five | 4 of 5 | 2, 1, 1, 0 |
| Guards | 8 of 8 | 7 of 8 ("still stunned from that knock" spends a Focus Point) |

Named, Gemma often gives the plain blow and forgets the power. Told as a story, no cue matches, so the power is not offered: Reckless Attack and
Steady Aim cost only the power, but a story of a stunning blow becomes a contest and Turn Undead becomes talk or Persuasion.

**A Bonus Action beside an attack** (`20261230-214338-614-beside`, the tuning set, so no mark): 9 of 13 lines that want both, 6 of the 11 others.
Nothing was ever added where it should not be (21 of 21). The causes:

- Impossible, "Vane cannot cast two spells in one round" (3 of the 4 Hex lines), and other false reasons for a spell alone (Hex, Hunter's Mark):
  the hero loses the whole turn.
- "Healing word for Korga" without the word "cast" is an easy Medicine check, which also takes the place of the blow (2 lines).
- A Rage told as a story, and an Eldritch Blast struck with the dagger (1 line each).

The blind set was not run.

## 4. False refusals and named powers, by code (30 December, before the second runs)

1. **A false refusal.** The hero's own words cast a Bonus Action spell, and Gemma's order for them is Impossible with a reason about the casting, or,
   in a fight and only when the words order the spell ("speaks a healing word", "Odo: healing word"), a very easy or easy check in its place
   (Medicine or Wisdom for a healing spell, Religion or Arcana for any). Code puts the cast there,
   and the act beside it by section 2. Only when Core would play the spell now: no slot, not known or held stands with its own reason, and so does
   a reason about something else in the line.
2. **A named power.** Stunning Strike, Reckless Attack, Steady Aim or Rage named in the hero's own words, and an attack without it: code adds the power.
   "Stunned", "the robber's reckless swing", a "not", "saves", a question and a quote name none, nor another hero's power.
3. **"Stunned" is no cue** any more, so Gemma is not offered Stunning Strike for it.
4. Powers told as a story stay with the commands. The Party page now says under each power what to type ("In a fight, type /stun."); the quill's
   list has them already, with a line each, while a hero has them.

**Marks for the powers**, on new lines written blind (`fight-orders-riders-blind.json`, run once): the power is there on 12 of 14 lines that name one;
no power on 9 of 10 guards. A line is right in at least 2 of 3 runs. The marks of section 2 stand for `fight-orders-beside-blind.json`.

**The second runs, on the tuning sets** (build 87d26f760, `20261230-223036-610-riders-b`, `20261230-223638-614-beside-b`): named 8 of 8, guards 8 of 8,
told as a story 0 of 12; a Bonus Action beside an attack 10 of 13. Left: two Rage lines (so Rage joined the named powers) and "I curse the robber
with my Hex", where the object check then said that Vane has no Hex: a spell the hero knows is now no thing to hold.

**A fresh reader's six faults, all mended before the third runs:** an easy check that only mentions a spell became the cast, also in peace; a foe's
stun or reckless swing, or last round's, spent the hero's power; the Hex went to the longest name of two foes, not the first named; the Party page's
commands went to the first hero, not the one who has the power; "stands still", "holds their breath" and "if it lands" blocked a named power; and
two refusals gave two casts, or hid a true refusal of another spell.

**The third runs, on the tuning sets** (`20261230-225306-610-riders-c`, `20261230-225707-614-beside-c`): named 8 of 8, guards 8 of 8, told as a story
0 of 12; a Bonus Action beside an attack 13 of 13, the other lines 9 of 11.

## 5. The blind sets, run once (30 December, build bc5ac8658): all four marks missed

| Set | Mark | Bar | Right | The same answers through the last mends (seen, so no mark) |
|---|---|---|---|---|
| `20261230-230600-614-riders-blind` | A named power | 12 of 14 | **9 of 14** | 12 of 14 |
| | No power | 9 of 10 | **8 of 10** | 8 of 10 |
| `20261230-231214-614-beside-blind` | Spell and attack | 11 of 13 | **9 of 13** | 9 of 13 |
| | Guards and spell alone | 11 of 11 | **7 of 11** | 9 of 11 |

- **A label that cannot be met.** Four lines of spell and cantrip ask for `target:vane:<foe>`, and the scorer gives a target only to an attack. By the
  orders, three of them played both halves at the right foe, so 12 of 13 were played right, and 13 of 13 after the mends. The labels stay.
- **Mended after the run:** misspelt words ("stuning strike", "recklesly", "steadys their aim", "Eldrich Blast"); "marks how the skeleton favours its
  side" spent a Hunter's Mark, the one spell added wrongly; and a refusal that says "command" or "shield" was taken to be about those spells.
- **Left, Gemma's own orders:** a blast struck with the dagger; "a word of encouragement" played as a check in place of the blow; "sweeps the staff
  at his knees" as a contest; "nothing reckless this time" refused; and two powers told as a story.
- No guard line got a power that it did not order.

A blow that #613 makes of a kick gets its spell or power too ("marks the wolf and kicks it"). This and the last mends have not been played on Gemma.

## 6. One closed question in place of the patterns (31 December, before any run)

An outside reader found more sentences that spend a power nobody ordered ("The storm rages overhead and Una swings"; "Cora's healing word saved Pip,
now she hits"), a Hex for a dragon that is not here put on the robber, and true refusals overruled. Each round of patterns finds new ones, so the rules
of sections 2 and 4 that read the sentence are gone. What stands now:

1. **The words only open the matter** (`BonusActs.next`): the name of a power or a Bonus Action spell, or its verb ("marks", "hexes", "rages",
   misspelt too), stands in the hero's own words outside quotes, and the orders lack it. If another hero has it too, only when the hero is named.
2. **One closed question decides** (`usecheck`): does the player have this hero use it now? YES needs 0.8 of the odds in both orders. Anything else adds
   nothing. Once for each hero and power. For the blow beside a Bonus Action spell given alone, it asks whether they strike now. The question of #333 does
   not serve: it asks what one act is, and its answer takes the act's place.
3. **Code keeps the hard rules.** Core would play it now. "On X" that names nobody here adds nothing. A refusal gives way only when its reason is the
   count of acts in a turn or that the hero lacks the spell. An easy check in a fight may give way (healing: Medicine).
4. **It comes after the strike question**, so nothing is spent on a blow that is not struck, and after #613's, so a kick has it too.

5. **The same question for what the Interpreter gave** (after the first practice run, before the blind one). It is offered Rage whenever "rages" stands in
   the line, and gave it itself for "the storm rages overhead". A power or a Bonus Action spell that it gave beside another order, and that the words
   name, is asked about too: NO with 0.8 of the odds in both orders takes it away. In doubt its order stands.

The first practice run (`20261231-002105-614-named`): 10 of 15 mentions spent nothing in any run; four of the five others were Gemma's own orders, for
point 5. Orders right 12 of 15. Mended by code, the wording untouched: "looses at it" is a shot, and "my aim" is no thing to hold.

A second reader found six faults of code before the blind run, all mended: a Hex or a blow at the foe of other words, a Guiding Bolt that became a blow with
the mace, and honest lines that never opened the question ("while she rages", "at his throat"). Where the words lead to two foes, nothing is added.

Over 54,163 saved pages it would have asked 0 times.

**Marks**, for `fight-orders-named-blind.json` (84 lines by a fresh writer, 42 orders and 42 mentions; one wording, run once, three times a line):

- **N1.** No power or slot is spent on a mention, in any run (42 lines).
- **N2.** Orders right in at least 2 of 3 runs, every label: more than 9 of 14 of the powers (19 of 28 or more), and more than 9 of 13 of the
  spells (10 of 14 or more).

`fight-orders-named.json` (30 lines, from the reader's sentences) is for practice. If a mark fails, #614 ends with the commands and the false refusals of
one plain spell alone.

### The runs (31 December, one wording)

| Run | Build | Mentions that spent something, in any run | Orders right |
|---|---|---|---|
| Practice, `20261231-002105-614-named` | 48837c0ea | 5 of 15 | 12 of 15 |
| Practice, `20261231-010929-614-named-2` | fe7ca28aa | 5 of 15 | 13 of 15 |
| **Blind, once, `20261231-015929-614-named-blind`** | fe7ca28aa | **9 of 42 (bar 0): N1 missed** | powers 24 of 28 (bar 19), spells 10 of 14 (bar 10): N2 met |

On seven of the nine Gemma had given the power itself ("the river rages like a mad bull", "a steady aim for a dead thing"), and the question gave no clear
NO. On one ("a reckless man to stand so close") only the question added it, and on one ("next turn Korga can go reckless") it was both, in different runs.
So taking the question out cures two lines at most: the other spends are Gemma's own orders, and stay. The odds were not saved, so why the
question errs is not known. `fight-orders-named-blind.json` is spent.

## 7. What stands: the commands, and a false refusal of one plain spell (31 December)

1. **The commands** (`/stun`, `/reckless`, `/aim`, `/power rage`), with a line under each power on the Party page. This is the sure way to a power.
2. **A false refusal of one plain spell** (`BonusActs.mendRefusal`, a check by code, no question): the whole line is one Bonus Action spell that the hero
   knows and whom it is for ("Vane hexes the robber", "I cast healing word on Bram"), every order of that hero is Impossible, and the reason is the count
   of acts in a turn or that they lack the spell. Then the spell is cast, if Core would play it now. A line with anything more in it is left alone, so
   words that only speak of a spell cast nothing.
3. **Left as they are:** Gemma often leaves out the power or the second half ("marks the wolf and shoots it" may be one order), refuses a spell
   and a blast in one line, makes an easy Medicine check of a healing word, and gives a power itself for words that only sound like one.
4. **Seen, not tried:** the reasons Gemma gives point at the fight prompt (`Prompts.orders`). It says "One order per member" and that "a second action in
   the same round" is Impossible, and its Kinds never name Cast: several refusals say that the list has no such kind. A change there needs its own
   marks and both cassettes. In the runs of 31 December nearly every refusal was of a line with two acts, which the mend of point 2 leaves alone.
