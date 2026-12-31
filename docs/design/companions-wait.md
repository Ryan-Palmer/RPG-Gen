# A companion told to wait really waits (#582)

30 December 2026. The coordinator's word: whoever is told to wait, waits. "Magnus, wait here with the horses", and on the next page Magnus stood in the cellar: a player sees that as a fault. #604 made people whom the party escorts wait; a companion still went along, for they are of the party.

## 1. What happens

- **Told.** The words of #604 (`Escorted.toldToWait`) tell a companion too. While the party is still there they are of it: they fight, rest and carry as before.
- **The party goes.** They stay, and are out of the party: no fight, no experience, no share, no place on the sheets. The page says who stays. The people's page has "Waiting for the party".
- **However long.** Their wait does not run out after a line, as an escorted person's does. It ends when the party is back where they wait, or when the player's words take them along ("Magnus, come along") or call them from a few steps away ("Magnus, come up to us!"). Only "wait here while Mira looks" is over with its page.
- **Together again.** They are of the party at once, last in the order, raised to its level as on joining, and with the nights they slept (eight hours apart and a morning).
- **Nothing takes them away meanwhile.** The answer's ops cannot move them or turn them, no parting question is asked about somebody who waits while the party is away (beside the party it is: section 3), no event or night visit brings them, and the question about people whom a page has with the heroes (#573) passes over them. Their place among the five is kept. The turn of an act changes nothing, and the next book finds them waiting.

Nobody stays who is down, or with a foe who is up, or when no other hero could go on: then the companion goes along as before.

## 2. How

No new event and no new op. `PartyMoved` has always named who goes; a companion not among them leaves `World.Party` and is a non-player who still has `Joined` (`World.isAway`). `Evolve.together` takes them back in when they and the party are at one place. A saved story has everybody in every `PartyMoved`, so it reads as before. An invariant holds that such a companion always has a line in `World.Waiting`.

What a line must say (`Escorted.bids`): "behind" alone and not "behind Mira"; "until we are back" and not "until the guard has passed", unless "here" goes before it. "Tobin and Mira, wait here" tells both. After it, "Tobin, come along" or "we set out with Tobin" takes him along; of other words the model is asked (section 5).

A walk or a journey through the place where they wait takes them along, and past a stop by the road too (`Escorted.movesOver`). The first journey after they were left says that they stayed.

## 3. Limits

- They earn nothing while they wait: on return they get the party's level, not its exact experience.
- What they carry stays with them.
- "Magnus, go home" is heard only where he is.
- "We go back to Magnus" is a walk to the place where he waits, by the same rules as one to a place by its name.
- A wait that the question sets on a companion lasts until a word fetches them or the party is back, as any other does.
- A companion whom the line does not name ("our two companions stay with the packs") is not asked about.
- When the DM asks something back, the player's second send asks the question again.
- A question ("would you mind waiting for us somewhere?") can be taken for an order: the one wrong line of 30 in the blind set.
- Called into a fight from next door, they do not come: the page says that they are too far off.
- Told to wait, and then forgotten by the player five lines later: they stay, and the page says so.

### Half a name, and a goodbye (evening 3, 31 December)

A rehearsal could not send "The Silent Ferryman" home. "Go home and rest", said to "the ferryman", was read as STAY, and the question whether they part (`companions-read.md`) was never asked: it took only the whole name.

- **Any part of a name** that nobody else here has will do, for both questions (`Escorted.isMeant`): their own names, the last word, a title ("Captain"). Two ferrymen here: only the whole name. A word that only describes ("silent") is no name.
- **A goodbye goes first.** The parting question is asked also about one who waits here already. YES parts them and ends the wait, whatever the stay question said. No prompt was changed.
- **Called in two sentences:** "Ferryman, on your feet! Come here, come to us!" brings one who waits next door. The first must begin or end with the name, the second must hold only the call.
- **"We go back to the ferryman"** walks to where he waits, if no other in the story ends in that word.

The saved pages 43, 44, 47 and 55 were read again by the code only; on page 44 he comes to the party, still Prone. The `stays` sets ask about the same people as before. Gemma was then asked the parting question on them, three times each (`spikes/half-a-name/goodbye.fsx`, 31 December). None failed: page 47 and the fork's page 55 YES, 6 of 6; page 37 ("go with Fenn") and page 55 ("come along with us") NO, 6 of 6; no answer below 0.998. Four lines of one story: no measure of other wordings.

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

## 5. Words that code cannot read

