# Bug hunt, 27 December (v2 at f3bd7d6b7)

Four stories of 24 pages: two by the player-bot (**bell-bot**, **grey-bot**), two with lines written to meet the joins of the day (**compass**, **grey**). Read page against log, with one blind reader beside. 96 pages, about 18 GPU minutes. No mends. The runs are `evals/runs/20261227-*-hunt-*`; the lines are `evals/scenarios/hunt-1227-*`; the counts are the scripts in `spikes/hunt-1227/` (no model). Counts marked "about" come from words and hold some pages that mean something else.

## New since this morning

| # | Fault | Pages | What the log says, and the cause | How often |
|---|---|---|---|---|
| 1 | **The day limit (#444) closes a first question, because of a lost roll about something else.** Rusk is asked what he hides for the first time; he is "closed for today". So is Hilde's question while she binds his wound | grey 10, 14, 15 | The lost rolls were "We mean no harm, we are going" and "Give up or I shoot". `hidescheck` says of both old lines that they did not go for the secret (YES 0.00 to 0.01). Then `sameaskcheck` is asked all the same and says YES (0.85 to 1.00). `TruthStep.wasTried` closes on either answer | 3 of the 5 closures by `sameaskcheck`; no saved run from before has the question. On the 2 right ones `hidescheck` was unsure of the old line (0.58 on the one I read), not a clear NO |
| 2 | **After "we sleep until morning" it is still today.** The page says "The morning arrived", and Hanne is still closed | compass 16, 17 | A night event (#338) stops the clock at 21:51, as designed. The next line says "Good morning" and the page agrees, but `Truths.lostToday` compares the day of the clock | 1 of 1: the only page after a night event that the script finds in 16,578 pages since 22 Dec. Each part does what its design says |

Why #444's test did not show fault 1: there the lost line pressed for the secret and the **new** line was about another matter (W5 in `hides.md`). Here it is the other way round: the **lost** line was about another matter.

The limit also misses once: a plain second try (compass 4) gets 0.80, just under the bar, and is rolled again.

## Older, worst first

| # | Fault | Pages | What the log says, and the cause | How often |
|---|---|---|---|---|
| 3 | **A foe attacks on the page but stands next door in the log.** No blow can reach it, it never strikes, and the story stands still | grey-bot 6 to 21 | The Resolver makes the Skeleton Guard at "the-stair-down" while its own text has it lunge at the heroes. Eight pages of blows are refused, "not here"; seven guards are made. Leads to #517 and #425 | 147 pages in 107 stories of 46,794 pages since 1 Dec; twice or more in 24 stories |
| 4 | **A hero rolls against themself.** Bram calls on the smugglers to give up: "bram 13 against bram 17, lost". The page tells a win | compass 21; also 20, 22 to 24 | The smugglers stand here, and four pages named them, but the arc made them and the players' view still hides them (a name like "The Smugglers" opens only by a capital letter, and the pages write "the smugglers": `opens.fsx` shows it). So the reading step has nobody to aim at: it takes the hero, dead Corvin or Kaelen | The player's line names somebody here who is still hidden: 8 pages in 2 stories since 10 Dec, 4 of them here. Rolls against oneself: 75 of 40,566 pages; I have not shown that they have this cause |
| 5 | **"Give up, we will not hurt you" is played as an offer to join the party,** and is refused at a Hard DC | grey 8 | `joincheck` (#224) says YES 0.97 and 0.99, and the intent is written anew as "asks Rusk to join the party" | 1 of 23 pages with such an offer; the only plain call to give up among 548 join questions. **Corrected:** only an eval plays it so; in play the player is asked first, and Carry on plays the line as written (#548, `companions.md` section 11) |
| 6 | **A blow meant to spare kills.** "With the flat of his longsword, and tells him to give up": Corvin is dead. On the next page he is threatened and answers with a bloody grin | compass 10, 11 | By design the last blow always kills, and such an order is to be a check or only told (`rules-cuts.md`). Grey 9, "with the flat of her hammer", became a check; this one became an attack. A check may be aimed at the dead | Words of this kind on 14 round lines; this is the one true case. Checks against the dead: about 14 pages |
| 7 | **A hero with a weapon in hand strikes with a fist.** Hilde "charges" or "strikes at whatever comes up": Unarmed Strike, 4 damage. The page then tells of the fist | grey-bot 22, grey 23 | The Interpreter wrote the warhammer. The attack question (#180) answers UNARMED, and its answer wins | 93 of 2,680 round pages since 22 Dec, and 5 of 82 today: too few to call it a rise; in about half the line names no hand, foot or bite |
| 8 | **One thing is made two or three times, or inside a weapon.** Three heavy crates on one page; a sack of relics inside a dagger | bell-bot 2, 7, 21 | The Resolver's `Carrying` names the thing it makes itself, and code makes it again for each carrier. `Decide.holder` takes any thing as a container | Made twice: about 518 of 51,975 pages since 1 Dec. Inside a weapon: 119 pages |
| 9 | **A hero wins the roll to get out of the way and is hit in the same round.** The page tells both | grey-bot 16 | A won try (#400) that does nothing to a foe gives nothing against its blow | 4 of 7 such tries since 22 Dec, 2 of them plain |
| 10 | **An act after a walk in one line is judged at the old place.** "We go back to the cliff foot, and Mira shoots at Corvin": "no Corvin here" | compass 9 | The party moves, but the shot is checked before the move. The page then says that he is nowhere to be seen; the log has him there | about 8 pages since 8 Dec |

## The joins

| Join | Result |
|---|---|
| A foe lets the party go (#399) | Good: he holds his blow and speaks, and the fight ends (compass 7) |
| He is struck after all | Compass 8: the heroes had run to the next place, so the blow is refused, "not here". Compass 24: fault 4. Not played: a blow at once, in the same place |
| Secret pressed from a foe who gave up | Not reached: no foe gave up (faults 5 and 6). Pressed from a beaten one: fault 1 |
| A fight and the day limit | Good: it holds after a fight (compass 12) |
| Gold asked of a person | Good: an ordinary check, no reply from the game master (#525) (compass 2, 15) |
| A place next door, typed in a fight | Good (compass 7) |
| A weapon taken and given | Taken from the dead: good. Given: Hanne says "Keep your steel", and the log gives it to her (compass 14); about 3 such pages of 33 gifts. Given back to a foe (#534): not reached; the code tossed it on the stair (grey 12) |
| "We keep fighting" outside a fight | Good: no blow is made, twice (grey 3, 24) |

## The blind reader

"Would you read on", of 5: bell-bot 3, compass 3, grey-bot 2, grey 2. Both Greyhollow stories stand still from about page 17. The worst pages named: grey-bot 6 to 22 (fault 3), compass 10 (fault 6), compass 9 (fault 10), grey 23 (fault 7: Rusk, whom Hilde had bandaged, dies by her fist, and nobody says a word). Named too, and not in the tables: grey 4 tells page 3 again almost word for word (7 such pages of 12,399 since 24 Dec), and on grey 20 Dagna tells again, for a new roll, what she had told on page 17.

Known, seen again: #383, #425, #435, #500, #517, #527, #530.
