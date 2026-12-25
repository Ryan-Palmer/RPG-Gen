# An act is a journey to a place (#469)

24 December 2026. Design and marks, written before any run; nothing is built. Ryan: "we should go to the place where the act happens" and "The acts will have a
narrative of a journey to a place / event and the world will inform and encourage the quest". Counts: `act-endings-count.md`: today the turning point is where the
act starts, was never made, or nothing told the party of it. This replaces `far-place.md`'s "the plan does not know of it".

## 1. What code decides

- **How far, rolled before the writer is asked**, so the story it writes fits the distance. Seeded by the world and the party. Stretches and miles are #348's (`Road.miles`).

  | | A road (4 to 10 miles, a journey) | Days (22 to 44 miles) |
  |---|---|---|
  | Act 1 | always | never |
  | Acts 2 and 3 | 2 in 3 | 1 in 3 |

  No "near": a walk is no journey and keeps #435's fault (coordinator, 24 December).
- **Which place is allowed:** a `Place` in the cast, not where the story starts, a different one for each act.
- **When it is made: when the act begins**, from where the party then stands, with a way and its miles. It uses `siteRoutes` and #335's line that adds the turning point's place (on `claude/events-336`); nothing else of that branch.
- **Acts 2 and 3:** all three places are named at page 0, and each is made only when its act begins. If the party already stands there, nothing is made or rolled again. The DM screen's log counts it.

