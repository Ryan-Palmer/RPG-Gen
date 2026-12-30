# Where is the thing, by the page?

You read pages of a storybook game. Each page answers what the player wrote. Under each page is a list of things. Say of each thing where it is **when the page ends, by the page's text alone**, as an ordinary reader would take it. "Before" says where it was as the page began.

For each thing, one line in your answer file, `id | answer | asked | words`:

- `answer`, one of:
  - `hero:<name>`: a hero has it now: in the hands, worn, carried, in a pack. Also when a hero lifted it to read or look at it and the page does not say that it was put back.
  - `lies`: it is there in the place, and no hero has it; also when a hero only touches, opens or looks at it where it lies, or a try to get it fails.
  - `person`: somebody who is not a hero has it.
  - `gone`: used up, broken, sunk, lost, or left behind.
  - `untold`: the page does not speak of this thing at all (nothing on the page can be it, by its name or by another word).
  - `unsure`: the page speaks of it and you cannot tell.
- `asked`: `take` if the player wrote that a hero takes, grabs, picks up, retrieves, pulls out or opens a hand for this thing; `leave` if the player wrote that a hero puts it down, throws it or leaves it; else `no`.
- `words`: at most twelve words of the page that show it, or `-`.

The heroes are the ones that the player writes for. Do not guess what the game's record holds. Read every page yourself; do not write a script that judges.
