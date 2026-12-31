# A bug read of what changes a story's past or carries it on (#582)

**There is no way to change the difficulty in the middle of a story, and no way to bring in a new hero for a dead one**: no code, branch or ticket of either was found. So those two parts are decisions, below.

31 December 2026. Tearing out pages, another telling, the next book, the difficulty, and a new hero for a dead one. Code and saved stories only: no model and no play. The damaged files (`breakdowns.md`) and the web page were read by others and are left out.

## Checked over saved stories

`spikes/read-past/past.fsx` copies saved eval stories to a temporary folder, page by page, as the server stores them.

- **813 stories: five pages torn out, the same five stored again, and a fork at the page before them. No fault.** After the tear-out the pages and the world are those of the page before; after storing them again every file of the log is the same to the byte; the fork is the same story up to its page. The notebook and the plan's events (in 503 of them on the last five pages) and the chronicle (280) are the stories' own. No saved story has a deal or an answer at the table, so the script gave each page one of both, and a line for a picture and a reading: they go and come with their page too. The picture and sound files themselves were read in code only.
- **The same words, played again, give the same pages.** A new test tears five pages out of the recorded fight (`skirmish`) and plays their words from the stored story: the same dice, events and words. It is a check and never failed. It has no plot step, and it may turn red on a new recording that sends one request both before and after the cut: the replay then gives the first answer twice. Code's dice come from the story's seed and the page's number, and nothing in play reads the clock or an unseeded random number. In real play the model's words may differ.
- **2,337 stories closed by hand and a next book begun.** Its events make exactly its world, and no invariant breaks.

## Mended (the next book)

Each has a test that failed before it (`SequelTests`).

| What a player met | Cause | Mend |
|---|---|---|
| A week later, whole and rested, a hero was still "soaked", "exhausted" or "frightened"; a person who had run was still "fled", and so could not come to the party or start a scene | the tags that pages put on people went along, though those on places did not | those tags are left behind. Who is hidden outside the party stays so, and a foe keeps theirs: one who ran or is held is no danger yet |
| A weapon thrown on the last page stayed on the ground, a week's walk away | it comes back as the next page begins, and there is none | it is in hand again before the book is carried over |
| A villager who had fought with a boathook had bare hands | no page had named it, so it was left out as the arc's secret | it goes along with whoever holds it |

How often, by the page that brought it about, each page counted once however many runs play on from it: 83 pages had left a tag on a hero at the end of a story, 104 on somebody else who is no foe. A person's own weapon was left out in three books, two of them the same story. None ended on a throw.

**What the tag mend costs, and is not measured:** the next book's requests no longer have those tags. No recording covers a next book, so none turns red. Nobody is made with a tag, so all of them go, lasting ones too ("knows-the-gate-is-locked").

A fresh reader found that the first form of the tag mend made a prisoner or a foe who had run a danger again; a foe's tags stay now, with a test. A lasting change that only a tag tells ("branded") is lost with the rest, as one that only a description tells is (`sequel-books.md` section 7): the book's tale may still tell of it.

## To decide, worst for a player first

1. **The difficulty cannot be changed once a story has begun.** It is chosen in the wizard and stands in the header; a fork and the next book keep it. The least work is to offer it where a fork or a next book begins.
2. **A dead hero's place is filled only by somebody met in the story.** It is so by decision (`growth-read.md`, "Left as it is"); what is new here is the next book. A hero of the character library cannot come in, not in the middle and not with the next book: one who lives alone begins it alone. The next book's start could take one.
3. **What a page did to a thing stays on it:** a cloak is still "wet" and a lamp "lit" after the week (9 pages and 2). "Broken" and "empty" are the same kind of tag and do last, so the rule for people does not fit.
4. **Robbers who were paid ask again in the next book** (8 pages paid any), and somebody who would not join may be asked again. The second is as after a turn of the story.
5. **A fork of a fork is "..., another telling, another telling"**, and two forks of one story have the same title.
6. **A fork's DM screen has no times for the pages it was given:** `calls.jsonl` stays with the parent.

## Traced and found right

- **Tearing out:** the pictures, the reading, and the portraits and voices of people and looks that came with the page are deleted; those of kept pages stay. A drawing, a reading, a plot step or an answer still being made is waited for. Tearing out a book's last page opens the book again. If the last steps of the page before were never done, they are done before the next page.
- **Another telling:** the pages with their pictures, readings, portraits, voices, answers, deals, chronicle and notebook, and nothing of later pages. It has dice of its own.
- **The next book:** promises still owed, open quests, shops, companions, the map and its roads, the lands and their weather, foes already paid for. Side quests, events in the night, shut ways and the plan end with their book, as designed (`sequel-books.md`). Who was told to wait stays where they were and is no longer waiting: not in that list, read in code only, for no saved story ends with one. A dead hero's things stay with them (decided, `growth-read.md`).
