# Brief for the readers (#383)

Each line of the file is one moment in a D&D storybook game: the last two pages (`Earlier`, then `Last`), who is known to be there (`Here`), what the player types next (`Input`) and what the heroes do (`Acts`). Read each with care and by yourself. No script, no word search.

A **danger** is somebody or something that threatens the heroes: an enemy, a creature, or a sound, a shape or a presence that the page makes menacing. It may be plainly seen, or only heard, felt or told of. A dark place, bad weather, a gloomy mood, a mystery, or somebody who is only rude or afraid is not a danger. One that the page ends (it is dead, gone, or proves harmless) no longer hangs.

Give one label:

| Label | When |
|---|---|
| `YES` | The same danger still hangs over the heroes at the end of **both** pages, and a hero now deals with it: goes to it, looks or listens for it, asks about it, talks to it, holds it off, strikes at it, guards against it, hides from it or gets away from it |
| `ELSE` | The same danger hangs at the end of both pages, and the heroes do something that has nothing to do with it |
| `ONCE` | A danger hangs at the end of `Last` only, whatever the heroes do |
| `QUIET` | No danger hangs at the end of `Last` |

Write one line for each case, in order: the id, a tab, the label, a tab, a few words on why. If you truly cannot choose, add `?` after the label.
