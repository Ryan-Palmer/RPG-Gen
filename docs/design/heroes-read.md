# A bug read of the heroes before page one (#582)

31 December 2026. The character library and its files, the new-story form, the player's own heroes in a tale, a land and a campaign, a hero kept from a story, and the numbers of a level 1 to 5 sheet. Code, saved stories and a fake server: no model, no play, and the page's own code was read first and clicked through later (below). `StartsTests` and `srd-audit.md` are not repeated.

## Checked

The scripts are in `spikes/read-heroes/`.

- **The sheet of each of the 12 classes, one build of each, made by the form's rules and raised to level 5** (`sheets.fsx`), read by eye against the SRD: scores, hit points, hit dice, Armour Class, saves, attack bonus and dice, spell attack and save DC, slots, uses, cantrips and prepared spells. One number differs, a cut listed already (`rules-cuts.md`, "a caster may know more"): a bard, cleric or druid at level 3, a wizard at 3 to 5 and a ranger at 5 know one spell more than the table's number.
- **11,823 heroes kept from the last page of a saved story and built again** (`kept.fsx`): each is a sound character. They are only 71 different heroes, for most runs have the same samples. 318 were at level 3 to 5. For 4,602 the form could have made the scores they began with, and every one of those comes back with them; the others are laid out in the same order, as `character-library.md` says. None of the heroes has other skills, Expertise, looks or back story than at the start, but for people who joined, who had no class then.
- **34 odd files** (`files.fsx`): fields missing, null or of the wrong kind, a comma too many, another text encoding, a level written in. One bad file never hides the others, and each that cannot be read has its reason. A level in a file is ignored.
- **Over HTTP, on the fake server:** files with `#`, `%`, `+`, dots and accents in their names are changed, copied and deleted; two library heroes begin a tale, our campaign and a land.
- **A world and heroes made from a line of words** ("Surprise me"): read, not run. The answer has the form's own shape, Core checks it, and the form is filled and checked again. What the form cannot hold (scores that are not the array, a skill off the list) falls back without a word, as its comment says.
- The player's own files (a copy, counted only): 36, all sound.

## Mended

Each has a test, and each row failed before its mend; The Raven was seen to pass in `names.fsx`, and Mad Jack was not tried by himself. A fresh reader found the last row, The Raven, and that a hero made in the library was still kept twice.

| What a player met | Mend |
|---|---|
| In a world of their own, a hero could have the name of the place where the tale begins, so "we go to Mill Ford" was either. A ready tale refused it already | refused, with a reason that asks for another name |
| "Who may turn up" took somebody with a hero's first name ("Tamsin" beside Tamsin Reed), or two with one first name, though two heroes like that are refused; and "Raven" in a tale that begins in The Raven | refused, by the same rules, and beside the people of the talk about the tale too. A last name may be shared |
| Von Holt and Von Dorn, or Mad Jack and Mad Meg, "have one first name" | they have none, as Old Meg and Old Tam have none. "Van" and "Al" are first names too, so two of those are still refused |
| A file with `"Class": "Ranger"` was faulty, and Edit silently made a Barbarian of it | a class by its name is that class; the file is left as it is |
| Pressing "Keep in the character library" again, which the page offers once it is drawn again, made a second file of the same hero | the one there is given back, unless the hero, or their portrait, is another now. One without a picture is given the new one. So a hero made in the library, played and kept is one file. How they talk, which only the library has, stays |

## Decided, and mended (31 December, later)

Three things were left to decide. Each decision's test was seen to fail with its mend taken out.

| What a player met | Now |
|---|---|
| Somebody of the talk about the tale could have a hero's first name, and one with the whole name stopped the tale, though the model had picked the name | code gives them another first name from the name tables, in the whole brief, and so in the plan, without a word (`NewNames.brief`). The same for one called as somebody picked from the library or as a place is, and for a place called as a hero is. Only a name that the player typed in the talk is refused, with what to change; the page sends what was typed (`Said`). The heroes that "Roll a world" makes have names of their own by the same rule (`NewNames.world`) |
| A hero could be "You", "Everyone", "Nobody" or "The Party" | refused, with the reason (`Creation.isNoName`) |
| A file written by hand was refused for a missing `Concept`, "she" or a comma too many, in a programmer's words | read as it is meant (`CharacterFile.fs`): pronouns, skills and abilities as people write them, comments, commas, numbers in quotation marks, the old Windows encoding. What cannot be read is told with its line: `line 11: "juggling" is no skill` |

A second fresh reader found, and these are mended too, each with a test: one file with half a letter (`\ud83d`) hid the whole library, which was new; a place of the talk called as somebody picked from the library still stopped the tale; "Will the party" lost its "Will"; two of the talk's people with one first name got each other's; a typed "K'thar" was not seen as typed; and "Itō" was "it".

**Left as it is:**

- **A hero that "Roll a world" named, and somebody picked from the library afterwards with the same first name,** are refused, with what to change. The rolled hero is in the form in front of the player, and another name there without a word would surprise. Picked before the roll, nothing clashes.
- A name typed as another word ("Ruby", "Rose") counts as typed only with a capital, for a list of such names (`ordinary` in `NewNames.fs`).
- A name in capitals or small letters elsewhere in the brief is not replaced: the search in the text minds capitals.
- A place that is renamed gets one of the same names, which are people's.

**Clicked through** on the fake engine, at 1024 x 768 and as a phone (375 x 812), each at both: the library with a file by hand and one that cannot be read, Edit ("You" or "Everyone" refused, then saved), "Surprise me" with heroes brought from the library, and Keep. At one size: "Surprise me" with its own two and the talk with a clash of names, typed (refused) and not (another name in the saved story), at the desktop's; Copy, and Keep of a hero who is there already (still one file), on the phone. Nothing was wrong on the pages. Delete was not clicked.

## Traced and found right

- **Another level than the story wants cannot happen.** No tale, land or campaign asks for a level, and every hero begins at 1 with the class's kit and coin. The library page says so.
- **What a kept hero brings:** name, pronouns, look, back story, class, scores without what levels added, skills. Level, experience, gear, coin, wounds, conditions, spent slots and uses stay behind, by design.
- **The same hero twice in one party** is refused, and a copy ("Tamsin Reed (copy)") too, by the first name. "Old Meg (copy)", who has none, may come. "Zoë" and "Zoé" count as one name, since their ids are the same.
- **A hero who is somebody of a known land's list of people** takes that person's place there: the page is not offered them as a stranger.
- **Bringing somebody with something to mend** is refused with what it is. Pronouns that an older file lacks are asked for in the form.
