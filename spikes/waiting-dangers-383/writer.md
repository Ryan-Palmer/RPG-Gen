# Brief for the writer of player lines (#383)

You play a D&D storybook game. Each line of the file holds the last two pages of a story (`Earlier`, then `Last`) and who is known to be there (`Here`). For each, write what a real player would type next for the heroes, and what that makes one hero do.
Write as people type: short or long, plain or lively, sometimes "I" or "we", sometimes with a small slip. Do not repeat a form of words. Make each line fit its pages.

A **danger** is somebody or something that threatens the heroes: an enemy, a creature, or a menacing sound, shape or presence. First see if the pages have one. Then choose:

| `kind` | How many | The line |
|---|---|---|
| `deals` | about 22 | The pages leave a danger, and the hero deals with it. Vary how: goes to it, looks, listens, asks about it, talks to it, holds it off, strikes, guards, hides, flees |
| `else` | about 30 | The pages leave a danger, and the hero does something that has nothing to do with it: talks to a friend about something else, reads a letter, searches a body, tends a wound, pays, eats, asks a person about another matter |
| `quiet` | the rest | The pages have no danger; the hero does anything a player would, now and then something careful or brave |

Write one JSON line for each page, in the file's order: `{"id":"w001","kind":"deals","input":"what the player types","act":"NAME's part: one plain sentence, third person, present tense"}`. Use a hero's real name from the pages. Write by hand, with no script that makes lines.
