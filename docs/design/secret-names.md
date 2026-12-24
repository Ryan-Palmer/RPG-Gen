# When a page gives away a secret name (#432)

24 Dec 2026. What the DM's arc makes stays hidden from the players until a page names it (#238, `PlayersView`).

## The fault

Any one word of the name was enough. A page said "the Saltmarsh guild", and the secret gang Saltmarsh Smugglers was open to the picture, the quill, the book and Ask the DM.
"Low angle looking up", from a picture's line, opened the Low Tide Wharf. "Heavy iron" opened the iron sentinel.

## The rule (`PlayersView.gives`)

| | Opens the name | Does not |
|---|---|---|
| Anything | the whole name, without its "the": "Slop-Bucket Alley" | one of its words in another name: "the Silver Scale guild" for the Gilded Scale |
| A person's last word | "the Sentinel" (the Silent Sentinel), "the ferryman" (Joss the ferryman), "a lone Silt-Walker" (the Silt-Walkers) | a word that is also in another person's name: "Vane", with a Silas Vane and a Captain Vane |
| A person's first name | "beside Silas" (Silas the Mute) | after "the", "a" or a word of place, or before another name: "the Saltmarsh guild", "back in Saltmarsh", "a weary Customs Watchman" |
| A place or a thing | "the Foundry", when no other place or thing ends in that word | "an old foundry" |

A name of three words or more counts in any case ("the wreckage of the Gull"); a shorter one only as it is written, for "at low tide" is not the Low Tide.

One rule serves every reader: `unrevealed` decides who is hidden, and the picture, the quill, the book, Ask the DM, the map, the Narrator and the Interpreter all read its answer. The same rule now decides
which facts, lore and quests the prompts leave out for a secret name in them (`namesHidden`), which words the look writer reads (`lookAsk`) and what the next book keeps back (`Sequel`). `named`, one word, stays
where someone known is meant: the player's words for a companion, a foe next door.

## Counts on the saved eval stories (no model; `spikes/secret-names-432/`)

52,842 pages. A secret counts once in each story; the party's own reach (been there, taken) is left out.

| | Secrets | Known, old rule | Known, new | Later | No longer | Earlier |
|---|---|---|---|---|---|---|
| People | 737 | 594 | 586 | 4 | 8 | 0 |
| Places | 1,295 | 651 | 623 | 10 | 46 | 29 |
| Things | 395 | 46 | 38 | 3 | 9 | 1 |

- **Both ways, read one by one** (63 no longer known, 17 later): 2 were honest names. "A Syndicate Scout" no longer opens the Saltmarsh Syndicate, and a page's own misprint ("the Guaded Niche") opens nothing.
  In the others a page used one of the words for something else. All 586 people are opened on the page where the old rule opened them, but for the 4 later ones, and there the page had meant others.
- **Earlier:** pages that wrote a long name in small letters ("the old ferry landing").
- **Facts, lore and quests left out of the prompts:** 1,328 lines, 1,686 before. 385 come back, nearly all with no secret in them ("a pile of loose rubble blocks the stairs"). 27 are newly left out, on 27 pages; each holds a name that is still secret.
- Both cassettes replay as they are.

## What it does not do

A page can still tell enough for a reader to guess. And a story that is already saved is read by the new rule too: a name that one shared word had opened closes again until a page gives it.
