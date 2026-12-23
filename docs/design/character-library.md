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
- `Talk` is how they talk, for when they are somebody the party meets (#331). It may be left out. No story reads it yet, and the form says so.
- `Portrait` is written by the app: the look, the pronouns and the art style that the picture beside the file (`<name>.png`) was drawn from.
- **No level, gear, coin or experience is in the file.** So no purse can go out of date when coins change (#329).
- The file's name is the character's id. Any name will do. A new character is never written over an old one (`tamsin-reed.json`, then `tamsin-reed-2.json`).

**A bad or old file** is listed on the library page with the reason, and skipped. It is never changed or deleted. A file that reads but breaks a rule (a score of
30, a skill the class does not have) is a character with something to mend: the page says what, and Edit mends it, and until then they cannot be brought into a story. **Edit writes the whole file again**: a field of your own in it, or a change made by hand while the form was open, is lost. A new field is an option, as in the story log, so older files go on reading.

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

## 4. People of the world: ticket #331

A library character comes into a story as a hero only. Ryan also asked for characters "to be available to the world"; that is #331. The form does not show it before a story
can bring them in, and an event type is hard to take out of the log once stories hold it.

**What there is to start from.** Commit `5f4fc320` holds a first try, taken out again: the form's list "Who may turn up", the event `GuestsInvited` on page 0, `World.Guests`, and
`CharacterLibrary.guest` with its checks. No prompt read it.

**What was found about putting them in through the quest brief (#222).** A brief's people join the arc's cast (`askedCast` in `Arc.fs`) and their line is used as their look
(`askedLook`), so no prompt text changes. But:

- A brief holds at most 3 people, with one short line each. A back story, a look and a way of talking do not fit in it.
- Without a brief nobody is added, because both functions read only `World.Brief`. A brief also needs a premise, a main quest and a place, so one cannot be made for the guests alone.
- What the arc writer reads changes, so it needs a check on the GPU.

**Agreed with #327.** Nobody is both a hero and a person of the world in one story, by the name test the brief uses (`StoryArc.sameName`; the first try used another). They need pronouns too (#311). The story's copy
never changes the file.

## 5. Where it is

| Part | Where |
|---|---|
| The shape, taking a hero from a story, the checks | `Core/CharacterLibrary.fs` (pure) |
| Files: list, keep, change, copy, delete, portraits in and out | `Engine/CharacterStore.fs` |
| `/api/characters` and `/character-files` (pictures only) | `Server/Characters.fs` |
| The page, and the new-story form's list | `web/src/characters.ts`, `web/src/wizard.ts` (its character card is the only form) |

A portrait is matched by what it was drawn from, the look and the style, as portraits already are in a story (#44). So the new-story form sends nothing about where a hero came from,
and a hero whose look was changed in the form is drawn again.
