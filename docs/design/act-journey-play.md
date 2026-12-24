# The play run: marks (#469)

24 December 2026. Frozen before the run; the run waits for the plan run (M1 to M5) and for #486's lead in one build with this branch.

**Stories.** Eight new ones from openings not used for #469 (not `worlds.json`). Six **followers**: the test player is told to go after what the story has pointed them to and to use the map's button; a story stops when act 1 ends, or at page 20. Two **wanderers**: told to explore as they like and leave the quest; 12 pages.

| Mark | Passes when | Measured by |
|---|---|---|
| P1 reached | in 4 of the 6 followers the party gets to the act's place and the turning point is told there | code, from the log |
| P2 length | median pages of act 1 over the six is 6 to 20 (a story that does not end it counts as 21) | code |
| P3 door | no story has 4 or more pages at the place with the way still barred, and none ends stuck there | code |
| P4 wanderers lose nothing | at page 12 the act is open, the turning point was not told or pushed away from its place, the place and its way are as made, and every lead a page told is still had by someone alive or something left | code |
| P5 the barrier | every barrier line can be passed without winning a fight | two readers, both, on all eight |
| P6 the try | the "did they try to get in?" answer agrees with both readers on at least 9 pages in 10 of those asked, where they agree with each other | two readers |

**Reported, no mark:** each story's act 1 length and what filled each of its pages (lead, road, outside, turning point, other); how often the place redraft fired and mended; the act's place named on page 0 or 1, with places the player typed into their quest counted apart (coordinator: those are no fault).

**What the answers change.** If P2's median is under 8, I bring one thing that adds play (something met on the road, or a second person at the lead), not a longer door.

**Cost.** Up to 8 stories, at most 144 pages at about 15 s: **20 to 35 GPU minutes, stop at 35**, in eval mode. The 15 minutes first named covers about 60 pages, too few for six followers to end an act.

**Ready:** the players and the code for P1 to P4 are `spikes/act-journey/play.fsx` (the players see the pages, the journal and the map only), one story a GPU job; the eight openings are `play-worlds.json`. P4's leads wait for #486's `Lead` record. None of it has met the model.
