# The blow the player asked for (#562)

"Mira gets her footing and strikes the wolf." The orders call writes a check and an attack. A hero has one action, the first order is played, and the blow is refused.

## The count (27 December, no model)

`spikes/kept-blow-562/count.fsx`, all saved runs since 1 December: 4,685 round pages, 1,997 different. Each line of the player counts once.

| The hero's orders | Turns | Different |
|---|---|---|
| Another act, then an attack that is refused | 13 | 10 |
| Only a check, whose own words tell of getting up or a footing *and* a blow | not counted | about 8, by reading |

The 10: getting up or a footing 6 (3 of the heroes were prone), the hero's own wound 2, a watch kept 2. In every one the first act is a check with no foe to win against. No throw, shove or trick was among them.

**The state already stands a prone hero up for free** (`Mechanics.standUp`, #87), before any act. So the check for it asks for a roll that the rules do not have. A won Medicine check does nothing when nobody is dying.

## The rule

In a round, a hero's check that comes before their attack is dropped, and the attack is the act, when **all** hold:

- The check is with the body (Athletics, Acrobatics, Strength, Dexterity, Constitution) and names no obstacle, or it is Medicine and nobody near is dying.
- The check's own words tell of the blow too: after an "and", a part that a verb opens and that shares a word with the attack, the names of the hero and the foe apart. So the check is the way into the blow and no deed of its own. This is #517's match.
- The hero is not held (Grappled or Restrained): getting free takes the action.
- The foe stands and is here.

Everything else stays: a contest (a shove, a hold, hiding), a check against somebody or something, a check by wits or words, a spell, and an order alone. So the acts that #398, #400 and #547 reward lose nothing unless the same words also hold the refused blow; then the player gets the blow.

## Marks (fixed before the code)

- **K1.** Of the 10 saved turns, the 6 with a footing and the 1 with the hero's own wound play the blow.
- **K2.** The other 3 stay as they are: two watches, and the line where the heroes "prepare to strike" (Ryan, 24 Dec: the hero waits).
- **K3.** On all other saved round pages no order changes.
- **K4.** Both recorded stories replay with no new recording, and all suites pass.

## Result (27 December)

**K1 to K4 hold.** The rule is `OneAct.keepBlows`, called as a round is played (`Combat.playRoundAnswered`), so it covers a fight's first round too. `replay.fsx` runs it on all 4,685 saved round pages: it changes the 7 lines of K1 (10 turns with their replays), not the 3 of K2, and no other page.

- **The check is gone from the page's acts**, so no refusal is told and no try either. The page may still tell of the footing in passing.
- **A prone hero stands up first,** as before. Standing takes half the movement, so one who lies far from the foe closes in and strikes next round.
- **They strike.** Each of the 10 turns was played again on 20 seeds: the hero strikes in 198 of 200. Before, none of the 10 did. On 2 seeds of one page the hero makes no blow and no move.
- **The match was made stricter** after the first run, with K1 to K3 as before: small words ("with", "from") do not count, "strikes" is "strike", and "and prepares to strike" is no blow. Each has a test.
- **What it costs:** the check's own gain. 5 of the 10 saved checks were won, and 3 of those left the foe hampered (#398). The player now has a blow in its place, which they asked for. "Rolls clear and strikes" gives the blow and no Dodge (#547); no saved page has such a line.
- **In the trace:** the rule runs as the round is played, not among the order checks, so it leaves no verdict there (#259), and the questions about casts and things are still asked about a check that is then dropped.
- **Not shown:** that the pages read better. Nothing was written with the model.

## Left: only a check is ordered

About 8 lines ask for a footing and a blow and got one order, the check: no attack is written, so there is no foe or weapon to keep. Code would have to guess that from the words. The strike question of #509 could settle it (does this hero strike now?), but it was never asked about such a line, so it needs a small set and the GPU.
