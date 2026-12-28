# The bug hunt of 28 December

Build `a90a31aad`, the merge of the night of 27 December: #540, #517, #486, #365, #529, #323, #552, and #362's clean-up, played together. Scripts and tests first, then about 9 GPU minutes of 15: two runs, eight stories, 40 new pages, each read against its log by this session (no blind reader). The first run is on the build above, the second on the build with the mends.

Lines: `evals/scenarios/hunt-1228-1` and `-2`. Runs: `20261228-001100-hunt3-1`, `20261228-004628-hunt3-2`.

## Mended here, each with a test that failed before

| Fault | How it was seen | The mend |
|---|---|---|
| A stop at a job names a place that the players do not know ("They do not get to X: Y stops them"), and so makes it known, on the map too (#552) | A whole-page test. No saved page has the sentence yet | "They do not get there" unless the players know the place or the answer itself names it (`PartyMove.stoppedBy`) |
| A thrown weapon becomes two: the storyteller makes it again on the ground where code laid it (#535) | Played (javelin 3). 2 of the 9 saved pages with a thrown weapon since 26 December, that one included | The second one is dropped (`Throws.dropMoved`). Not dropped: another kind of weapon, or one that somebody holds. Not seen: whether a foe drops the same kind of weapon on that page |

A third fault went away while the hunt ran. "Stands up and hurls her dagger" could be split in a check and a blow; the blow was refused (#517), and the dagger still went to the ground. #562 now plays the blow, so the mend was taken out again when v2 was merged. Never seen in 24,194 saved pages.

## Filed

- **#564: one death can take every event of an act, and then the act never ends.** #486 needs a smaller event that still waits. In `kaelen` all of act 1's events needed one man; the party killed him on page 15, and on page 22 there was still nothing to come. Of 14 saved stories since 20 December that lost the turning point of the act in play, 3 are like this (this one included). In 28 of 2,660, all the waiting events need one person; some of these stories are copies of each other. The 21 long stories of `act-unended.md` had no such act. What should happen then is a decision, so nothing is built.
- **#565: what a person takes up as a fight begins is made twice.** Three pages, all with a belaying pin; two of them are the same start played twice.
- **#563: somebody dies on the page and lives on in the log.** From the count for #495. #296 is the other way round, and the who-moved family is about where people are, so neither held it.

## The seams

| Seam | Result |
|---|---|
| A thrown weapon is a ranged attack (#540) | Good on four throws: no closing in, Disadvantage with a foe Close. The dagger and the warhammer were in hand in the next round. One of a stack of javelins is not counted down, by design |
| A second act refused (#517) | Not reached in play: "gets a firm footing and hurls" came as one act. Tests only |
| A blow at a calmed creature (#529) | Good twice: he turns hostile and the fight begins. One of them stood with four bandits, and Mira was dead before her turn |
| Another turning point (#486) | Not reached: #564 came first. Read in the code, no other fault |
| The map's slip (#365) | Good, no model: 4,957 places in 1,901 stories, 99 journeys with 60 seeds each. No stop that the slip rules out, no journey it does not tell, no other length |
| Who is stopped at a job (#552) | Once (leave 8): the sentence is in the beat, but the page leaves it out; it tells only that he stays rooted. The log is right, and the next page pushes past him |
| A person who is "they" (#323) | Good on four pages: told as one person throughout. In the job tables no "he" or "she" was found for such a person |
| Saved stories open (#339, #362) | Every run that fails to open holds a format from a branch that never landed |

## Seen once, no ticket

- A throw at "the figure in the trees" is refused as an attack on nobody. The man was there, but the page had not named him (enforcer 13). Near #383 and #322.
- A won grip makes a man sign on the page and in the quest's note, and the job is not taken as done (yard 8). Later pages say that he did not sign.
- "The dagger flew" from a hero who was dead before her turn (calm 4).
- "We go back to The Company House", typed, takes 20 minutes, and the map's button took 80 for the same road. Known: typed words start no journey (`travel.md`, section 13).

## Limits

One seed, lines written by the one who read the pages, and stories led on purpose into these seams. The counts from saved pages say how often; the stories do not. The first stage meant to kill the turning point's person at Fern Farm was wrong: she was not there.

## Repeat it (no model)

- `dotnet fsi spikes/hunt-1228/map.fsx`: the slip against the journeys. `orders.fsx`: which orders read as throws. `throwtry.fsx`: throws refused beside another act. `starts.fsx`: pages to start from.
- `dotnet fsi spikes/hunt-1228/stuck.fsx [from]`: #564.
- `dotnet fsi spikes/hunt-1228/stage.fsx <stage> <lines.json>` plays a stage (GPU).
