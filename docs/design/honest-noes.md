# Honest players who are told no

31 December. No model. A false refusal costs more than a missed cheat.

## How it was counted

Every saved story and evening from 28 December on that keeps its pages: 895 story folders, 1,202 different turn pages. The mechanics sheet plays keep no pages, so none of them is in the count. Each page was played again with a stand-in for the model (`spikes/honest-noes/replay.fsx`, on `MechanicsReplay`): the saved raw answer of the Interpreter goes through the code checks again, and the other answers are searched for. A page's nos are the ✕ (refused), the – (skipped) and the refused ops.

- The build was `joined/mechanics` as of the afternoon (1de791f0e). Later merges that day change some refusals. The "only magic" pages were asked again of the merged build (`magic.fsx`).
- A page that needs a new question (`whom`, and others) gets "unsure", so the count shows what the code does without it.
- "Honest run": not an exploit hunt or a cheating set. The judgement of "wrong" is one reading by me, of samples; no blind readers.

322 pages have a no of some kind. The refused ops are not shown to the player and are left out below: most are "how X looks is the player's to say" (about 60).

## What the player sees: 171 nos on 139 pages

| Group | Shown | On honest runs | Judgement |
|---|---|---|---|
| A foe or a party member "loses the turn (dead)" | 32 | 23 | Right. Reads oddly of a dead foe; left, the fight tests keep it |
| Somebody is not here; no foe to attack; nobody to cast on | 33 | 31 | Mostly honest lines. The page had the foe, the log did not. Not a fault of the rule: `whom` and the world-first work are for it |
| "only the party acts on the player's word" | 31 | 25 | **Wrong to show** (all 31 lines read): the player asked, paid or spoke to that person. Two lines have the person do something |
| Down, dead, "cannot act right now" | 17 | 12 | Right |
| "only magic could do that" | 14 | 11 | About 9 wrong: "We keep fighting", "we dig through the dust" |
| Long rest too soon, no rest beside a foe | 11 | 6 | Right. Long sentence |
| "X has no things" | 10 | 5 | **Wrong** (all one line: "Bram takes his things from Bess's saddlebags") |
| "no foe left standing" skips | 9 | 8 | Right. "Loses the turn" reads as a loss |
| "the rules do not allow this as it was written" | 3 | 2 | Says nothing; left |
| "will not attack a companion" | 3 | 1 | One wrong target (a bolting bandit read as Hobb); two right |
| Other | 8 | | |

**Most often wrong:** "only the party acts". Of the reasons that refuse an act the player did ask for, "only magic".

## What was mended

| Change | What it lets through |
|---|---|
| "Only the party acts" is never a ✕ (`Refusals.told`). The rule from `rehearsal-small.md` that showed it for a named person is gone. The act is still refused, the storyteller is still told, the DM screen still lists it, and #244 still reads it | Nothing: the log is the same. A player whose line makes somebody else pay or give now learns it from the page and the sheet, not from a ✕ |
| A bare "things", "belongings" or "stuff" names nothing that anybody could lack (`Objects`); "his lockpicking things" is checked as before | The object check no longer refuses the bare words. On saved runs the only such refusals are 35 of the saddlebags line, which gains nothing: ops have their own rules |
| "no foe left standing" shows as "holds back", not "loses the turn" (words only) | Nothing |

## Not mended: "only magic"

The reason is wrong mostly on pages with two acts or more, where the question reads the Interpreter's words ("scan for magical traces", "cast a spell"), not the player's. 13 of the 14 are still asked by today's rule; what the model would say now is not known. `no-magic-question.md` section 6 tried to ask the whole line and failed its blind mark, and a word list that says which invented purposes to ignore would not be sure. This needs the model: either a question of its own ("did the player's words ask for this?") or a change to what the Interpreter may invent (#440).
