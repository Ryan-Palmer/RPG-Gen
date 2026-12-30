# Fallen, dead and friendly people told wrong (#591)

Faults 6, 8 and 12 of the rehearsal of 29 December. Counted over 53,441 different saved pages (no model).

## Causes, from the log

| Fault | Page | Cause | Verdict |
|---|---|---|---|
| 8 | compass-36 6 p9 | The Resolver made the arc's own Silas again (`CreateCharacter`, Hostile). `comesInstead` (#356) brought the real one and took the attitude from it. The hostile question is asked only on a calm page, and this one had a Stealth check. On p10 the fight took him in as a foe; on p11 Mira's blow felled the thug, so Bram's went on to the next foe. | mended (A) |
| 6 | compass-long 2 p19 to p23 | Bram fell from the cliff to 2 hit points. The Resolver also wrote `UpdateDescription` "unconscious and battered". Every later request had it as his "Now:", so the pages kept him limp. | mended (B) |
| 6 | greyhollow-long 1 p21 | The player's own line said that both were unconscious; the log had Pip at 9 of 11. | left: one line of an AI player, and the log was right |
| 6 | greyhollow-long 1 p24 | A won Medicine check on Hilde, who was stable already. It changes nothing by the rules, and the page woke her. | left: 5 such checks on 1,483 pages with a stable hero; this page alone woke one for good |
| 12 | bell-36 5 p26 to p30 | p26 told that the man in livery ran to the market, with no op. p27 made a new man there and put Prone on the first, who was still at the Customs House; the page told one man. p28 wrote "is dead" as a description. p30 made a third. | left: four slips of the storyteller in a row, no one rule. Deaths told and not logged: #563 (18 in 48,678 pages). Doubles: #425, parked, since code cannot tell them from strangers |

#570 (a danger ends) and #578 (a foe's blow) do not touch fault 8: nothing in them asks about somebody who is brought in as an enemy.

## Mends

- **A.** Somebody of the story's own who is not an enemy yet, and whom the answer makes again as Hostile, is asked about on every page, not only a calm one: the question that play has already (ENEMY or NOT, two orders, 0.8 in both). A clear NOT keeps their own attitude. Not sure: as today. Not asked when a member attacks them on that page. It would be asked on 9 of the 53,441 pages.
- **B.** A hero who is awake in the log is not described as unconscious. The description stays as it was; hit points and conditions say the rest. The requests read it the same way, since a note written while a hero lay there stays when they wake. Saved: 10 such notes written, 36 requests with one; all read, the log has the hero awake in each.

## Marks, written before the code

1. A, on the saved pages where it would be asked (by hand: Silas and Elias are no enemies; the debt collector, the sentry and the Hollow Guard are): both friends NOT, no foe NOT.
2. A, on ten beats of my own, five friends in trouble and five foes: at least 4 friends NOT, no foe NOT.
3. Fault 8 played again from compass-36 6 p8, five times: nobody of the party strikes Silas unless the player's words say so.
4. B, over the saved pages: it stops every "unconscious" written on a hero who is awake, and nothing else (all stopped lines read).

## A fresh reader (code only), 30 December

- Mended: honest words were caught ("two dead rats", "Bram's lifeless body", "was unconscious, now sitting up"), now ten more wordings in the tests; a detail told by the DM was lost with the stale note it was added to.
- Not so: a friend taken out of the foes cannot sink a `StartFight`, since that op is hidden from the model.
- Left: "unconscious" written before the Unconscious condition in one answer is dropped, and the condition says it. A schemer who does not fight may be judged NOT, and then keeps the attitude they had.

The mend B changes a request of the skirmish recording ("Now: unconscious and bleeding heavily" of Mira, awake in the log), so nine Engine tests fail until it is recorded again.

## Results, 30 December

- **Mark 2 failed**: 3 of my 5 friends NOT, 4 asked for. The keeper with a raised poker reads as an enemy (NOT 0.06/0.01), the nun who shouts "thief" is not sure enough (0.62/0.79). Both stay as today. No foe of 5 was NOT.
- Mark 1 met: Silas 1.00/1.00 and Elias 1.00/1.00 NOT; the Hollow Guard, the dock gang and the scavenger goblin stay enemies (at most 0.01). Also NOT: a ferryman and a thief who flees. The debt collector and the sentry are not asked about, since a member attacks them on that page.
- Mark 3 met, and it proves little: in five replays nobody strikes Silas, but the Resolver never made him Hostile, so the question was asked 0 times (run `20261230-145711-591-ferryman`). What shows that the mend works on the page is the first line above and `FriendTurnedTests` (the whole step with a scripted answer).
- Mark 4 met: 10 notes stopped and 36 requests put right, all read.
