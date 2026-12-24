# Always-prepared spells (#404)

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

A saved story keeps the spells its events wrote, so it loads as before. The hero gets the missing spells at the end of their next Long Rest, or with their next level, whichever comes first (`Spellcasting.prepareAnew`, `levelUp`). It is one `SpellsSet` event on that page. The Long Rest is when the SRD lets a paladin or a ranger prepare another spell. Nothing is taken away, a hero who lacks nothing gets no event, and tearing the page out takes the spells back.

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
- **The fault is older than this change.** At head "casts bless on Pip and herself" is a cast 3 times in 6, and "casts shield of faith on herself" in a fight is refused 6 times in 6, though the hero knows both. The question about a missed cast (#333) is not asked about a Nature or an Animal Handling check, nor in a fight. Why it did not catch the six acts with no roll was not looked into.
- **P2.** All five are one line: "Pip wishes he could speak with animals, like the heroes in the songs". The lines with "entangle" and "heroism" cast nothing in 42 answers.
- **P3.** Bless fell from 3 to 1 of 6 and Cure Wounds from 6 to 5. Whether that is noise is not known: two runs of each build are too few to say.

Nothing was tuned on these lines.

## #409

Ask the DM's answer about a spell is written by code and sent to the player; no model reads it, and it is not stored. So the Revivify line needs no run.
