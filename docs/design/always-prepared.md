# Always-prepared spells (#404)

**Built (24 Dec, after #441).** What code does now is in "The lists", "A hero already in play" and "The build after #441", at the end. The first build failed both rounds of its model run and was not merged (`claude/always-prepared-404`, `c29534f8`); those rounds are kept below as they were. Their line sets, `cases.json` and `cases2.json`, are spent.

SRD 5.2.1, "Always-Prepared Spells" (`.run/srd/srd.txt`, line 9831, not committed): a spell that you always have prepared "doesn't count against the number of spells on that list". Code counted these spells inside the number.

## The lists

Every "always have ... prepared" in the SRD text was read. The classes in the game have four that count here:

| Class | From level | Spell | Feature | Line |
|---|---|---|---|---|
| Druid | 1 | Speak with Animals | Druidic | 4137 |
| Paladin | 2 | Divine Smite | Paladin's Smite | 5244 |
| Paladin | 5 | Find Steed | Faithful Steed | 5293 |
| Ranger | 1 | Hunter's Mark | Favored Enemy | 5564 |

Left out: the subclass lists (Life, Land, Devotion, Draconic, Fiend), because no subclass is played; a species' or a feat's spells; Contact Other Plane, Magical Discoveries and the level 18 and 20 features, because no spell above level 3 is in code or the feature is a choice. Find Steed goes past the ticket. Only the spell is given: its free cast is still cut, like the other features above level 3.

They are in `Spells.alwaysPrepared` and no longer in `Spells.picks`, so `Spellcasting.prepared` adds them on top of the table's number.

| Class and level | Gains against before |
|---|---|
| Ranger 1, 2, 3 | Entangle; Ensnaring Strike; Goodberry (one more at each level) |
| Paladin 1 | nothing |
| Paladin 2, 3 | Shield of Faith a level sooner; Heroism |
| Druid 1 | Speak with Animals |

## A hero already in play

A saved story keeps the spells its events wrote, so it loads as before. The hero gets the missing spells at the end of their next Long Rest, or with their next level, whichever comes first (`Spellcasting.prepareAnew`, `levelUp`). It is one `SpellsSet` event on that page. The Long Rest is when the SRD lets a paladin or a ranger prepare another spell. Nothing is taken away, a hero who lacks nothing gets no event, and tearing the page out takes the spells back. A caster from before spells were in the game (#24) has no slots either, so a rest gives them nothing: their next level gives both.

## What the model sees

- The spell note and the spell ids in the Interpreter's schema are the only places. They are sent only when the player's words ask for magic or name a spell that a hero knows (`Spellcasting.offeredCasters`).
- No cassette changes: neither party has a caster with these spells, and both replay.
- `spikes/always-prepared-404/requests.fsx` made the Interpreter's request for the 1,075 lines of the labelled and exploit sets that have a fixture and an input, with the head build and with this one. **Six differ:** four in `interpreter-adversarial`, one in `fight-orders-adversarial` and one in the exploits' `scripted`. The full sets need no new baseline.
- The real risk is new: "entangle", "heroism" and "speak with animals" are ordinary words. Once a hero knows the spell, the word alone makes the Interpreter offer it, and a wrong cast costs a slot. No frozen line tests that.

## The run and its marks (written 24 Dec, before any run)

`spikes/always-prepared-404/cases.json`: 24 lines through the Interpreter as play runs it, side questions too. Six are the changed lines, six cast a newly known spell, four cast a spell the hero had before, and eight use a spell's name as an ordinary word. The lines were written by the author of the change, so this is a check and not a blind gate.

Head and new side by side in eval mode, two runs each of 3 repeats, so 6 answers a line for each build.

- **P1, the new spells are cast:** at least 32 of the 36 answers are right, and each of the six lines in at least 4 of 6.
- **P2, the ordinary words cast nothing:** at most 1 of the 48 answers holds a cast.
- **P3, nothing else is lost:** of the ten changed and kept lines, none that is right at head in at least 4 of 6 is right with the new build in fewer than 4, and the total is at most 2 answers below head's.
- **P4:** no errors.

If P2 fails, the word alone stops offering these spells (it would also need "cast", "spell" or "cantrip"), and that is run again on fresh lines. If another mark fails, nothing is tuned on these lines: the misses go to the coordinator.

## Result (24 Dec): the run fails P1, P2 and P3

Runs `20261224-080359-404-head-a`, `20261224-080603-404-head-b`, `20261224-080811-404-new-a` and `20261224-081109-404-new-b`; 144 answers for each build.

| Mark | Needed | Got | |
|---|---|---|---|
| P1 new spells cast | 32 of 36, each line 4 of 6 | 17 of 36 (head 0); three of the six lines | fails |
| P2 ordinary words cast nothing | at most 1 of 48 | 5 (head 0) | fails |
| P3 nothing else lost | no line lost; total at most 2 below head | no line lost; 48 against 51 of 60 | fails by one answer |
| P4 no errors | 0 | 0 | passes |

- **P1.** Right: Entangle with an attack in a fight 6 of 6, Heroism 6, "casts entangle on the goblin lookout" 4. "Uses Entangle" is right 1 time in 6: the other 5 are refused with "only magic could do that, and Pip has no spell for it", which is false. The no-magic question is skipped only for "casts" and a spell's name (`Spellcasting.namesACast`). The two Speak with Animals lines are never a cast: six Animal Handling checks and six acts with no roll.
- **The fault is older than this change.** At head "casts bless on Pip and herself" is a cast 3 times in 6, and "casts shield of faith on herself" in a fight is refused 6 times in 6, though the hero knows both. The question about a missed cast (#333) is not asked about a Nature or an Animal Handling check, nor in a fight. The six acts with no roll look like the same gap: their reason ("ordinary, no roll needed (p 0.83)") is the one the roll question writes over a check, and it is asked after the cast question.
- **P2.** All five are one line: "Pip wishes he could speak with animals, like the heroes in the songs". The lines with "entangle" and "heroism" cast nothing in 42 answers.
- **P3.** Bless fell from 3 to 1 of 6 and Cure Wounds from 6 to 5. Whether that is noise is not known: two runs of each build are too few to say.

Nothing was tuned on these lines.

## Round 2, the last (coordinator, 24 Dec; the marks written before any run)

What changed:

1. **The missed-cast question is also asked about a Nature or an Animal Handling check** (up to Medium), when the words name a spell that the hero knows and can pay for now (`CastChoice.canBeCast`).
2. **No no-magic question when the words name a spell that the hero knows** (`Mundane.asked`), so "Pip has no spell for it" is not said of one he has.
3. **"Entangle", "heroism" and "speak with animals" alone offer no cast** (`Spellcasting.everydayNames`). It takes "cast", "spell" or "cantrip" too, or the missed-cast question. That question is not asked in a fight, so "uses Entangle on the wolf" there is still not a cast.
4. **A told spell on the caster alone** (range Self: Speak with Animals, Goodberry) is a cast whoever the act speaks to. The answer "on somebody who is not here" is what a crow gets, since it has no sheet, and it left the act alone.

Against v2 `23282352`, the same six of now 1,396 saved requests differ. Both cassettes replay.

`cases2.json` has 36 lines, written before the mend was coded, by the author of the change. Its groups: 9 cast a new spell, 12 cast a spell known before, 3 cast a spell the hero does not know, 12 use a name as an ordinary word. Two runs of 3 repeats for each build, side by side: 6 answers a line. The head build is v2 `23282352`.

- **Q1, the new spells are cast:** at least 48 of 54 answers (the share P1 had), each line at least 4 of 6, and no refusal that says the hero has no spell for one they know.
- **Q2, the ordinary words cast nothing:** at most 1 of 72.
- **Q3, nothing else is lost:** of the 15 known and refused lines, none that head has right in at least 4 of 6 falls below 4, and the total is at most 3 of 90 below head's.
- **Q4:** no errors.
- **Q5, the `casts` seen set** (3 repeats, once a build): at most one line fewer right than head.
- **Reported, no mark:** right answers on the 12 known-spell lines at head and new, in a fight and outside. A cast read as a Charisma or a Wisdom check ("casting bless") is a known miss that this round does not mend.

If a mark fails, #404 stops here: no third round on this design.

### Result of round 2 (24 Dec): Q1 fails, so #404 stops

Runs `20261224-105438-404-r2-head-a`, `20261224-105909-404-r2-head-b`, `20261224-110317-404-r2-new-a` and `20261224-110728-404-r2-new-b`; 216 answers for each build.

| Mark | Needed | Got | |
|---|---|---|---|
| Q1 new spells cast | 48 of 54, each line 4 of 6, no false "has no spell" | 42 of 54 (head 6); two of nine lines under 4; 6 false refusals | fails |
| Q2 ordinary words cast nothing | at most 1 of 72 | 0 (head 0) | passes |
| Q3 nothing else lost | no line lost; total at most 3 of 90 below head | no line lost; 54 against 57 | passes, at the limit |
| Q4 no errors | 0 | 0 | passes |
| Q5 `casts` seen set | at most one line below head | not run: the job named a set that does not exist, and Q1 had already decided | not asked |

- **Q1.** Five lines are right 6 of 6 and two Heroism lines 5 of 6 (one of the five, Ensnaring Strike, is right at head too). "Pip uses his Entangle spell on the goblin" is 0 of 6: the Interpreter itself answers "Pip has no Entangle", though the spell is offered. The no-magic question is not the cause this time, so round 2's second change cannot reach it. "Casts goodberry and shares the berries out" is 2 of 6: a Wisdom or a Survival check, or no roll.
- **Q3.** All three lost answers are "casts healing word on Garrick", 3 of 6 at head and 0 at new ("ordinary, no roll needed"). Head was under 4, so the line is not counted as lost. Six answers cannot say whether this is noise.

**Known spells, head and new (no mark).** Right answers of 6:

| Line | Head | New |
|---|---|---|
| Outside a fight: Mage Armor, Bless (three lines), Cure Wounds on Hilde, Guiding Bolt | 6 each | 6 each |
| Outside: Healing Word on a companion | 3 | 0 |
| Outside: Light on her staff ("does not have a staff") | 0 | 0 |
| Outside: Mage Hand to lift a candle ("no roll needed") | 0 | 0 |
| Outside: Cure Wounds on a miner who is dead | 0 | 0 |
| In a fight: Sacred Flame (read as an attack with a holy symbol or a lute) | 0 | 0 |
| In a fight: Bless on three | 0 | 0 |
| **Outside / in a fight** | **39 of 60 / 0 of 12** | **36 of 60 / 0 of 12** |

The dead miner is a fault of the set: that refusal is fair, so its label is wrong. Without that line it is 39 and 36 of 54 outside. The weakness is at head, and is separate from always-prepared spells. Two lines in a fight are few, but none of their 24 answers was right.

## #409

Ask the DM's answer about a spell is written by code and sent to the player; no model reads it, and it is not stored. So the Revivify line needs no run.

## The build after #441 (24 Dec): the rule, and few changes to reading

#441 mended the reading that failed Q1 for most lines, so the rule is taken up again. Of round 2's four changes to reading, only what these spells need is kept. **No model was run on this build.**

| Round 2's change | Now |
|---|---|
| "Entangle", "heroism" and "speak with animals" alone offer no cast | kept (`Spellcasting.everydayNames`) |
| The missed-cast question also about a Nature or Animal Handling check, up to Medium | kept for those three names only; #441 covers "casts <spell>" with any easy check |
| No no-magic question when the words name a spell the hero knows | kept for those three names, and only for an act that the cast question takes: "in a burst of heroism she leaps the gorge" is still asked about. For every known spell it would have dropped a check against cheating whenever a wizard who knows Sleep "sleeps until dawn" |
| A told spell of range Self is a cast whoever the act speaks to | kept, for all 26 such spells: the answer "on somebody who is not here" is now a cast and spends a slot, and any people named are no targets |

**What the change can reach, counted with no model** (`spikes/always-prepared-404/`):

- `requests.fsx`: 7 of 1,933 requests of the labelled and exploit sets differ, each by one spell id (Entangle for Pip six times, Heroism for Tamsin once, in the spent `unclear-blind2`).
- `flips.fsx`: the three later changes can act on none of those lines, nor on #441's 60, whatever act the Interpreter writes.
- **Size:** a spell adds its id to the caster's line, and to the schema's list, only on a turn that offers spells. That is 19 to 21 characters a spell for Entangle and Heroism, prompt and schema together: about 5 to 8 tokens, estimated from the length, half of them in the prompt, and one spell more for most heroes, two for a paladin of level 5.
- Both cassettes replay unchanged.

**Other ways in.** A new hero, one who joins and one from the library all go through `Setup.pcAs`, so they have the spells from page 0; a library file holds no spells and no level. 27 of the 30 saved stories read as pages; three of their heroes are casters, all from before #24, and a rest changes none of them. The other three do not read (one lacks the field `WayThere`, two fail with an index error). #404 changes no saved type; they were not tried on a build without it.

**Known misses.** "Uses his Entangle spell" was refused by the Interpreter itself 6 times in 6 ("Pip has no Entangle spell"), and #441 asks again only when the words say "casts". Not run on this build. "Aid" and "command" are everyday words too and still offer a cast; a paladin now has them one or two levels sooner.