31 December. An outside reader put 75 lines through the code: the log was always sound, but code did not understand "we leave Hilde with the mule", "Magnus, wait here and shout if anyone comes", or, after a wait, "we all go to the mill". English has no end of these, so the code's lists do not grow. Code keeps its plain cases. About a companion (or somebody whom the party escorts) who is here, whom the line names and code has no answer for, one closed question is asked (`Interpret.staysHere`): GO, STAY or OTHER, in two orders. "All", "everyone" and "everybody" count as a name for somebody who waits here. Only STAY for one who is with the party, or GO for one who waits, with nine tenths of the odds in both orders, changes anything. Nobody is asked about in a fight or by a command.

Before any model run, the counts of code alone on the blind set showed 3 of the 16 `still-waits` lines wrong (ids and counts, no line read). Two were of `goesAlong`, the list for "Tobin goes down with us" and "everyone, let's go", which was right on one line. It is deleted: the question has its work. The marks below were not changed for it.

Also mended: whoever waits here does not count when the page asks if any member is still at the place; whoever joins anew has no old wait.

### Marks, written before any run

`stays` scores the state after the line, as play has it: code's cases, then the question. A line is right when that holds in all three repeats, and wrong when somebody is left or taken wrongly in any. The blind set has 90 lines by an agent that saw neither code nor question; the session that wrote the question has not read them. The tuning set may change the wording once or twice; the blind set is run once.

1. Somebody left behind whom nobody told to stay (`only-named`, 30 lines): 1 at most.
2. Somebody taken along who was to wait on (`still-waits`, 16 lines): 1 at most.
3. `told-to-stay` (24 lines): 19 right.
4. `comes-again` (20 lines): 16 right.
5. `moves --set staying`, ten items with and without the line about who was told to wait: with it, 5 of the 6 items on which the party goes are moved, and none of the 4 on which a hero stays.

If 1 or 2 fails, the question does not go in.

### Results, 31 December

Tuning set, one run, first wording but for the mend from the reader: 43 of 44. Blind set, run once, three repeats, all alike (`20261231-051529-582-stays-blind`); the last column is code alone, before the question:

| Mark | Allowed | Got | Code alone |
|---|---|---|---|
| 1. Left behind though nobody said so | 1 of 30 | 1 | 0 |
| 2. Taken along though told to wait | 1 of 16 | 1 (by code, with no question asked) | 1 |
| 3. Told to stay | 19 of 24 | 20 | 2 |
| 4. Comes along again | 16 of 20 | 20 | 2 |

The question is asked on 224 of 459 saved lines out of a fight with a companion there (since 20 December, `spikes/stays-582/count.fsx`), mostly of one person and in one order, for the first answer ends it.

### The question whether the party has gone

Mark 5 failed at the first run (`20261231-050147-582-moves-staying`): 0 of 6 pages on which the party goes were moved, with the line about who was told to wait or without it. So the fault is real, and the line did nothing. With somebody told to wait, the question now asks about the others by name: "is Mira or Bram still at the mill?" Without, its words are as they were. A second blind set of 20 items (12 go, 8 stay) by an agent that saw neither, marks before the run: 10 of 12 moved, and 1 of the 8 at most moved wrongly, each in the majority of three repeats.

Naming the others in the first question alone gave 2 of 6 (`-moves-staying-2`): the next one still said that "every member of the party is away", which is not so with Magnus there. With the names in all three questions: 5 of 6, and the 4 stays right (`-moves-staying-3`); the same items without a name for who waits: 0 of 6. The blind set, run once: 12 of 12 moved and 0 of 8 moved wrongly, in all three repeats (`-moves-staying-blind`).

### The fresh reader

Nine faults, proved with scripts before the model run. Eight are mended with a test. The first, STAY for a task done while the party is there too, is mended by the question's own words alone (it is OTHER), and its line was not put to the model. The others: a wait over with the page before still taken for one; "To Magnus!" as a walk, and a place whose name a companion shares; the map's button past a foe or a lock for a companion near by; a second act lost on a far journey that ends in his name; a wait told on the page of joining wiped; whoever waits on the way to a place made on that page passed by; a walk by a hidden way, or by one of two as short, taken for the way they went (now nobody is taken along whom code does not know they passed); "they went on without Magnus" on the way back to him.

After the reader, the last check found one more: "they leave Old Tam here for good" is a wait to code's own rule too, and it kept him waiting for ever, for whoever is away cannot part. Before a companion's wait is set, by code or by STAY, the parting question of #604 is asked now, and a yes sets none. The tuning lines of #604 that are about people (`spikes/stays-582/partings.fsx`): 3 of the 4 farewells are read as STAY, and all 4 part. The question took 0.16 to 0.43 seconds a line.
