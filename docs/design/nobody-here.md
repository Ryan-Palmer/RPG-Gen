# An act with nobody there, and a body that is made as a person (#582)

31 December. From an evening's play read by hand (evening 6, finds 5 and 6). Two rules in code; two questions are proposed and not built. No prompt or schema changed, no model was asked.

## 1. Is there a "nobody" among the answers?

No. In the Interpreter's answer one list of ids (`Schema.Ids.Characters`) serves the actor, the opponent of a contest, the target of a blow and the targets of a spell. It holds everybody the
players have ever seen, wherever they are, and has no "nobody". Only the attack question and the question of who replies have one. So when an act needs an opponent and none is here,
the model must pick somebody whom the party once met.

`spikes/nobody-here/targets.fsx` counts the picks on 50,041 saved turns outside a fight, by where the person is and whether the player's words or the act name them:

| Act | Away or dead, named by nobody | Away or dead, named | A companion, named by nobody |
|---|---|---|---|
| Blow | 198 | 149 | 26 |
| Contest of strength or skill | 29 | 57 | 1 |
| Talk | 48 | 34 | 32 |
| Stealth | 53 | 22 | 9 |
| Harmful spell | 5 | 0 | 0 |

In the evening it was one goatherd two hours away nearly every time.

## 2. What code does now

- **An act without an opponent gets its plain difficulty** (`NotHere.unopposed`, on the answer). The opponent is away or dead, or is a companion, and no words name them: the contest becomes a Medium check.
  Named is by name or by their work ("the innkeeper", from the head word of their concept). Stealth against somebody away had this rule already, at the dice.
- **Of two with one name, one gone, the one who is here opposes**, a foe first; not when the words are about the dead one.
- **A harmful spell** (`SpellAim.aim`, at the dice) whose targets are all away, dead or companions, none named or described, is read as an answer that names only the caster. A cantrip at a rag goes
  off. A spell with a slot goes off only at a thing that is here; else it is refused with "nobody here is its target" and the slot is kept.
- **Blows are left alone.** The attack question already asks "a thing, or somebody", and `claude/foes-read` reads the refused ones after it: it makes the monster that only the page has. It needs the act as it was. Its step (`WhomStep.settle`) runs before the dice, so
  it sees every blow and cast as before; the spell rule comes after it.
- Two heroes who wrestle oppose each other without a name ("holds her back from the edge").

On the saved turns (`after.fsx`) 107 acts change: 65 against somebody away or dead (29 are one scripted line, "tells the crowd that Fenn is a wanted criminal", with a guard two streets away as its opponent), 42 against a companion (20 are "we argue loudly
about which way to go", and that pair does lose its real opponent; the others are shouts at the woods and moves in the dark), and one goes to the namesake who is here. In the evening it is pages 26 and 33. The eight harmful casts of
this kind were aimed again (`spells.fsx`): the evening's Fire Bolt for a torch goes off, six are refused with "nobody here is its target", and one that named only its caster goes off as before. In a fight nothing changes.

## 3. What this does not mend

- Somebody who is here and was not meant: haggling rolled against a tied prisoner. Of the contests and talks with somebody here, 178 of 580 name nobody; most of those I read do mean that person ("him"), so code cannot tell.
- "The creature", when the dead one is picked and another, living one is here under another name: the act is a plain check, and the living one does not resist.
- A blow or a Sleep at the dark is still refused, now with a true reason for the spell.

- An op cannot move or describe a new body, as with all the dead: "we carry the drowned man to the chapel" stays on the page. A body whose name has a hyphen or a word in "-ing" stays alive, as before.

## 4. Proposed: a list of its own for whom an act is against

Not built: a schema change, so it needs marks first, a run, and both cassettes again. The opponent and the targets would get their own ids: **who is here, the foes next door, whoever the player's line names, and `nobody`**.

- **A letter** has no opponent: no roll. It needs nobody in the list.
- **A shout, or a shot at a far place** needs the one whom the line names to stay in the list. Without them the refusal cannot say who is not here, and the model would pick somebody who is.
- **The actor** keeps the list of today.

Marks to set before the run: on lines with nobody there, `nobody` is picked in at least 9 of 10; on lines that name or mean somebody here, no more than today's misses. The harm to look for is `nobody` picked for "him".

## 5. The dead (find 5)

**A body made as a person is dead from the start** (`isMadeDead` in `Decide.fs`). The answer that makes them says so twice: the name ("Dead Sailor", "Waterlogged Corpse") and the concept or the look ("a corpse", "a lifeless body"). They are no foe and
have no creature's numbers. Four bodies in 54,599 pages were made as living persons without being foes; three of them pass the rule, and so does the evening's. The fourth is only "a waterlogged body". A corpse that walks or speaks stays alive.

**Somebody who dies on the page and lives in the log: no rule.** `told-dead.md` had counted 18 such deaths. I tried two sure-looking signs:

| Sign | Hits outside a fight | Real |
|---|---|---|
| The page says in plain words that somebody here is dead (`Deaths.isPlain`) | 28 | 2 or 3 |
| The player's line speaks of a dead body, and the log has none here | 23 | 2 |

The rest are "the stranger was gone", "silence of the dead", fallen heroes and "shields her with his body". The evening's page told the death as an image ("his life slipped away"), and on the next page the dead man spoke. **Proposed, not built:**
the one closed question of `told-dead.md` ("is NAME dead now?"), asked only when the player's own line treats somebody here as dead. It would be asked about once in 2,000 turns. Marks first: every real death found, and nobody living made dead.
