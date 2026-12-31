# A hero who is only spoken to has not acted

**Tried and out, 31 December. None of this is in the app.** The counts: no true order taken of 24, 14 of 24 remarks freed (13 after the guard for the one who speaks), and the line that it was made for, "Pip, mind your footing!", not mended. The code, the lines and the scripts named below are on branch `claude/spoken-to` (`3608de5a9`), which passed its gate. For after Ryan has played: is a friend's lost blow something that he meets?

"Hilde swings at Cob and calls, Pip, mind your footing!" The orders call writes Hilde's blow and also a check for Pip. The check takes Pip's turn, so Pip does not strike. In the runs for `docs/design/shout-and-strike.md` this was 12 of 36 plays: four lines, three plays each.

`Mechanics.dropUnasked` keeps an order of any hero whom the words name, and a name in somebody's speech counts. That is right for "Pip, get down!".

## The count (31 December, no model)

3,374 different saved rounds since 15 December. In 1,427 two heroes have orders and one of them only a check, words or a dodge. In 53 of these the line holds any word of speech or an address. In most of them the hero with the check does the act or the talking, and the order is right. The bots seldom talk to each other, so this understates a real player. The clear cases are from the sheet runs of #588 ("Lisk calls to Torva to watch her left").

## The rule

Code finds a hero who is named, whose own orders are all a check, words or a dodge, beside another hero's order, in a line with speech in it (`SpokenTo.asks`). An attack or a cast is never asked about, so "Pip, shoot him!" stays Pip's act.

Code cannot say more: "Hilde, duck!" and "Pip, mind your footing!" look the same in the orders. So one closed question, ACT or NONE, in two orders. Only NONE of 0.9 in both drops the order. Code's default then plays the hero's turn, as for a hero whom nobody names: usually the last blow again.

A fresh reader (code only) saw that the first wording would drop the order of a hero who is told *not* to act ("Pip, leave him!", "Pip does nothing"), and the default is a blow. So ACT now takes in an order to wait or to leave somebody alone, a short call ("the lever!"), and words that say the hero stands back.

## Marks (31 December, before any run)

48 new lines by a blind author (`evals/mechanics/spoken.jsonl`), 24 `words` and 24 `act`, and 6 `hold` lines after a fresh reader of the code (a hero told to wait, a clipped call), two plays of each; the four seen lines three times. Orders only.

| Mark | Passes when |
|---|---|
| A. `act` and `hold`: the friend is told to do something or to leave it, or does it | no play loses the friend's order to the question |
| B. `words`: the friend is only spoken to | of the plays where the orders call gave the friend a check, words or a dodge, at least 3 in 4 lose it |
| C. The four seen lines | at least 9 of 12 plays leave the friend no check, words or dodge |

## Result of the first run (31 December, 392 seconds)

| Mark | Result |
|---|---|
| A | **passes**: no play lost a true order |
| B | **fails**: 19 of 28 (68%) lost the made-up order |
| C | **fails**: 2 of 8 (two plays, not the three that the mark asks for). "Mind your footing" and "watch your left" were read as orders |

## Second wording, marks before its blind run

NONE now says that the hero may fight on as before, and that a general warning is no order. The 54 lines above are seen, and serve to choose the wording. A new blind set (`evals/mechanics/spoken-2.jsonl`, 24 and 24, by an author who saw no code) is asked once, the question alone.

| Mark | Passes when |
|---|---|
| D. `act` | none of 24 is read as only spoken to |
| E. `words` | at least 18 of 24 are |

## Result (31 December)

On the seen lines the second wording read 21 of 28 `words` lines as only spoken to (the first: 19), and none of the 30 `act` and `hold` lines. A third wording, with more warnings as examples, got 20. The second is in.

| Mark | Result |
|---|---|
| D | **passes**: 0 of 24 |
| E | **fails**: 14 of 24 |

**What it misses.** Mostly warnings in the form of an order: "mind your footing" (0.50 and 0.92), "watch your left", "stay sharp", "show him what you're made of". The friend's check then stands, as today. No bar separates these: "calls a joke down to Hilde, who is already backing up to bind her arm" is a true act and reads 0.88 and 0.58. So the bar stays at 0.9 and the misses stay.

Lines in small letters with no comma by the name ("when this is over pip you're buying") are not asked about at all.

Not played as whole pages: the orders and the question only.

## The one who speaks

A hero who only talks in a round has words as their own order, so they are asked about too ("Lisk calls to Torva to watch her left" is Lisk's act). Mark, before the run: of 12 seen lines whose hero is the speaker (`evals/mechanics/spoken-speakers.jsonl`), none reads as only spoken to. Two wordings are asked: the app's, and one in which ACT says "does or says something". If only the second passes, it goes in, and must not lose what it gained on the seen lines.

The question comes after those that make a cast, a feature or a blow of a plain order, so none of these is asked about.

**A second fresh reader (code only):** a hero who talks a foe round (Persuasion, Deception, Intimidation, Performance) is never asked about; and when two heroes only talk to each other, their words stay the round and nobody strikes by default.

**Result: the mark failed.** With either wording 4 of 12 speakers read as only spoken to ("Lisk tells Torva that Dirk favours his left leg": 1.00 and 1.00), so no wording saves them. Code does: a hero who is the subject of a verb in the words, or named after "says", is never asked about (`isDoing`). It keeps all 12 from the question. Of the 48 remarks of both files it holds back one (`spoken2-w22`), which the question had freed: 13 of 24 blind lines are left. The app's wording stays. The 12 lines are seen, so this count is no blind proof.

About 511 seconds of the model in all.
