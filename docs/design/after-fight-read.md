# What a fight leaves behind, read as a whole (#582)

31 December 2026. One reader, code and saved stories only: no model, no play. It goes on from `fights-read.md`, `growth-read.md`, `won-tries.md`, `money-and-things.md`, `dead-foe.md`, `robbers.md`, `spare-a-foe.md` and `picked-up-put-down.md`, and does not repeat them. Question: what would a player expect to find after a fight, and is it in the log? Tests: `AfterFightTests` (Core), `AfterFightPageTests` (Engine). Scripts: `spikes/after-fight/`.

## How often

Runs since 15 December, about 33,500 turn pages:

- A beaten foe's thing came to a hero, off a round, on 11 pages. Two more went to somebody else.
- On 66 pages since 24 December the player's words search a body.
- 2 pages have a real prisoner. 6 pages come back to a place where a dead foe lies with things.
- Nobody searched one body twice and found a second treasure.

## Mended, worst first

| What a player met | Cause | Mend |
|---|---|---|
| Two dead bandits have a crossbow each. Mira takes one: she has a third, and both bandits keep theirs (`20261225-075710-492-gate-head` guard-24 p15) | a thing made again is changed for the thing itself only when one alone of that name is in reach | weapons or armour that are alike on the dead or lying there: each one made for a hero is one of them, first one on a body that the words name. Not when a living person or a hero has one too, when one differs or is moved by the answer, when the party pays or has gone to another place, or when the words say "another" or name a living person who is here |
| "She finds nothing of value" over a body that has armour, a crossbow and a scimitar in the log. Later the player cannot know that they are there | the page is written with no word from the log on it | code adds one sentence to what the storyteller reads: "Corbin's leather armor, light crossbow and scimitar are still there to be taken." |
| A foe lies knocked out. "Takes his blade and his purse" was a roll against him, and he could keep them | a taking from a beaten foe needed no roll only if the words had the last word of a thing's name: "scimitar", not "blade" | from one who lies unconscious nimble hands take without a roll, also by a plain word: blade, weapon, purse, gear. A lock on his belt still rolls. From one who has only yielded, as before |

**The sentence about the body** comes only when plain words search a body or a person who is dead or beaten and unconscious, and the answer names none of their arms. Never a hidden thing, nor one that the plan or a job waits for. It is true whether they searched or not.

**Replayed** (`replay.fsx`, 29,790 different pages off a round, saved answers): the sentence comes on 24 pages, each read, and all 24 search a body. The first form came on 31, seven of them wrong (a ledge, a chamber, a warehouse, "their share of the loot"), so the words were made narrower; that also lost two true searches, of heaps that were a foe. The crossbows: 1 page changes, the one in the table, counted with arms on the ground too. The third mend has a test only.

**Not known:** how the storyteller uses the sentence. No model has read it. It is not put under the page when the storyteller leaves it out. The Resolver reads on every page what a body there carries.

**The fresh reader** found eight faults in the first form; all are mended. The first six have a test, written with the mend; the reader had seen those faults by script. The last two have none (the summary, below, is looked at in the page test; a thing hidden from the players only is not). The worst: a crossbow from a chest in the next place was changed for that of a bandit left behind; the wrong body gave up its crossbow; a gift or "another" was taken from the dead; "we leave the dead behind" counted as a search; a lock on an unconscious man's belt opened with no roll. The summary no longer holds the sentence, for it is stale once the arms are taken.

## Decisions, worst first

1. **A prisoner is only a description.** "They bind him" puts nothing in the log. One who was spared wakes after an hour, free, with what he has. *I suggest:* leave it until Ryan ties somebody up; then one closed question, "is this person bound as the page ends?", with a state that lasts until somebody unties them. **Built** (31 December): `bound.md`.
2. **A prisoner is led along only when the answer moves him.** The rules allow it, whichever is moved first. But when the join question is in doubt, he counts as somebody who did not join, and the move may be refused. No saved page shows it. *I suggest:* leave.
3. **A thing taken, but laid on the ground by the answer** (`20261231-014003-seams2-a` spared-and-slept-beside p3: two scimitars and a purse). It is there to pick up. The question that would mend it failed twice on unseen lines (`picked-up-put-down.md` section 9). *I suggest:* leave.
4. **A crossbow made again on the ground**, not for a hero, still stands beside the one on the body (the same page guard-24 p15). *I suggest:* leave; a page may tell of another that lies there.
5. **A foe has no coin until somebody looks.** The answer makes the purse when the party searches, within the page's limit. A second search could find another; none did. *I suggest:* leave.
6. **Arrows are not counted**, so none are picked up. *I suggest:* leave; it is a rule we cut.
7. **A body stays where it fell.** It cannot be carried to another place, only described there. *I suggest:* leave.

## Traced and found right

With a test here or before, unless it says "read only".

- **Experience, once:** killed, spared, driven off, talked down, fled. One who was spared and is then killed on a later page is not paid for again. Robbers who are paid off give none, as decided (`robbers.md`); beaten later, they pay once (read only). A fight that the party loses pays for those who were beaten in it (read only).
- **Gold of a robber who was paid:** it comes back once, to those who paid, if the robber still has it.
- **Captors after a lost fight** are no longer hostile and pay nothing for that. Beaten later, they pay once.
- **One who fled** goes to a next place with all that they hold, also a thing of the party's, and can be found there.
- **Bodies** and what lies on them are there when the party comes back.
- **Nobody asks an unconscious foe** for their purse or their word (read only).
- **Thrown weapons:** `thrown-weapons.md`, `lost-weapons.md`.
