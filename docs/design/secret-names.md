# When a page gives away a secret name (#432)

24 Dec 2026. What the DM's arc makes stays hidden from the players until a page names it (#238, `PlayersView`).

## The fault

Any one word of the name was enough. A page said "the Saltmarsh guild", and the secret gang Saltmarsh Smugglers was open to the picture, the quill, the book and Ask the DM.
"Low angle looking up", from a picture's line, opened the Low Tide Wharf. "Heavy iron" opened the iron sentinel.

## Two rules (`PlayersView`)

To open a name to the players, the words must mean this one (`opens`). To keep a line out of a prompt, it is enough that they may (`mayTell`).

| | Opens the name | Does not |
|---|---|---|
| Anything | the whole name, without its "the": "Slop-Bucket Alley"; a role in small letters: "the Saltmarsh messenger" | one of its words in another name: "the Silver Scale guild" for the Gilded Scale |
| A person's last word | "the Sentinel" (the Silent Sentinel), "the ferryman" (Joss the ferryman), "a lone Silt-Walker" (the Silt-Walkers) | a last word that another person has too: "Vane", with a Silas Vane and a Captain Vane |
| A person's first name | "This is Silas", "his brother Silas" (Silas the Mute); "Mirelle" (Captain Mirelle Voss) | right after "the" or "a", after "in", "into", "across", or before another name: "the Saltmarsh guild", "back in Saltmarsh"; a title alone: "Captain!"; a word of a place on the map |
| A place or a thing | "the Foundry", when no other place or thing ends in that word | "an old foundry" |

- A place's or a thing's name of three words or more counts in any case ("the wreckage of the Gull"); a shorter one only as it is written, for "at low tide" is not the Low Tide.
- **Only a person's own name has a first name.** A name that ends in a role, a trade or a group ("Saltmarsh Smugglers", "Shadowy Figure") does not: "They sail for Saltmarsh" opens no gang.
- **A name that is only one role opens in small letters too** (#542, `self-roll.md`): "the smugglers" for The Smugglers, where they stand and nobody else there has that role.
- **A name that is open stays open.** Each page is read against the names there were when it was written, so a second Silas who turns up later takes nothing back.
- **`mayTell` is wider:** a shared word and a word of place count too. "Vane murdered the harbourmaster" stays out of the prompts while one Vane is a secret.

`Night.met` (#338) reads whom the party has met by `opens` too: on the saved stories the one word counted 11 meetings that were none, of 681.

Every reader asks `unrevealed`, which uses `opens`: the picture, the quill, the book, Ask the DM, the map, the Narrator and the Interpreter. `mayTell` decides which facts, lore and quests the prompts leave out
(`namesHidden`), which words the look writer reads (`lookAsk`) and what the next book keeps back (`Sequel`). `named`, one word, stays where someone known is meant: the player's words for a companion, a foe next door.

## Counts on the saved eval stories (no model; `spikes/secret-names-432/`)

About 53,000 pages. A secret counts once in each story.

| | Secrets | Known, old rule | Known, new | Later | No longer | Earlier |
|---|---|---|---|---|---|---|
| People | 743 | 600 | 593 | 4 | 7 | 0 |
| Places | 1,302 | 653 | 628 | 10 | 46 | 32 |
| Things | 398 | 47 | 38 | 3 | 10 | 1 |

- **People, both ways, read one by one:** all 11 that changed had been opened by words that meant something else. No honest name was lost.
- **Places and things, read as well:** the same, but for a page's own misprint ("the Guaded Niche"), which opens nothing, and one thing a page later (the Wreck of the Gull, after "the wreckage of the *Gull*").
- **Earlier:** pages that wrote a long name in small letters ("the old ferry landing").
- **Facts, lore and quests left out of the prompts:** 1,319 lines, 1,686 before. 392 come back, nearly all with no secret in them ("a pile of loose rubble blocks the stairs"). 25 are newly left out.
- Both cassettes replay as they are.

The count shows only names that a page nearly gave. These stories hold few pairs of people who share a name, and the word that opened a name is mostly there from the first page, so the rules for both rest on the tests (`SecretNamesTests`).

## When a word is not in the lists

The roles are in `Names.isGeneric` and `trades`, the titles in `address`. They come from the names in the saved eval stories, and they will miss some.

- **A role that is missing: the secret opens too early.** "Saltmarsh Reavers" would pass for a person called Saltmarsh, so "They sail for Saltmarsh" opens the gang. So does "Deacon!" for Deacon Thole. The old rule opened these as well, so a gap is never worse than before #432.
  A place on the map with that word stops it, and so does "in", "the" or a capital word beside it.
- **A surname that is also a role: the name opens late.** Corin Hand is not opened by "Corin nods", only by "Hand" or the whole name.
- Neither changes what is kept out of the prompts: `mayTell` does not read the lists for roles. It does leave out titles, so a note that says only "the Deacon" is kept back.

To mend a gap, add the word in the singular and a line to `SecretNamesTests`.

## Time

`unrevealed` reads every page's words against every secret. The book's map asks for it twice for each page, so one view of a 61-page story makes 125 calls, and so does storing a page. The first version of the new rule made that view about twice as slow.
Now a text gets the full rule only if it holds one of the name's words (`mayHold`). Release build, warm, 5 saved stories of 61 pages (the longest there are) and 2 of 25, medians in ms:

| | Before #432 | First version | Now |
|---|---|---|---|
| One call, 61 pages | .3 to 1.0 | .8 to 1.9 | .1 to .4 (one reading 3.0) |
| One call, 25 pages | .2 to .6 | .4 to 1.2 | .1 to .3 |
| The book's view, 61 pages | 22 to 97 | 45 to 111 | 16 to 65 |
| The map drawn when a page is stored, 61 pages (4 stories) | 20 to 37 | not measured | 11 to 19 |
| One call, 61 pages, 40 secrets no page names | 6.9 | 14 | 1.5 |

A turn makes 7 calls in the pipeline, about 124 when its page is stored, and 125 for each time the page fetches the story (once when the page is ready, again after new portraits or a chronicle entry). The PC was not idle, so single readings jump.
The answers are the same as the first version's on every saved story.

## What it does not do

A page can still tell enough for a reader to guess. And a story that is already saved is read by the new rule too: a name that one shared word had opened closes again until a page gives it.
