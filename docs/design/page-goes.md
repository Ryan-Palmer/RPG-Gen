# The party goes where the player's words send it (#589)

31 December 2026. Found by an evening of 75 pages played by hand: on 7 the page went somewhere and the log did not.

## Words that go, read by code (`PartyMove`)

| Words | Why the log stayed | Now |
|---|---|---|
| "We go back to X. ... every letter for Tolmond" | somebody here was named, so they might come along | "for", "about", "from" somebody and "somebody's" take nobody along |
| "We go back to X with the news. ... \"Now, the five gold?\"" | a question, but inside a quote | what is said aloud is not read as the going |
| "We light the lantern and go to X" | an act came first | a light, a pack or a cloak made ready can be done there |
| "down to A and out to B" | A was the only place read | they end at B |
| "lift the prisoner ... and lead him with us back to X" | not a verb of the party's own going | read when somebody is there whom code leads along (`Escorted.along`) |
| "asks at the inn for beds, and we go there" | "there" is no name | the one place that the words before it name |

"She takes the baker by the arm to the wall" still stays with the storyteller: one hero goes, and with a stranger.

Checked by code, no model: 342 lines of the evenings played by hand: 7 changed, all to where the words go. 4,115 lines of saved runs that name a
known place: none changed. The frozen trap lines (`spikes/walk-and-act-574`, `fresh-2`, `fresh-3`): 0 of 80 walk, as before.
These rules were made from the evening's own lines, so "7 of 7" is no measure of how often they catch a new one.
`spikes/page-goes/lines.fsx` lists where code goes with every saved line, for a before and an after.

## A job's place is near the one who asks (`RoadStep`)

The way to a new job's place was asked about with the words of the page it was made after. After a journey of two days, the wall in the town
came out at 10 miles. Now such a way is a short walk, and is asked about only when the job's own words tell of a distance
("two days' ride from here"), with those words. Ways already saved keep their length.

## "We are already there" (`AlreadyThere`)

- A foe on the way to a place where they have been is no bar, as on the map. One at the place itself is.
- "We are already at X, with somebody" is read by code.
- The DM's answer is checked: when it has them at a place where the log has not, and the player said or asked so, they are told where the
  log has them and how to put it right. No prompt changed.
