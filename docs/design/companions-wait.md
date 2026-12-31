# A companion told to wait really waits (#582)

30 December 2026. The coordinator's word: whoever is told to wait, waits. "Magnus, wait here with the horses", and on the next page Magnus stood in the cellar: a player sees that as a fault. #604 made people whom the party escorts wait; a companion still went along, for they are of the party.

## 1. What happens

- **Told.** The words of #604 (`Escorted.toldToWait`) tell a companion too. While the party is still there they are of it: they fight, rest and carry as before.
- **The party goes.** They stay, and are out of the party: no fight, no experience, no share, no place on the sheets. The page says who stays. The people's page has "Waiting for the party".
- **However long.** Their wait does not run out after a line, as an escorted person's does. It ends when the party is back where they wait, or when the player's words take them along ("Magnus, come along") or call them from a few steps away ("Magnus, come up to us!"). Only "wait here while Mira looks" is over with its page.
- **Together again.** They are of the party at once, last in the order, raised to its level as on joining, and with the nights they slept (eight hours apart and a morning).
- **Nothing takes them away meanwhile.** The answer's ops cannot move them or turn them, no parting question is asked about somebody who waits, no event or night visit brings them, and the question about people whom a page has with the heroes (#573) passes over them. Their place among the five is kept. The turn of an act changes nothing, and the next book finds them waiting.

Nobody stays who is down, or with a foe who is up, or when no other hero could go on: then the companion goes along as before.

## 2. How

No new event and no new op. `PartyMoved` has always named who goes; a companion not among them leaves `World.Party` and is a non-player who still has `Joined` (`World.isAway`). `Evolve.together` takes them back in when they and the party are at one place. A saved story has everybody in every `PartyMoved`, so it reads as before. An invariant holds that such a companion always has a line in `World.Waiting`.

What a line must say (`Escorted.bids`): "behind" alone and not "behind Mira"; "until we are back" and not "until the guard has passed", unless "here" goes before it. "Tobin and Mira, wait here" tells both. After it, "Tobin goes down with us", "Mira and Tobin go down" or "everyone, let's go" takes him along.

A journey through the place where they wait takes them along. The first journey after they were left says that they stayed.

## 3. Limits

- They earn nothing while they wait: on return they get the party's level, not its exact experience.
- What they carry stays with them.
- "Magnus, go home" is heard only where he is.
- "Stay behind, Mira and I go down" is not understood: a name after "behind" is taken for the one to hide behind.
- "We go back to Magnus" goes by the place, as any walk: the slice tells the Resolver where he waits.
- Told to wait, and then forgotten by the player five lines later: they stay, and the page says so.

## 4. Played

`spikes/wait-582/play.fsx`: saved starts with somebody of the place in the party, four turns each: told to wait and gone, a look around, back, and away together. Marks, written before the run:

1. The party went on, and the one told to wait is with them after the first or second turn: 0.
2. The first page does not say that they stay behind: 1 at most.
3. The first or second page has them there, speaking or acting beside the party: 0.
4. The party is back where they wait and they are not of it: 0.
5. The party went on in the fourth turn without them: 0.
6. A fault of the invariants: 0.

Played on 31 December, five starts, twenty turns, 224 seconds, once and read by the session that wrote it. In four of the five the party went as told; in the fifth it climbed to a ledge on the page and stood at the foot of the cliff in the log, so nobody was left.

| Mark | Allowed | Got |
|---|---|---|
| 1. With them though told to wait | 0 | 0 of 4 |
| 2. The page does not say who stays | 1 | 0 of 4 |
| 3. Beside the party while away | 0 | 0 of 4 |
| 4. Not of the party on its return | 0 | 0 of 4 |
| 5. Left when told to come along | 0 | 0 of 3 (in the fourth the party did not go) |
| 6. Invariants | 0 | 0 of 20 pages |

Seen, and not a mark: on three of the four returns the page does not mention the one who waited, though the facts say that they are together again. The log has them back.

A fresh reader found nine faults before this, all mended: scene words taken for an order ("stays behind Mira"), "goes down with us" not heard, "come on, Magnus needs us" taken for a call, a journey past the place where he waits, no night's rest after a march, the fact told at the wrong event, a thing handed over at the parting refused, the plot casting him, and "Magnus and Tobin, wait here" telling only Tobin.
