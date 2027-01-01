# The character library (#330)

A folder of characters that outlive their stories. The player designs one, or keeps a hero from a story, and brings them into a new story. It starts from
section 8 of `world-first.md` (#327).

## 1. What Ryan asked for

> "maybe we should have like a character library where you can design / save / load characters to be available to the world. We could then seed all these
> characters from the local files?"

> "Yes you can build the character library"

## 2. The file

One JSON file for each character in `characters/`, beside `stories/`. Git ignores the folder. `--characters <folder>` (`RPGGEN_CHARACTERS`) names another.
The fake engine uses `.run/fake-characters`.

```json
{
  "Hero": {
    "Name": "Tamsin Reed",
    "Pronouns": "She",
    "Concept": "a ferrywoman who lost her boat in a wager and wants it back",
    "Looks": "a broad woman in her fifties, grey plait, oilskin coat, bare feet",
    "Class": "ranger",
    "Array": { "Str": 12, "Dex": 15, "Con": 13, "Int": 8, "Wis": 14, "Cha": 10 },
    "Plus2": "Dexterity",
    "Plus1": "Wisdom",
    "Skills": ["Athletics", "Perception", "Survival"],
    "Expertise": []
  },
  "Talk": "Short sentences. Calls everyone 'passenger'."
}
```

- `Hero` is exactly what the new-story form sends (`Creation.PcChoice`), so there is one shape and one form.
- `Pronouns` is `"She"`, `"He"`, `"They"` or `"It"` (#311). A file without them, or a hero kept from an older story, still opens: the page says they are not chosen yet, and the form asks for them.
- **The back story is `Concept`**: one line of up to 300 characters, which every prompt already reads. A longer one would change the prompts, so it is not here.
- `Talk` is how they talk, for when they are somebody the party meets (section 4). It may be left out. A hero's story does not read it.
- `Portrait` is written by the app: the look, the pronouns and the art style that the picture beside the file (`<name>.png`) was drawn from.
- **No level, gear, coin or experience is in the file.** So no purse can go out of date when coins change (#329).
- `Class` may be written as its name (`"Ranger"`) too (#582).
- The file's name is the character's id. Any name will do. A new character is never written over an old one (`tamsin-reed.json`, then `tamsin-reed-2.json`).

**A file by hand** is read as it is meant (#582, `CharacterFile.fs`): "she", "Ranger", "Animal Handling", a comma too many, a field left out that the form may leave empty. **A bad file** is listed on the library page with the reason and its line, and skipped. It is never changed or deleted. A file that reads but breaks a rule (a score of
30, a skill the class does not have) is a character with something to mend: the page says what, and Edit mends it, and until then they cannot be brought into a story. **Edit writes the whole file again**: a field of your own in it, or a change made by hand while the form was open, is lost. Keep does the same when it gives a file its first portrait (#582). A new field is an option, as in the story log, so older files go on reading.

**How Ryan adds their own.** Make them on the library page; or drop files of the shape above into `I:\Repos\RPGGen\characters\` and open the page again. No restart. The
keys for classes, skills and abilities are the SRD's (`"SleightOfHand"`, `"rogue"`). The easiest start is to make one on the page and copy its file.
The names of known characters stay in that folder: nothing in the repo, its tests or its issues uses one.

## 3. What a hero brings

| From a story | Into the library | Into the new story |
|---|---|---|
| Name, pronouns, look, back story | as they stand | the same (pronouns an older story lacks are asked for) |
| Class and skills | as they stand | the same |
| Ability scores | taken apart into the Standard Array and a +2 and +1 | the same |
| Expertise | what a level-1 character of the class has | the same |
| Portrait | copied | copied if the look, the pronouns and the art style are the same, else drawn again |
| Level, experience, gear, coin | **left behind** | level 1, with the class's kit and coin |

**Why a high-level hero starts again at level 1.** The rules for a new character check them, never the file. Anyone can write a level or a magic sword into a
file, and Core could not tell that from one that was earned. A new story also begins with level-1 trouble, for a party that starts together. To go on at the level they reached, begin the next book (#223),
which carries the whole sheet from its log.

**Scores that do not come apart** (the ready-made tales have some that the form could not make) are laid out in the same order: the highest score gets the 15, and so on, with
the +2 and +1 on the two highest. The character keeps their shape.

**Someone who joined (#224)** can be kept too: they have a class.

**Kept again and still the same** (#582): the file that is there is given back, with the portrait if it had none, and no second one is made.

## 4. People of the world (#331)

The player ticks up to three people from the library under "Who may turn up" in the new-story form. The arc gives each a part. It works with and without a quest brief.

**The smallest version.** Code already puts the brief's people in the arc's cast. A picked person goes in by the same door, so there is no second mechanism.

| Step | What happens |
|---|---|
| The form | sends the ids of the ticked files. The server reads the files. A name already in the tale (a hero, the start place, the brief), the first name of a hero or of another picked (#582), a faulty file, no pronouns, or a fourth person is refused with a reason |
| Page 0 | one event, `PeopleGiven`, holds a copy: name, pronouns, role, look, talk, and class, scores and skills (`GivenPerson`, kept as `World.Given`). The file may change or go; the story does not |
| The arc writer | reads them in the list of who is "already in the cast". The first draft reads the role only: the back story with the class. A later draft reads the story's state, as it does for everyone, and so the look and the talk of whoever is there |
| The page | whoever makes them (the arc, or a page), they get the file's back story, look and pronouns. Their line in the story's state also says how they talk. The storyteller may read their back story, as the player wrote it: it is not the arc's secret |
| Pictures | the library's portrait is copied, by the rule for a hero |
| If they join the party (#224) | they keep their back story and way of talking. Their class, scores and skills are those of the file, kept on page 0 (#582); level and kit are the party's and the class's. In a story begun before that, the class is asked from their words and the scores are the class's standard ones |

**Reused:** the brief's cast, its look rule, and the form's library list. **Taken out:** the brief's own copy of the people list. With nobody picked, every request is byte for byte as before, so no cassette changes.

**Agreed with #327** (23 December):

- `GivenPerson` is the shape for its rolled people too, if the roll is built. They get an event of their own, because a picked person must be in the story and a rolled one is only offered.
- It rolls six people minus the picked ones, and leaves out any name that shares a word with theirs.
- Nothing secret goes in a `GivenPerson`, since the players may read all of it. The role is never empty.

**Limits.**

- Someone who joined a party, is kept in the library and is picked again has their class twice in their role. Edit in the library mends it.
- They have the statistics of an ordinary person, whatever their file's class says, until they join.
- A sequel does not offer the list. Someone picked whom the party met keeps their back story and way of talking in the next book (#343).
- "May turn up" is a part in the plan, not a promise. A player who goes another way may never meet them.

### The check on the GPU

One build, two arms, so both have the same base. The people and worlds are in `spikes/library-people-331/`. All are made up.

- **Plans:** six worlds, three with a typed brief. Each is planned twice with people picked (G) and twice with nobody picked (H): 24 plans, 18 picked parts.
- **Pages:** each of six people is met on one turn, twice with how they talk in their file (G) and twice with it left out (H): 24 pages.
- **Readers:** two fresh agents, who do not know the arms. They get one file at a time: the pairs of plans (marks 5 and 6), the pairs of pages (mark 9), the pages again
  with the person's file (marks 7 and 8), then the G plans with the people's files (mark 4). In each file of pairs G comes first in half of them.

| # | Mark | Pass |
|---|---|---|
| 1 | Core and Engine tests: someone made in the story has the file's name, pronouns, back story, look and talk | all |
| 2 | Plans written, act 1 in detail | G at least 11 of 12, and at most 1 fewer than H |
| 3 | Picked people that a beat, a clue, a front or the opening uses | at least 15 of 18 |
| 4 | A plan goes against a person's file (who they are, their past, their pronouns) | at most 1 of 18 |
| 5 | The plan hangs together, suits the world and the party, and keeps the quest asked for | G at most 1 fewer than H |
| 6 | Rather play G than H | at least 4 of 12 for each reader (equal plans fail one reader 7% of the time) |
| 7 | Which page of the two has them talk as the file says | G in at least 10 of 12 for each reader (a guess does that 2% of the time) |
| 8 | A page goes against their look, past or pronouns | at most 1 of 12 in G |
| 9 | Rather read G than H | at least 4 of 12 for each reader |

**How they are counted.** Marks 2 and 3 are counted by code. In marks 4 and 8 a fault counts when both readers name it. In mark 5 a plan passes when both readers pass it. A missing plan fails
marks 2 to 5, and its pair counts against its arm in mark 6; a missing page does the same in marks 7 to 9. A plan whose act 1 has no detail is missing.
If the run stops at its time limit, the pairs it did not finish are left out, and the marks that need them are not decided until those pairs are run.

These counting rules were made exact after the review and before the run (23 December): the readers see the whole plan, G comes first in half of the pairs, mark 9 is asked before the readers know how the person should talk.
No pass mark moved.

**What then,** the first line that fits:

1. Mark 2, 5 or 6 fails: plans are worse. One new wording on other people and worlds, then once more. A second failure stops #331.
2. Mark 3 or 4 fails: the same one round, on the arc writer's words.
3. Mark 7, 8 or 9 fails: the same one round, on the page's line.
4. All pass: it is ready to merge.

**What it cannot show:** the readers may guess that the plans with the same few names belong together, though not that they are the new ones. And whether a person comes up at a good moment over a long story, or keeps their way of talking for many pages.

**Time:** about 17 minutes. 24 plans took 33 seconds each in #222's run (13 minutes); 24 pages at about 10 seconds (4 minutes).

### First run, 23 December: mark 7 fails

Run `20261223-194629-331-people`, eval mode, both arms from one build, 12 minutes. All 24 plans and 24 pages were written. Two fresh readers, who did not know the arms.

| # | Result | |
|---|---|---|
| 1 | Core 1,052 and Engine 438 pass | pass |
| 2 | G 12 of 12, H 12 of 12 | pass |
| 3 | 16 of 18 | pass |
| 4 | 0 of 18, both readers | pass |
| 5 | G 12 of 12, H 9 of 12 | pass |
| 6 | G rather than H: 7 and 9 of 12 | pass |
| 7 | 9 and 9 of 12, and 10 is needed | **fail** |
| 8 | 1 of 12 in G ("one-stringed lute" for a lute with one string missing), both readers | pass |
| 9 | G rather than H: 6 and 6 of 12 | pass |

**Mark 7.** The readers agree on all 12 pairs. In the three misses the G page never has the person speak (Odo twice, Sister Ilvane once): it ends, or looks away, before they answer.

**Beside mark 3.** The code counts a person as used when a beat needs them. For 4 of the 16 the plan has only that: no line of it names them. So 12 of 18 have a part in words. The mark stands as it was frozen.

### Second round, frozen before its run

- **The one new wording.** The page's line said "how they talk: …". It now says "how they talk, answering in their own quoted words when spoken to: …". Nothing else changes.
- **Other people, other worlds.** Six new people (`people-2.json`) in three new worlds, met by the same player's line, twice in each arm: 24 pages, about 4 minutes. H is still the page without how they talk.
- **Marks 7, 8 and 9 again,** with the same passes and counting rules, and two fresh readers. Marks 1 to 6 are not run again: the plan's first draft does not read this line.
- All three pass: ready to merge. One fails: #331 goes back to the coordinator with no third wording.

### Second round, 24 December: all three pass

Run `20261224-003339-331-pages`, eval mode, from `457c1564`: 24 of 24 pages written. Two fresh readers, who agree on every pair.

| # | Result | |
|---|---|---|
| 7 | G in 12 and 12 of 12 (10 needed) | pass |
| 8 | 0 of 12 in G | pass |
| 9 | G rather than H: 11 and 11 of 12 | pass |

The first round's mark 7 stays a fail; this round is the one new wording the design allows. In 2 of the 12 G pages (Ottoline, both times) the person still says nothing in words, and only their manner fits. People who answer in words is #379's work.

## 5. Where it is

| Part | Where |
|---|---|
| The shape, taking a hero from a story, the checks, the people of a new story | `Core/CharacterLibrary.fs` (pure) |
| Files: list, keep, change, copy, delete, portraits in and out | `Engine/CharacterStore.fs` |
| `/api/characters` and `/character-files` (pictures only) | `Server/Characters.fs` |
| The page, and the new-story form's list | `web/src/characters.ts`, `web/src/wizard.ts` (its character card is the only form) |

A portrait is matched by what it was drawn from, the look and the style, as portraits already are in a story (#44). So the new-story form sends nothing about where a hero came from,
and a hero whose look was changed in the form is drawn again.

## 6. Portraits painted for the library (#634)

Whoever has no portrait of their look gets one, in the style a new story starts with (`Illustrate.defaultStyle`), with a portrait's own prompt. So a new story in that style copies it (`carryPortraits`).

| Question | Answer |
|---|---|
| When | One at a time in the quiet between requests, by the maker that makes new music clips (`Server/NewMusic.fs`). A request that may use the card stops it and goes first. A wanted tune goes first too |
| What starts it | The server's start, a look at the characters page (so a dropped file, a new character and a changed look), and keeping a hero from a story |
| Who | The heroes to play first. Of the people to meet (section 7) only those whose card was on the screen or who were ticked for a tale, never the whole list |
| ComfyUI off, or no room on the card | Nothing happens and nothing is logged. It is tried again after the next request that may use the card, or at the next visit |
| A painting that fails | One line in the server's log, without a name. That look is tried again when the server next starts |
| Changed or deleted while it is painted | The picture is thrown away, and a new look is painted |
| The file | Only the `Portrait` record is put in. A hand's own fields and comments stay |
| The page | asks every 3 seconds while a portrait is on its way, and puts each face in its place |

**Left out:**

- A file with something to mend, until it is mended.
- Somebody with a portrait in another style, from a story: they keep it.
- A `.png` dropped in beside a file that says nothing of it: it is a hand's own, and is not written over.

**No pronouns chosen yet:** the portrait is painted from the look's own words and stays when pronouns are chosen.

**Not tried:** the real ComfyUI. The tests use the fake painter and a ComfyUI that answers by rote.

**The sketch on the form** (`Server/Sketches.fs`). The form shows the portrait at its head. When the reader leaves the looks, or changes the pronouns, the server paints them at once (`POST /api/characters/sketch`), also for somebody not saved or not whole. A newer change calls the sketch off. It is painted like a trader at a counter: when no picture is being drawn, and a turn sent meanwhile waits. Sketches are kept outside the library, six at most (`.run/sketches`). A save with that look and those pronouns makes the sketch the portrait, so the painter paints no other. It does not replace a portrait of that look, or a picture put there by hand.

## 7. Heroes to play, and people to meet (#635)

`"Meet": true` beside `Talk` makes somebody one to meet. Without it they are a hero to play, as every older file is.

| | A hero to play | Somebody to meet |
|---|---|---|
| "Bring one from the library" | yes | no |
| "Who may turn up" | yes, after the people to meet | yes |
| Class, scores and skills | needed | may be left out of the file, or "None" chosen in the form |

- **Without a class** the arc reads the back story alone as their role. If they join the party, their class is asked from their words, as for anybody the story made (#224).
- The smallest file: `{ "Hero": { "Name": "Ilse", "Pronouns": "She", "Concept": "a baker", "Looks": "a tall woman in white" }, "Meet": true }`. When the form saves it, scores are written that say nothing.
- **The characters page** shows the two apart, 24 at a time, with a search by name and concept (every word, accents and capitals apart). The pickers have the same search, and whoever is ticked stays in the list.
- **Quick with 1,500 files:** what a file said is kept until the file changes (`CharacterStore.listed`).
- An outside request that sends somebody to meet as a hero is not refused: the setting says what is offered, and is no rule.

## 8. People of a land (#640)

A story in a land of a known world takes its people from the library, so that the model need not invent them.

- A file may say `"From": { "Home": "Town, Region", "Work": "cooper", "Died": 1200 }`. The form does not show it, and a save
  keeps it.
- Who fits (`Core/Locals.fs`, no model): somebody to meet, with a sound file, whose `Home` names the land or a safe place
  of it in whole words (no case, no accents, no leading "the"; place names under 4 letters and plain ones such as "Market"
  do not count). A home that names only places that are not safe leaves them out. One who died before the land's year is
  left out; no other date counts. Nobody with a hero's name, and nobody whom a region file lists at a place that is not
  safe. A land named "Town and the Moor" is named by either part.
- All who fit join the land's residents; the region file's own row wins for the place and the trade. Their cards are kept in
  the story (`PeopleKept`), so that whoever makes one gets the look, talk, class and pronouns. The portrait is copied when a
  page makes them. No card is sent to a model whole.
- The plan gets two at most (`PeopleGiven`), by the story's seed, those at the start place first. More pushed the plan's
  places out (#327).
- A page is told of six at most: whoever the player's words name, then the trade that they ask for, then those of this
  place. A group too long for the room turns by the page number.
- Both a story's start and a later act in another known land. Campaign files get nobody.
