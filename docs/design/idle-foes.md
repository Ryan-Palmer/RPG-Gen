# Hostile people who stand there and do nothing (#582)

31 December. **A count and advice; nothing is built.** Script: `spikes/idle-foes/count.fsx`, no model.

**In short.** Long stand-offs are rare: 31 of 632 scenes last ten pages or more. In only 8 of those 31 do the pages show a threat that never comes to anything, and in 6 of the 8 code bars the foe for its strength or for belonging to the plan. Batch 25's weaker stat blocks do not touch this. Two small changes in `Dangers` would.

## 1. The count

Every saved run since 24 December but the blind sets and the mechanics sheet, and the stories played by hand: 2,840 stories. Only the 29,553 pages count that were written since a foe can strike at all (#286); many runs go on from older stories. A **stay** is an unbroken run of pages on which one Hostile, living person is where the party is and no fight is on. Several builds and seeds play the same scene, so a **scene** (scenario and name) counts once, by its longest stay.

| Why nothing happens, on most of its pages | Scenes | 1-4 pages | 5-9 | 10 or more |
|---|---|---|---|---|
| A danger in play: warned, or about to strike | 205 | 183 | 21 | 1 |
| A danger just over | 98 | 44 | 46 | 8 |
| Asked about: the page shows no threat | 93 | 58 | 29 | 6 |
| One of the plan's own people | 90 | 66 | 20 | 4 |
| Too strong alone | 49 | 37 | 9 | 3 |
| A safe place | 27 | 14 | 10 | 3 |
| Too strong together | 17 | 16 | 1 | 0 |
| Beside one of the plan's people | 14 | 5 | 6 | 3 |
| One of the plan's people, and too strong | 10 | 6 | 1 | 3 |
| Prisoner, helpless, a fight lately, an open job, a hero down | 29 | 20 | 9 | 0 |
| **All** | **632** | **449** | **152** | **31** |

Many runs are short, so a stay that ends with its story is a lower bound. Some sets were written to have a stand-off, so the shares say more than the totals.

**Since 29 December** a foe who gives way goes off or stands down (#570). There "just over" keeps nobody for five pages any more. Nine scenes of ten pages or more are left, from six stories: six of the nine are the plan's people or stand beside them.

**The scout and the guard** of `real-dangers.md` section 14 are not kept back by the limit alone. The scout is one of the plan's own people. `Dangers.fair` bars every fight at a place where one of them is Hostile, whatever the strength.

## 2. What the pages say of them

The 31 long scenes, read by one reader (me):

| | Scenes |
|---|---|
| They talk, bargain or are frightened. Nothing is wrong | 11 |
| They threaten or attack, and nothing comes of it | 8, from 5 stories |
| The page has done with them: gone, beaten, or never spoken of again | 8 |
| They watch from afar. Nothing is wrong | 3 |
| No person at all: a pouch | 1 |

Of the 8 that threaten, 4 are the scout and the guard in two runs, and 2 more are alone too strong (a brown bear's block and a shadow's). The last 2 are from before #570.

## 3. Would batch 25 have caught them?

"A foe too strong comes weaker" (`Encounter.standIn`) works only when the *encounter budget* turns a foe away. For two heroes of level 1 that is 200 XP, or 150 at Normal, and half as much again once in a chapter. A danger may weigh 50. Everything between is made as it is and can never strike.

56 scenes have a foe that is alone too strong to strike. Batch 25 would have made 1 of them weaker in any case, and up to 18 at Normal once the chapter's one strong foe has come. 20 of the 56 are scouts of 100 XP, and the scout is itself the first stand-in for a person.

## 4. Advice

**1. A stray foe may weigh the party's whole Low budget, not half,** with the weights and the half for casters alone that `Menaces.limit` and `Menaces.weight` have for the plan's danger. One limit for both. By XP alone 49 of the 76 scenes with a page over the limit would then pass; fewer in truth, since the count leaves out the weights, the half for casters and the plan's own people. The price is known: a pair of fighters loses to one scout in 10 to 25% of fights and to a tough in 23 to 41%, by weapons alone (`real-dangers.md` section 5). Half was the coordinator's choice of 22 December for pairs, so this is a change of play.

**2. A foe who still may not strike is asked about too, and when the page shows a threat, it gives way.** All of it exists: the threat question, `GivingWay`, and `Reason.Elsewhere` ("no fair fight: they want something else here than a fight"). Only `standing` leaves such foes out. A person who is being spoken to stands down, any other goes off, and the page tells it. It is no clock: nothing happens until a page shows a threat, and a guard who only stands guard goes on standing. This is what ends the guard's twenty pages.

**The plan's own people** would by today's rule hold back and stay Hostile (`Yields.HoldsBack`). So the scout would be told as holding back, once, and stay. I would leave that: his part is written.

**Not advised: settling a foe whom the page has stopped naming.** After four pages without a word of them, 14 of 38 were spoken of again; after three, 26 of 69. So silence alone is wrong in more than a third. It would need one closed question, and does little harm today: such a foe joins the next fight there.

**Where:** both changes are in `Dangers.fs` (`fair`, `standing`, `after`).

**Not checked:** how often the threat question says yes for foes who are barred today, so how often change 2 would fire. That needs the model: 56 scenes, some two questions a page.
