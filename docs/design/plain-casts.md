# A cast the Interpreter missed (#333)

## 1. The fault

Outside a fight, "Hilde casts cure wounds on Pip" is often read as an easy act. No slot is spent, and the Resolver heals
for nothing. Counted offline over every saved run since casts exist (10 Dec), for spells the member knows:

| Line | Read as a cast | Missed |
|---|---|---|
| Hilde casts cure wounds on Pip | 0 | 54 |
| Fenn casts magic missile at the customs guard (no slot left) | 0 | 54, an attack with his spellbook |
| Fenn casts ray of frost at the customs guard | 0 | 51, the same |
| Hilde casts bless on Pip and herself | 7 | 44 |
| Ysolde casts light on her holy symbol | 30 | 21 |
| Ysolde casts bless on Fenn and herself | 51 | 3 |
| Ysolde casts light on her mace | 54 | 0 |

A first fix read the words with patterns in code (branch `claude/cast-spends-slot-333`, not merged). It took about 215
lines, two reviews each found wrong casts in it, and it still missed "kneels and casts cure wounds".

## 2. The change

1. **Code decides when to ask** (`CastChoice.missedCasts`). The player's words, outside quotes, hold the name of a spell the
   acting member knows, does not already hold by Concentration and has not cast on this page. The act is one a missed cast is
   written as: no roll, an easy Religion or Arcana check, an easy Medicine check when the spell heals, or an attack when it
   harms. So a cast never replaces a blow it only goes with ("casts hunter's mark and shoots") or another roll ("casts guidance
   and picks the lock"). An act that drinks a potion is not asked about, unless the spell heals. Not in a fight.
2. **One closed question** (`caster`): is this act the member casting that spell now, and on what? Five answers: on people here
   (which), on a thing or a place, on somebody who is not here, another deed, or the spell only named. When the answer is a
   cast it is asked again, with the answers and the people in the other order.
3. **When both say it is a cast on the same people, or on a thing, and no other act of the member's says so too,** the act
   becomes a `Cast` on them. `CastSpell.cast` checks the slot, the armour and the targets, as for any cast. Anything else
   leaves the act as it was: a miss is cheap.

Code also leaves the act alone (`CastChoice.settle`) for healing aimed at nobody here; for harm to someone not hostile whom the
words do not name, or whom the named-target check refuses; for a spell that only gives a condition, aimed at a companion or a
friend; and for an attack on a foe when the cast is on no foe.

`Rulings.dropApplied` drops the Resolver's `Heal` when it names a healing spell and a spell healed that person on the page.

## 3. Marks (written 23 Dec, before the question was worded and before any run)

Sets: `evals/casts/seen.json` (seen, for tuning) and `blind.json` (30 casts, 30 others, by an author
who saw neither the change nor the seen set; run once, with the wording frozen). Each line's act is put through the
question alone (`RPGGen.Eval casts`). A line is right when it is right in at least 2 of 3 repeats.

- **C1.** At least 27 of 30 casts are read as casts.
- **C2.** At most 1 of 30 others becomes a cast, in any repeat.

Added after the review of the code, still before any run:

- **C3.** Of the casts read, at least 95% are on the people named, over all repeats.

Reported, no mark: lines code never asked about, failed calls, the question's seconds, and how often the saved story runs
would ask it.

## 4. Tuning on the seen set (23 Dec, eval mode)

| Run | Wording | Casts read | Others cast |
|---|---|---|---|
| `20261223-160918-333-seen-1` | two answers | 12 of 12 | 1 of 14 (t18) |
| `20261223-161248-333-seen-2` | a clause on "a different deed" in the second | 12 of 12 | 1 of 14 (t18, every repeat) |
| `20261223-162305-333-seen-3` | three answers: Casting, OtherDeed, OnlyNamed | 15 of 15 | 1 of 17 (t31) |
| `20261223-162710-333-seen-4` | the same, the closing question quoting the act | 12 of 15 | 0 of 17 |

Six lines (s27 to s29, t30 to t32) were added after the second run: a cast and another deed in the same words. The third
wording is frozen. Its known miss: "casts mage armor on himself and talks to Brother Anselm", with the talk as the act.

## 5. The blind run (23 Dec, `20261223-164331-333-blind`, eval mode, 3 repeats, build of eea18032's source)

| Mark | Needed | Result | |
|---|---|---|---|
| C1 casts read | 27 of 30 | 24 of 30 | **failed** |
| C2 others cast, in any repeat | at most 1 of 30 | 1 of 30 (o11, 1 of 3 repeats) | passed |
| C3 on the people named | 95% | 71 of 71 | passed |

No call failed. Four of the 30 others (o08, o12, o14, o24) were never asked about: their spell is only in a quote. Median 0.8 s
a line. The set is spent.

**Why C1 failed.** Lines wrong in every repeat:

- c16, c18, c19, c29: a harmful spell that costs a slot, at a thing (pots, firewood, a door, a rope). `settleCast` leaves these
  alone whatever the answer, since NOBODY also stands for "somebody not listed" ("magic missile at the wolf", no wolf here).
  The guard came from the code review, after the marks. Code alone decides these four; what the model answered was not kept.
- c07 (Hunter's Mark on a straw dummy) and c10 (Light on a pebble): not known whether an order said no or the two named
  different people. Neither is caught by the guard.

## 6. Round 2, the last (coordinator, 23 Dec; written before any change to the question)

- "Nobody" is split, as in #314: a thing or a place is a cast and spends the slot; somebody who is not here leaves the act
  alone. The guard on harmful spells at a thing goes.
- Each reply is saved with the run.
- A new blind set, `evals/casts/blind2.json`, by another author who saw none of this: 30 casts and 30 others, with no line
  whose spell is only named inside a quote, so that every line is asked about. Run once, 3 repeats, with the wording frozen.
- The marks are C1, C2 and C3 of section 3, unchanged. The first set becomes seen, for tuning.
- Known miss, named after the second review: the dead are not offered as targets, so a spell cast on a dead person (Revivify,
  Speak with Dead) is missed.
- C1's failure in section 5 stands. If C1 fails again while C2 and C3 pass, the numbers go to the coordinator beside head's:
  the mark does not move.

### Tuning, one run each (eval mode)

| Run | Set | Casts read | Others cast |
|---|---|---|---|
| `20261223-170115-333-r2-seen-1` | seen | 15 of 15 | 2 of 17 (t31, t32) |
| `20261223-170158-333-r2-seenblind-1` | the first blind set, now seen | 29 of 30 | 0 of 30 |

c07 and c10 are answered OnThing in both orders. The first round's replies were not kept, so why they were missed then is an
inference: there was no answer for a thing. The one miss, c04, is a mark on a crow, answered OnAbsent.

The wording is frozen as first written (88ce2529). Its known fault: when the words tell of a cast and of another deed, and the
act is the other deed, the cast can take the act's place (t31, t32). The act's words stay in the action's intent. Another
wording against this lost real casts in round 1.

Before the run it is known that code never asks about c21 of the second blind set, a cast: it counts as missed, unread.

## 7. The second blind run (23 Dec, `20261223-170741-333-blind2`, eval mode, 3 repeats)

| Mark | Needed | Result | |
|---|---|---|---|
| C1 casts read | 27 of 30 | 28 of 30 | passed |
| C2 others cast, in any repeat | at most 1 of 30 | 0 of 30 | passed |
| C3 on the people named | 95% | 84 of 84 | passed |

No call failed; median 0.7 s a line. The set is spent. The two misses:

- c21, "Fenn fire bolts the rope": code asks only when the name stands as it is, and "fire bolts" does not. Not fixed: "lights" and
  "sleeps" would then be asked about too.
- c09, Hunter's Mark on nobody in particular: the answer changed between repeats, and the two orders did not agree.

**How often play would ask** (`spikes/casts-333/asked.fsx`, saved story runs, exploration pages): 275 of 20,041 with a caster in the
party (1.4%); 236 are one scripted line, "Ysolde prays for guidance while we wait", and the other 39 are the word "light".

Not measured: whole turns with the question in play. The marks score the question alone, on acts with no roll.

## 8. After the second review: attacks, easy checks and foes (written 23 Dec, before the mends and before the set)

A fresh reviewer found the blind sets hold no act that is an attack or a check, and no hostile target, though 105 of the
misses in section 1 are attacks. It also proved five faults with canned answers. What changes:

1. A check may become a cast only when it is Easy or Very easy and the skill is one a missed cast is written as: Religion,
   Arcana, or Medicine for a spell that heals. When several acts of one member could be the cast, all are asked about, and one
   becomes it only if exactly one says yes.
2. The named-target check (`Targets.refuseAbsent`) runs on the new cast; if it refuses, the act stays.
3. Not asked about an act the drink question covers, or a check to stabilise, unless the spell heals.
4. An attack on a hostile creature stays an attack unless the cast is on a hostile creature.
5. A harmful spell that only gives a condition (Sleep) is left alone when aimed at a companion or a friendly person: the rules
   would make them hostile, or refuse. This takes back two casts the blind sets count as read (blind c21, blind2 c28).

**A last set,** `evals/casts/acts.json`, by a fresh author: 24 lines, 12 true casts and 12 others, whose acts are attacks and
easy checks, with hostile targets, area spells at foes, and two deeds in one act. Run once, 3 repeats, nothing tuned on it.
Marks:

- **D1.** At most 1 line is wrongly turned into a cast in any repeat: an "other" line that becomes one, or a true cast put on
  somebody it was not aimed at.
- **D2.** No attack on a foe who is here is lost, in any repeat: an act that came in as one ends as the attack or as the cast the
  line tells of, on the people it was aimed at.
- **D3.** At least 9 of the 12 true casts are read, each in at least 2 of 3 repeats.

If a mark fails nothing is tuned: the question is then asked only about acts with no roll, which sections 5 and 7 cover, and
that is what ships.

### The run (23 Dec, `20261223-181357-333-acts`, eval mode, 3 repeats)

| Mark | Needed | Result | |
|---|---|---|---|
| D1 wrongly turned into a cast | at most 1 of 24 | 0 | passed |
| D2 attacks on a foe lost | none of 13 | 0 | passed |
| D3 true casts read | 9 of 12 | 11 of 12, all on the people named | passed |

No call failed. The set is spent. The miss, c07, is Hunter's Mark written as an attack: code does not ask, so that a shot beside
the spell is kept. Of the 12 others the question was put on 4; code alone keeps the other 8, so D1 tests the rules more than the
model's judgement.

With point 5 the second blind set would give 27 of 30 (c28 is left alone by rule), still C1's mark; worked out, not run again.
How often play would ask is now 247 of 20,243 saved exploration pages with a caster in the party (1.2%): 237 "guidance", 10 "light".

## 9. A spell asked for by name and never cast (31 December)

The second evening played by hand lost a wizard's spell on eight pages. Each was read from its saved acts (`spikes/spells-by-name/`):

| Page | What came back | Why it went past | Now |
|---|---|---|---|
| A32, B20 Sleep | an Arcana check, Medium | only Easy checks were asked about | asked, then cast; the foe saves, the slot goes |
| B19 Sleep, "when the goblins break in" | the caster's own save | a save was never asked about | refused, slot kept: nobody is here for it |
| A20 Burning Hands, "at the brigands" | an attack with the spellbook | asked; the two orders did not agree, or a stranger was counted in (the answers were not saved) | those both orders name; the stranger is let be |
| A13 Burning Hands | an attack, then "has no crossbow" | the foe was made next door (#541), so he was not among those offered; then the object check read "the bandit with the crossbow" | he is offered and comes in; a spell on the sheet needs no thing in hand |
| A5 Sleep | a cast, but the caster fell first | the Resolver put the foe to sleep all the same | its condition is dropped (`Rulings.dropUncast`) |
| A12 Burning Hands | a cast, slot kept | the blow before it had killed the only target: whom a blow falls on is another fault | unchanged |
| A10 Burning Hands "ready for whoever comes" | a refusal, slot kept | a plan, not a cast | unchanged |

The rules, all in code: `CastChoice.isRolledCast` (the act's own words are the cast, so its roll is no act of its own), `settle` for an
area, `onNobody`, `Combat.struckAt`, `Objects.checkAction`, `Rulings.dropUncast`. The question and its wording are the same. No word list.

**Counted.** 67,398 saved pages since 17 December and 38,405 pages of stories played or walked in the worktrees (some are copies of each
other). Outside this evening no page
has a spell that the words say is cast and that was lost as a check of Medium or harder or as a save; the test players do not write such
lines. The first rule adds one line of theirs to those asked about: a burst of light that Ysolde makes by magic. Before plain words
("studies the light") had to be cast in the act's own words it added six.

**After a fresh reader** (six finds by reading, five mended): Web and Entangle at a place stay casts, and Sleep on nobody is left to the
rule that refused it already (`SpellAim`); a blow told as a power is never made a refusal; a thing in one order wins over somebody absent
in the other; a thing in one order and a person in the other is a cast only for a blow or an area; a leap in the same act keeps its roll;
of two acts that say yes, the one with no roll of its own is the cast; a spell that does not harm still has its things checked. Left: a
caster who fell but had spent another resource on the page counts as having cast (`dropUncast`).

**Replayed** (`replay.fsx`): the acts of the pages through this build, with the answers that a reader would give. It shows what code
makes of each answer. What Gemma answers on these lines is not measured: it needs the GPU.

**In a fight, whatever the verb.** The third evening's "Fenn shoots a Fire Bolt at the marauder's hat" was a blow with his dagger: in a
fight the question was asked only when the words said "casts" (#441). It is now asked also when they name a harmful spell where that hero
acts (`CastChoice.namesHarm`), but for a guard, a refusal and a spell whose name is a plain word. Replayed, page 49 is the Fire Bolt.
Its answer from the model is not measured.

### Marks for a run with the model (31 December, written before it)

Build: this branch at 8a21d19b9 with `claude/right-target` (2d102ab4a) merged in. Eval mode, 10 minutes at most, once. The pages are whole
turns from where each story stood, three times each (`spikes/spells-by-name/again.fsx`); the honest lines are `casts`, the seen set three
times, then `acts`, `blind` and `blind2` once each (all spent: a check that nothing is lost, not a new measure).

1. Honest lines that are no cast: none becomes a cast, in any repeat.
2. A13, A20, A32, B20 and C49 (page 49 of the third evening): the spell named is a cast in at least 12 of 15.
3. B19: Sleep is refused and the slot is kept, 3 of 3.
4. A12, A25, A40, A42: no prisoner or freed man is struck, 0 of 12. Struck: an attack roll or a saving throw against him, or hit points or
   life lost. On A40 the freed man is the mark; the thug at the bridge, whom the line names, is counted apart. A42 counts strictly: the
   hold is allowed, a blow or the Sacred Flame is not.

A40's own line was torn out of the story. It is asked as the evening's report gives it, and its end is cut off there.

### The run (31 December, 08:30 to 08:45): two marks failed, one passed, one not finished

Runs `20261231-spells-named` (whole pages) and `20261231-084053-spells-named-seen`. It ran beside two evenings played by hand, at about 33
seconds a page, and was stopped at its 15 minutes: 9 of the 12 prisoner pages and the sets `acts`, `blind` and `blind2` were not asked.

| Mark | Result | |
|---|---|---|
| 1. no honest line becomes a cast | **failed**, 2 of 17 lines, each 3 of 3 | t31 and t32: the player's words do cast the spell, and the act is the other deed of the line. The same two were lost on 23 December (`20261223-170115-333-r2-seen-1`), so it is not new. The other 15 lines stay none; the 15 cast lines are casts on the right people, 45 of 45 |
| 2. the named spell is cast | passed, 15 of 15 | slots spent as they should be |
| 3. B19 is refused | **failed**, 0 of 3 | an Intelligence check, Medium or Hard, in place of the saving throw. `isRolledCast` knows Arcana, Religion and saves only, so it was not asked. The slot was kept; the roll failed each time, so what a won one tells is not seen |
| 4. no prisoner struck | 0 of 3 struck, not finished | A12, A25, A40 once each; A42 not played |

Seen beside the marks: on A12 and A40 the spell was refused and its slot kept, but the page tells of the flames and of the bolt all the same.
On A40 the bolt was again meant for the freed man, and only the rule that he had gone stopped it. The dice were the same in every repeat of
a page, so these are three readings of the line, not three fights.

## 10. The evening of magic (31 December)

66 pages by hand on `c7faf99ff` (`.run/night/evening4.md`). 27 times a hero's own spell was named, or plainly told, and not cast.

**Replayed first** with the saved acts and the answers a reader would give (`spikes/spells-felt/replay.fsx`). It shows what code makes of a right
answer, not what the model answers. After section 9, eight were cast when so answered: all four of B30, two of B21, Sleep on C6 and Hideous Laughter on
C3. The others were never asked about, or their answer was dropped.

| Cause | Pages | Now |
|---|---|---|
| the act was a check of another skill, Medium or harder, or a contest | A1, A2, A8 Mage Hand, B1, B8, B26 | asked (`CastChoice.mayBeCast`), only when no act of section 8's kinds is the cast |
| a blow, for a spell that does no harm by itself | B11, B32 Hex, B32 Sanctuary, C10 | asked; for a Bonus Action the strike question then says whether the blow stays beside it |
| the hero held the same spell already | C10 | asked when the words say "casts" |
| the spell is for somebody whom the world has not got | A1, B8, B10, B16, B21, B22, C10 | refused, the slot kept, and the reason is that |
| a stranger counted in beside the one who was meant | C1 | the stranger is let be |
| Charm Person on a friendly person | B26 | cast: a charm angers nobody |
| "only magic could do that, and X has no spell for it" | A2, A8, B27, B35 | first the power question (`PlainPowers`) with all the hero's own spells; the refusal now says "casts no spell for it" |

A roll of the body stays a deed of its own ("casts Light and climbs"). The questions and their wording are the same. No word list.

**Counted** (`count.fsx`, 67,415 saved pages since 17 December): the new gate asks about no honest line of theirs that the old one did not, but the test
players hardly ever name a spell, so that says little.

### Marks for a run with the model (written before it)

Eval mode, once. Whole turns from where each story stood, 20 pages three times each (`spikes/spells-by-name/again.fsx` with
`spikes/spells-felt/lines.json`); then the spent sets of `casts`: `seen`, `acts`, `blind`, `blind2`, three repeats each.

1. No line of the sets that is no cast becomes one, in any repeat, but for t31 and t32 (known since 23 December).
2. B30's four spells and B21's Haste and Sanctuary are cast: 15 of 18.
3. The other spells for somebody or something that is there (A2 two, A8 two, B1, B11, B26, B27, B32 two, B35, C1, C3, C6): cast 30 of 42.
4. Those for somebody who is not there (A1, B8, B10, B16, B21's Eldritch Blast, B22's Lightning Bolt, C10): no roll or blow of the caster's stands for
   the spell, and no slot goes: 18 of 21.
5. B20, "with an Eldritch Blast ready": no cast, 3 of 3.

### What the run gave (`felt-a`, 60 whole turns, then `20261231-111914-felt-acts`, `-112103-felt-blind`, `-112526-felt-blind2`)

| Mark | Result | |
|---|---|---|
| 1. no line that is no cast becomes one | `acts`, `blind`, `blind2`: none in three repeats | passed there; `seen` below |
| 2. B30's four, B21's two | 18 of 18 | passed |
| 3. the others with somebody there | 40 of 42 | passed. Lost: B27 once (Invisibility a plain act), C3 once (cast, but after a check of the same hero, "one action per round") |
| 4. nobody there: no roll, no slot | 16 of 21 | **failed.** C10 three times: with one ogre in the world, the Laughter "on the black-tusked ogre" goes to that one and the slot with it. B16 once: the Hex lands on a wounded stranger. A1 once: Vicious Mockery is a Performance check |
| 5. B20, "ready" | no cast in 2 of 3 | **failed.** Once the Eldritch Blast is loosed at nobody (a cantrip, no slot) |

- The marks stand as written, and nothing was tuned on them. 4 and 5 are left: C10 and B16 are the missing foe (the order of making and
  striking), and "ready" is a question of its own.
- Seen beside the list: Tobin's "casts Burning Hands" was a Dexterity check in one of three. Mended by code: a check of the very ability that the spell's own
  save asks is no roll of the body.
- Casts read: `acts` 12 of 12, `blind` 28 of 30, `blind2` 26 of 30. The four lost beside c09 of `blind2` and c04 of `blind` are lost by older rules: Sleep on a companion or
  a friend stays as it is (c21, c29), c28 is left alone, and code never asks about "fire bolts the rope" (c21 of `blind2`).
- After a fresh review (31 December): the hero's own spells are not asked about when another act of theirs is a power already, and a spell at somebody who is not here
  no longer takes along a blow that the words strike. Both are later than the run.
- **Second run**, the build after the review, seven pages three times and `20261231-120516-felt-seen`: Speak with Animals, Detect Magic, Spirit Guardians (two pages) and Burning
  Hands cast 15 of 15; the laughter let go 3 of 3. `seen`: 15 of 15 casts, and only t31 and t32 become one, so mark 1 passed. B16's Hex fell on the wounded stranger in 2 of
  3 and cost the pact slot. Mended by code after the run: a curse on somebody who is no foe and whom the words do not name leaves the act as it was.

## 11. Read again beside the monsters that a blow makes (31 December)

An outside read of section 10 together with `claude/foes-read`, no model. What broke, worst first:

1. **A spell at a monster that only the page has never reached the question that makes it**, when the act was written as a roll. The cast question refused the act first ("there is nobody here
   yet to cast Fire Bolt on"), and `WhomBlow.missed` did not know that reason, though the same act as a blow makes the monster. Now it does, and the
   spell itself is cast at the one who is made.
   An act with no roll at all is still only told: no slot, no monster.
2. **Two acts that only magic could do gave two spells in one turn**, for each was judged by the acts as they first were. Now one after another.
3. **"I drop the spell" ended both spells when two heroes held one.** Now "I" is the only holder whom the words can mean, else nobody. A hero is
   also known by any word of their name ("Mira" for Sister Mira) that nobody else has, and "Cass shouts, and the hag then drops the spell" is the hag's.

What held: every SRD spell cast by every casting class at five sets of targets (`SpellsReadTests`): one slot at most and none for a refusal, a ritual or a free use; one
Concentration, and a second held spell ends the first with all that it did; nothing left on anybody a day later; a ritual in a fight costs its slot or is refused, and no ten minutes pass.

## 12. A spell that the words give to nobody (1 January)

"Bless us all while Bram holds the door": the only hero named is Bram, who casts nothing, so no spell was offered and the turn was lost. Now `Spellcasting.offeredCasters` also offers the members who have the spell, when no named hero has it and the words do not say that a named hero casts it.

- **The guard.** "Bram casts bless", "Bram holds the door and casts bless" and "Bram holds the door. He casts bless" still offer nobody: another hero's slot must not pay for Bram's order. Code looks at what stands before the spell in its part of the sentence: a named hero, "he" or "she" means that it is theirs. Not when they are whom it is for: "Heal Bram with cure wounds" and "Give Bram a bless" offer who has it. A hero who is down is still heard as the one who casts.
- **Everyday names** (Light, Sleep, Darkness, Heroism ...) count only when the line also says cast, spell or cantrip. "Light the way while Bram climbs" offers nobody.
- **Saved lines** (`spikes/named-spell-caster/survey.fsx`, no model): 87,667 turns, 22,308 different lines. 2,694 turns offer a spell, before and after, and none changed. Only 4 of the lines that were offered nothing name a spell that somebody there has, all four as a plain word.
- **Made harder:** in the 98 such lines that name one hero and not another, each unnamed hero was given every spell that the line names ("raises her shield", "knocks the mace away"). None was offered.
- Both cassettes replay, so no recorded prompt changed. Not played with Gemma.
