# A beaten foe who is back (#537)

27 Dec. First step, no GPU. Scripts, the readers' brief: `spikes/dead-foe-537/`. **It is rare: 5 foes of 335. The worst kind, a band held as one body, has no cure here. The one cure built is one word in
the state: "(dead)" beside somebody killed in another place.**

## The count

370 of 426 saved runs can be read by this build: 497 different foes killed, 335 with a page after it. No op or event ever gave one of them life again. 249 later pages make a
namesake or name the dead one while nobody living has that name. Three blind readers judged a third each; I read all 19 pages they called "acts" or "unsure".

**5 foes of 335 come back, on 14 pages** (one more, a "Rising Skeleton", was another skeleton).
The rules held each time: every blow or contest aimed at the dead was refused, and no dice were rolled. So a stricter rule for targets would cure nothing.

| Foe | Pages | Dead in the state | What the page's notes said | Who brings them back |
|---|---|---|---|---|
| Silt-Stalkers (339b) | 6 | yes | DEAD | The words: the rest of a band fight on |
| The Sallow Crew (393) | 4 | yes | DEAD | The words: the rest of a band fight on |
| Slithering Mass (arc-soak) | 2 | yes | DEAD | The words; the player's line treats it as alive |
| Knife Bandit (210) | 1 | yes, elsewhere | **the name, with no mark** | The plan has a hero strike him, though the party had left |
| **The Iron Sentry** (435) | 1, then 3 more | yes, elsewhere | **the name, with no mark** | **An op makes a new "The Iron Sentry"** |

`rehearsal-test.md` said that the Sentry rose "in the text only". That was wrong: page 21's log makes a second one.

## The two causes

**1. A band held as one body.** "The Sallow Crew" is one character with 4 HP. One blow kills it, but the page says only that "a member" was struck. The rest come on for 4 and 6 pages, and the heroes'
blows are refused ("there is no crew here to attack"). This is the worst to play. About 5 of 463 killed foes were such bands, and 2 of them fought on.
Both runs are older than #400 (in v2 since 25 Dec, 12:36). Since then code itself ends that page with "The Sallow Crew is dead." No band has been killed in a saved run known to have it, so whether that is enough is not known.
One sign against: the notes of Silt-Stalkers page 7 already said "Silt-Stalkers is already dead", and the page has them fight on.

**2. A body in another place has no mark.** The state writes DEAD beside a body where the party is. For other places it lists names only: "people: Iron Sentry". 369 different pages were written with such a line;
two brought the dead one back.

In the runs that we know had #400 there are only 18 beaten foes with a later page, and one came back: the Sentry. Slithering Mass is one case, from a run whose player is told to be chaotic.

## The cure

- **Built** on `claude/dead-foe-537`: "people: Iron Sentry [iron-sentry] (dead)". The Interpreter, Resolver and Narrator all read this list, and the notebook, arc and night steps too. One test, on both views. Both recordings still replay, and all unit tests pass.
  The mark gives nothing away: of 462 saved deaths of others, none happened out of the party's sight.
- **Not a ban on the name.** Code refuses a dead one's name only on a round page (#220, #524). Of the 9 namesakes made off a round page, 6 are plainly another of the kind ("a second skeleton"), 2 are unclear and 1 is the Sentry. A ban would refuse six good foes to stop one.
- **Nothing for bands now.** To make several bodies of one is a feature, for five foes. Look again if a band killed since #400 fights on.

**#399** (`31c363dad`, read): no clash. It changes neither this list nor the making of characters, only pages of a running fight.

## Marks (set 27 Dec, before the run)

At 2 pages in 369, whole stories cannot show it: that takes thousands of pages. So one saved page, asked again and again: the Sentry's page 21, its Resolver step 20 times without the mark and 20 with it, by turns, on the page's own dice (`sentry.fsx`).

| | Mark | Needed |
|---|---|---|
| 1 | Without the mark, the Sentry comes back | at least 5 of 20, or the test says nothing |
| 2 | With it | at most half as often |
| 3 | Orders refused in the first answer, and failed calls | no more than without |

"Comes back": the answer that stands makes a new Iron Sentry (code counts), or its beat has the Sentry act or stand up. Two readers judge each beat without knowing the arm (`sentry-reader.md`), a third where they differ.
If mark 1 fails, the coordinator takes the mark as a plain fact, with the run cited. About 5 GPU minutes.

## Limits

- The totals 497, 463 and 462 come from three scripts that drop copied stories in different ways.
- 56 runs cannot be read by this build. The players are bots.
- Each page had one reader. A dead foe told only as "it", or whose name a living one shares, is not seen.
- Foes who fled, gave up or were knocked out are not counted: only the dead. No saved foe is Down on a later page.
- Bands are counted by the words of their name and look, then by reading.