- **Where the people it needs are made** (asked by #337): those nobody has met are made at its place, when the place is made, so that no clue takes them as a carrier at home. **To build before landing;**
  today's build makes them where the party is when the story first asks for them. No push while the party is elsewhere, however many clues are found.

## 2. What the arc writer is asked

One new field on each turning point, `Place`, and one line for each act, by its roll:

- `Place: the exact name of the Place in your Cast where it happens. A different one for each act, and never {start}.`
- `Act 1's place is half a day's road from {start}.` (days: "several days' journey from")

Code checks the three names. A bad one asks for the one redraft that the checks already use. **If it is still bad the arc is kept**, and that act derives its place as today. So no story loses its arc for this.
The turning point keeps the chosen place in one new optional field. Old stories have none, so they fold and play as before; no event is new. The cast stays at most eight, three of them now these places.

## 3. What the players see

- **The map:** nothing new. The place appears once a page names it, by name alone (its description is its name). The map then offers the journey if the way has 4 miles or more.
  Nothing marks it as the goal. The turning point's words and the cast's role never leave the server.
- **One map for the book, for now.** Each act adds its place when it begins. Ryan decided a map for each act (`map-acts.md`): when that is built, the same moment (the act begins, its place is made)
  can write `RegionOpened` for the new place and join it by one long road. Nothing stored here hinders that.
- **Who speaks of it** is 81bc27bb's: at least one clue that names the place early, three in all, self-healing. I give it the place's id and name.

## 4. The turn waits there

Today a turning point is told wherever its people are, or anywhere once pushed. Added: **not before the party stands at its place**, and arriving there opens it. The people it needs come with it, as after a push.
**Only while an open way leads there** (no locked or hidden exit); else the old rule, so no story waits at a place nobody can reach.
**Arrival alone opens it** (coordinator): the act's other events stay where they are and may be missed. A short act is the explorer's reward (`player-paced.md` section 5).

- The journey page moves the party, and code ends it at the place (47 of 48 pages ended there).
- **This line must not land before the clue that names the place.** Without it a story could wait for ever at a place nobody mentions.
- Old stories: unchanged. The line reads only the new field.

**How short act 1 can get.** When page 0 names the place: page 1 is the journey there (one page for 4 to 10 miles, unless the road stops them) and page 2 tells the turning point, so **act 1 can end on page 2 or 3.**
That is under ten pages by far. It follows from the code; no saved story has walked such a road, so there is no count of it.

*One cure, on paper, not built:* **the place must be entered.** Code makes it with an outer part (a gate shut, a crowd at the door, a crossing) and the turning point is inside. Getting in is ordinary play, with one of the act's other events standing
in the outer part, so the walk straight there meets it. A guess of 3 to 6 pages more, so perhaps page 8: better, and still short. Something waiting on the road would add only a page or two.

## 5. The run

**Sets**, listed in `spikes/act-journey/draft.fsx` before any run (saved stories only hold the three sample worlds, so there are none to pick): 4 seen stories (the three samples and one typed brief)
for the wording; 20 blind, run once: new worlds and parties written by an agent that saw no code (`worlds.json`; coordinator, 24 December).
Head and new side by side on the same worlds, eval mode. Two readers who have not seen the code, blind to the arm.

| Mark | Bar |
|---|---|
| M1 code: plans kept within two tries | new at least head less 1, of 20 |
| M2 code: turning points with a good place (cast place, not the start, all three different) | at least 54 of 60; act 1 at least 18 of 20 |
| M3 readers, act 1: the place is really elsewhere than the start, half a day's road away, and the event can happen there | both pass at least 16 of 20 |
| M4 readers, each plan alone: hangs together | new at most 2 fewer than head (both readers pass) |
| M5 readers, opening pages in pairs: which is better, or no difference | pairs lost by both readers at most 2 more than pairs won by both |
| Made on page 0 with a way and its miles; told only at its place; acts 2 and 3; old stories | tests (acts 2 and 3 cannot be measured live: 3 acts of 991 ended) |

**GPU, an estimate from step 1's 10 s a spine and about 10 s a page:** wording 2 minutes, plans 8, opening pages 7: **17 minutes, stop at 25.** LM Studio only. Re-recording the two cassettes at landing is extra, about 8 minutes.

## 6. Least sure of

- Whether a place named at page 0 still fits act 3. The reviser can reword a turning point at an act break; it keeps the place.
- A short opening road may make the first act slower to start.

## 7. The redesign (24 December, after M3 and M4 failed)

This replaces §2, the "half a day's road" of §1 and the M3 and M4 of §5. Built; the rest of this page stands.

**Why.** M3 passed 7 of 20 and M4 fell from 17 to 10. Split by the setting of each world (an agent that saw no results): in the 9 shut-in worlds M4 fell from 7 to 3 and M3 passed 2;
in the 11 others M4 fell from 10 to 7, and in the 7 in open country M4 was about head's (6 to 5). **The setting is the main cause**: the distance was bent into worlds that have none. The reading "the changed request is the cause" was mostly wrong.

**The 3 open-country M3 failures** (both readers), and what mends each:

| World | What went wrong | Mend |
|---|---|---|
| w03, the cargo deck of a ship | the place was the ship itself | the second call is told never to take the start or a place that exists, and code refuses it; a ship is "one vessel", minutes away |
| w06, Cinder Gulch | the place was a saloon in the same town | the second call is told how far, for this act alone, after the event is planned; a town is its own answer, "across the town" |
| w12, a mine shaft landing | the place was further down the mine, not half a day's road off | a mine is "one building or vessel": another part of it, minutes away |

w03 and w12 were sorted as open country by the reader of the split and are one vessel and one mine; they count here as misses of that sorting too.

**The build.**

1. The spine is asked exactly as before #469.
2. **One closed question per story** (`surrounds`, three orders): one building or vessel (ONE), one town or city (CITY), open country (OPEN). No answer: open country, and the check log says so.
3. **One call per act, when it begins** (act 1: before page 0), for that act's turning point alone: Place, What moved there (same event, same people), Lead, Barrier. Refused: the start, a place that exists, another act's, one the opening names. One redraft; then the act has no place and is told as planned.
4. **The distance fits:** another part of it (no way measured, "a short walk"), across the town (1 mile), or a road or days as before.
5. The act's other events are written after the move, so they know where the turning point is. Stories drafted before this get no late place.

**New marks, frozen before the new blind set** (20 new worlds by a fresh agent that saw no code: 14 open country, 3 in one town, 3 shut in; shared with #486, whose marks are its own).
Head (v2) and new on the same worlds, the whole opening as play writes it; acts 2 and 3 are asked for their place early, in the script, with the opening page behind them. Two readers, blind to the arm.

| Mark | Bar |
|---|---|
| M0 code: the setting question against the author's own label for each world | at least 17 of 20; a shut-in world called open country, 0 of 3 |
| M1 code: plans kept within two tries | new at least head less 1, of 20 |
| M2 code: turning points with a good place (not the start, all three different) | at least 54 of 60; act 1 at least 18 of 20 |
| M3 readers, act 1: the place is as far as the setting allows, is not the start, and the event can happen there | both pass at least 16 of 20 |
| M4 readers, each plan alone (the new one with its moved events): hangs together | new at most 2 fewer than head |
| M5 readers, opening pages in pairs: which is better, or no difference | pairs lost by both at most 2 more than pairs won by both |

**GPU:** about 35 s a story for the new arm, about 25 s for head: **20 minutes, stop at 30**, in jobs of 10 minutes or less.

## 8. The tuning run (25 December, 00:00; 14 GPU minutes)

The 4 seen stories and 17 of the 20 used worlds (the last 3 did not fit the time). Plans: `spikes/act-journey/tune/`.

- **The second call works:** every act 1 has a place of its own away from the start; 62 of 63 acts have one (`w02` act 3 took another act's place twice).
- **A fault, fixed:** six worlds got names like "The Salted Cask [the-salted-cask]", copied from the state the call reads. Code now strips the id, before it checks the name.
- **Not always moved:** in 2 acts the sentence still happens somewhere else (`w06` act 1, "collapses in The Saloon, claiming he saw ... at Hollow Pass"; `w09` act 3 names a spire while the place is a pass). Readers judge this in M3.
- **The setting question is not good enough:** 10 of 17 on the used worlds by the sorter's labels, and 8 of 17 with `w03` (a ship) and `w12` (a mine) counted as shut in, where 4 shut-in worlds were called open country and 2 a town.
  The seen four: 3 of 4. **M0 would fail.** The wording asks where the story goes, with the plan's throughline, and a plan written by the v2 request often does go out. Two other wordings are in `spikes/act-journey/surrounds.fsx`, not run.

## 9. The third form, and where it stops (25 December)

One field (`Place`, first) in the plan's request; how people get there is one closed question per place; the way in is asked when the act begins. The second call of §7 is gone. All 24 used stories, v2's plans of the same stories mixed in unmarked, two fresh readers, both must pass:

| Mark | Result | Bar |
|---|---|---|
| M3, act 1: as far as the setting allows, not the start, the event can happen there, the distance fits | 17 of 24 | at least 17: **holds** |
| M4, the plan hangs together | 13 of 24; v2 17 of 24 | within 2 of v2: **fails** |

**No blind set, and no fourth form** (coordinator). The smallest thing that holds, not built: v2's request unchanged; where the planned turning point of act 1 already names a place of the cast away from the start, arriving there opens it; elsewhere, today's way.
It changes no plan, so M4 holds by construction. In v2's 24 plans, code would find such a name in act 1's sentence in 7 (acts 2 and 3: 9 and 10); read by hand, only about 4 of the 7 happen at that place.
The form's code is on this branch (`claude/act-journey-469`), unmerged.

## 10. M4's noise (coordinator, 25 December; written before the readers)

Nobody knows what v2 scores against itself. So: a second draw of the same 24 worlds with v2's request, and a fresh pair of readers who judge all 72 plans (v2 first draw, v2 second draw, third form) on M4, mixed and unmarked. No build changes. **Today's result stays a fail; nothing below moves the mark.**

With A and B the two v2 draws and C the third form, each the count of worlds both readers pass, out of 24:

| Outcome | Meaning |
|---|---|
| the lower of A and B, less C, is 4 or more | the form is dead: the plans, not the draw. The fallback question comes back |
| not so, and A and B differ by 4 or more | M4 at 24 worlds could not decide this; a new test on unseen worlds, with a mark of the right size, is fair |
| neither | no clear answer: the numbers go to the coordinator to decide |

Also reported: the counts paired by world, and for the first reading's failures (11 of the third form's, 7 of v2's) one line each saying whether the place caused the fault or any plan could have it, and by setting.

## 11. M4's noise: the result (25 December)

Two fresh readers, 72 plans mixed and unmarked, both must pass (of 24 worlds):

| | both pass | reader C | reader D |
|---|---|---|---|
| v2, first draw | 18 | 21 | 18 |
| v2, second draw | 19 | 20 | 22 |
| third form | 16 | 17 | 17 |

**Outcome by §10: neither.** The third form is 2 below the lower v2 draw (not 4), and the two v2 draws differ by 1.
Paired by world: v2's draws differ from each other in 7 worlds (3 one way, 4 the other). Third against first draw: 2 worlds only the third passes, 4 only v2. Against the second: 3 and 6.
The same plans moved between reader pairs: the third form was 13 with the first pair and 16 with this one; v2's first draw 17 and 18.

| Setting (worlds) | v2 first | v2 second | third |
|---|---|---|---|
| shut in (12) | 9 | 11 | 7 |
| town (5) | 5 | 3 | 3 |
| open country (7) | 4 | 5 | 6 |

The third form is behind only where the story is shut in or in a town, and ahead in open country. Small counts.

**The first reading's failures**, sorted by me from the texts and the readers' reasons (not blind). "Place": the fault is that the acts were sent to places. "Plan": any form could have it.

| World (setting) | Fault | Kind |
|---|---|---|
| third: w19 (shut in) | a traveller is put in a cellar so that act 1 has a room to happen in | place |
| third: w02 (shut in) | each act is a new room with its own unrelated nuisance | place |
| third: compass (open) | each act is a new sight at a new place; they do not join | place |
| third: w14 (shut in) | the party is in a lift; the acts happen in the shaft and the lobby and do not move the escape | place |
| third: w05 (shut in) | puzzle rooms with no cause between them; the Architect of act 2 is nobody | plan |
| third: w10 (shut in) | the bell that is the deadline rings in act 2 | plan |
| third: w11 (shut in) | the story turns from escaping stories to a ledger of debts | plan |
| third: w09 (open) | the stones are never found | plan |
| third: w20 (town) | the stone that shines was never found | plan |
| third: w13 (town) | the brawl does not show where the deed is | plan |
| third: bell (town) | the funder is never shown | plan |
| v2: w19, w14 (shut in) | causes that do not join; people the ending needs are never set up | plan |
| v2: w05 (shut in) | the ending question is never reached | plan |
| v2: w09, w06 (open) | the stones are never sought; the dam falls by itself | plan |
| v2: compass, t-compass-short (open) | things that come from nowhere; no single cause | plan |

So 4 of the third form's 11 are the place's own, 3 of them in a shut-in story; v2 has none of that kind.

## 12. Can code know, before the plan, that the party is shut in? (marks written before the worlds exist)

**Saved stories come from 24 openings only** (10,684 page logs, 11 titles, mostly the three samples; 25 December). Every share of saved stories in this page and in `act-endings-count.md` is about those few worlds, not about what players make.

One closed question on the world and its start, before the plan: two answers, the party can leave and travel, or it is shut in (town and open country are treated alike).

- **Worlds:** about 75 new ones by a fresh author that sees no code, no wording and no used or unseen world, and is not told what is tested; about 20 where the heroes cannot simply leave, and some in between. 60 are drawn by seed.
- **Label:** two fresh readers, from the world and start alone. **Their rule: can the party set out on a journey today if it chooses to?** Yes: free. No: shut in. Judged as the start is described, not on what may happen later. Where they differ, the world is left out and counted.
- **Split:** 20 of the 60 tune the wording, 40 give the one run. If the 40 hold fewer than 10 shut-in worlds, more are drawn until they do.
- **Asked** in both orders (YES, NO); free only if both say YES. A split is shut in.

| Mark, on the 40 | Bar |
|---|---|
| shut-in worlds called free (the form that seems to harm them) | at most 1 in 10 of them |
| free worlds found | at least 24 of every 30 |

**GPU:** about 3 minutes, normal queue. Worlds used here are spent for the later test; the 20 unseen stay unread. A fail parks #469.

Fixed before any model call: the labels and draw are in `spikes/act-journey/shut/`. The model sees what the labellers saw (no premise or quest). YES or NO is the word with the higher odds, with no threshold; a split or a missing answer counts as shut in. Three wordings in `shut.fsx`, one of them asked the other way round ("is the party shut in?"), are tried on the 20 only; the best is run once on the 40. Worlds the labellers differ on shrink the 20 and the 40 and are not replaced. Misses allowed: the shut-in count divided by 10, rounded down. Free worlds to find: 80% of them, rounded up. A top-up takes the reserve in seed order until there are 10 shut-in ones; if it runs out, I say so.

**Tuning (19 agreed worlds, 6 shut in).** Chosen for the one run on the 40: `walk` (5 of 6 shut in caught, 13 of 13 free found). Others: `held` 5 and 12; `journey` 5 and 6; `leave` 6 and 6; `shut` 6 and 1; `out` 6 and 2. Logs `shut/tune-1.txt`, `tune-2.txt`. On the 40 (14 shut in, 26 free): at most 1 miss, at least 21 found.

## 13. The shut-in question: failed; #469 parked (25 December)

One run on the 40, wording `walk` (`shut/gate.txt`):

| Mark | Bar | Result |
|---|---|---|
| shut in called free | at most 1 of 14 | **3 of 14: failed** |
| free found | at least 21 of 26 | 25 of 26 |

The misses: a mine with the roof down across its only shaft (said free in both orders, odds 0.99), a museum behind shutters until morning (0.91), a parlour whose every door leads back (0.85 and 0.59). One free world was called shut in: a lighthouse whose causeway floods. No higher threshold on the odds would have saved the mine.

So code cannot know before the plan where this form is safe, and by the coordinator's rule #469 is parked. What stands: v2's plan is unchanged; no build changed after the third form's fail (§9, M4 13 of 24 against 17; §11, no clear answer on a second reading); the branch `claude/act-journey-469` is unmerged. The 75 worlds of this check are in `shut/worlds.json`; the 20 unseen are still unread.

## 14. Is there a set of worlds where code knows the party can travel? No, not a share that pays (25 December)

Read from the code on `origin/v2` (2f38ef2b). No GPU, no code.

| Way a story starts today | Does code know the party is free to travel? |
|---|---|
| A sample tale: three, written by hand (`Engine/Samples.fs`) | Could say: one field in each. All three starts read as free |
| The wizard, world typed by the player | No: typed text |
| The wizard, "Surprise me" | No: a model writes the world from one line, not the tables, and the player can change every field |
| The wizard with a quest brief or library people | No: the world is one of the two above |
| The next book (`Core/Sequel.fs`) | Partly: code adds a road from the last book's end, but a model names and describes the start; only the fallback inn is certain |
| A fork | No new plan |

**The roll tables (#364) do not start stories.** They give road journeys their events (`OnTheRoad`, used in play) and side jobs their places and troubles (`Places`, used in an eval; jobs are not yet in play). No world is rolled from them, and no world stores a setting.

So code could know it for three fixed worlds and, partly, for sequels. There is no way to roll fresh worlds for a last test: the only known ones are the three that every test has used. **No test is proposed. #469 goes to the Backlog, with this reason: nothing in today's ways to start a story tells code that the form is safe.** It could come back if stories are one day started from the tables, where a setting can be a field of a row.

**What a player gets today, in every world.** An act ends when its key event happens: after enough of the act's other discoveries the story is steered to that event, and the act turns once a page shows that it happened. The party does not have to travel to a set place for it, and if it waits somewhere they never go, after some turns it comes to them.

A caveat on that: in saved stories acts seldom ended (3 of 991 with 8 or more turn pages, `act-endings-count.md`, 24 December; the players were bots, and many stories are from older builds).
