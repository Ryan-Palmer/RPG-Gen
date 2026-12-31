# A bug read of the heroes before page one (#582)

31 December 2026. The character library and its files, the new-story form, the player's own heroes in a tale, a land and a campaign, a hero kept from a story, and the numbers of a level 1 to 5 sheet. Code, saved stories and a fake server: no model, no play, and the page's own code was read, not clicked through. `StartsTests` and `srd-audit.md` are not repeated.

## Checked

The scripts are in `spikes/read-heroes/`.

- **The sheet of each of the 12 classes, one build of each, made by the form's rules and raised to level 5** (`sheets.fsx`), read by eye against the SRD: scores, hit points, hit dice, Armour Class, saves, attack bonus and dice, spell attack and save DC, slots, uses, cantrips and prepared spells. One number differs, a cut listed already (`rules-cuts.md`, "a caster may know more"): a bard, cleric or druid at level 3, a wizard at 3 to 5 and a ranger at 5 know one spell more than the table's number.
- **11,823 heroes kept from the last page of a saved story and built again** (`kept.fsx`): each is a sound character. They are only 71 different heroes, for most runs have the same samples. 318 were at level 3 to 5. For 4,602 the form could have made the scores they began with, and every one of those comes back with them; the others are laid out in the same order, as `character-library.md` says. None of the heroes has other skills, Expertise, looks or back story than at the start, but for people who joined, who had no class then.
- **34 odd files** (`files.fsx`): fields missing, null or of the wrong kind, a comma too many, another text encoding, a level written in. One bad file never hides the others, and each that cannot be read has its reason. A level in a file is ignored. One file in an old Windows encoding is read with a broken letter in the name ("Zo�"), and nothing is said of it.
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

## To decide, worst for a player first

1. **A person of the talk about the tale may have a hero's first name** ("Tamsin Vole" beside Tamsin Reed). Only the whole name is refused there. The talk's people often come from the model, so a refusal would be for a name that the player did not choose.
2. **A hero may be called "You", "Everyone", "Nobody" or "The Party".** Only "Here" is refused.
3. **The reasons for an unreadable file are the parser's** ("Unknown case for union type RPGGen.Core.Skill: Animal Handling"). They name the field, in a programmer's words. A file with no `Concept` or `Expertise`, which the form may leave empty, or with `"she"`, cannot be read either, though such a file could be taken as it is meant.

## Traced and found right

- **Another level than the story wants cannot happen.** No tale, land or campaign asks for a level, and every hero begins at 1 with the class's kit and coin. The library page says so.
- **What a kept hero brings:** name, pronouns, look, back story, class, scores without what levels added, skills. Level, experience, gear, coin, wounds, conditions, spent slots and uses stay behind, by design.
- **The same hero twice in one party** is refused, and a copy ("Tamsin Reed (copy)") too, by the first name. "Old Meg (copy)", who has none, may come. "Zoë" and "Zoé" count as one name, since their ids are the same.
- **A hero who is somebody of a known land's list of people** takes that person's place there: the page is not offered them as a stranger.
- **Bringing somebody with something to mend** is refused with what it is. Pronouns that an older file lacks are asked for in the form.
