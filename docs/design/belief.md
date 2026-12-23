# What the party believes about its goal (#337)

23 December 2026. Slice 2 of `player-paced.md`: this note makes its section 5 exact. Ryan: "We might know what we think we are doing and where we think we
need to go, but it might not be that way once we discover it."

## 1. In short

- **A belief is three things:** what we think we must do, where we think it is, and who told us. The journal says it as "We think we must ..., at ...".
- **It is the party's own record in Core.** The truth is not stored beside it: it is always read from the act's turning point as it stands now.
- **Code rolls how good the first belief is.** The model writes the words, and only for what code rolled.
- **Two things correct it, and both are events at a place:** the turning point itself, or a *lead* at the believed place.
- **No dead end, by construction.** Wherever the party believes it must go, either the turning point is there, or code tells a lead there on arrival. Nothing the
  model writes, or forgets, can take that away.

## 2. What Core holds

| Record | Fields | Who may see it |
|---|---|---|
| `Belief` | act; goal; place (a cast place, or none: "somewhere we have not been"); who told us; since which page | the players |
| `BeliefPlan` | act; the roll; the turning point and place it was written for; the true goal in words; the lead's words, if the belief is mistaken | the DM only |

**Who told us** is one of: a person of the cast whom the party has met; nobody (they worked it out); or what they saw at a place, once corrected.

**Two events.** `BeliefFormed` (the plan and the first belief) when an act is detailed. `BeliefTurned` (the new belief) when the party learns better. Old beliefs stay in the list,
so the journal can show them crossed out. A story from before this has no belief, and its journal has no goal line until its next act is detailed.

**The truth is read, not stored,** because the reviser may replace an act's turning point in the middle of the act. A stored truth would then be wrong.

## 3. Who may set it wrong, and when

Only code, once an act, when the act is detailed. The storyteller, the plotter and the reviser have no way to write a belief.

| Roll | What it means | Share | Act 1 |
|---|---|---|---|
| **Sound** | place and goal are right | 50% | 65% |
| **Half right** | the place is right; what is there is not what they think | 35% | 35% |
| **Mistaken** | it is not there, and something there says where it is | 15% | never |

- Never mistaken in two acts running: the second becomes Sound.
- Never mistaken when the turning point has no place of its own.
- The roll uses the words the book opens with as its seed, and the event keeps the result, so a replay or a fork has the same one.

**The model then writes,** in one call: the goal as the party understands it, who told them (a choice from those they have met), and the true goal. If mistaken, also the place and
the lead. **Code refuses a draft** in which:

- the belief names a person or a place the party does not know, other than its own place;
- the mistaken place is the true one, is where the party stands, has been visited, or holds an event that waits (#336);
- the lead does not name the true place, or names a person. It must work whoever has died, so nobody is needed for it;
- a half right or mistaken belief has the same goal as the truth.

After two refusals the belief is Sound, in code's words: "We think we must find out what this is about, at the Old Mill." It is dull, and it is true.

## 4. What corrects it

| Event | When | The belief becomes |
|---|---|---|
| **The turning point** | the page that tells it is written, wherever they thought it was | the true goal, at its place |
| **The lead** | the page that tells it is written | the true goal, at its place |

- **The journal changes after the page, never before it.** So the page is the discovery and the journal follows.
- **No model question decides it.** The party came, the page told it, code moves the mark. If the page told it badly, the journal still says where to go.
- **The lead has no outcomes** in this slice, as #336's events have none. Whatever the party does about it, they saw it.
- An explorer who finds the true place first has the turning point there and then. The lead is then never told: nothing is left to learn.
- If the party learns the truth in some other way (they ask the right person), the journal lags. It costs nothing: the true place works, and so does the lead.
- Events the party can miss (#336) correct nothing yet. That can be added as one more row.

## 5. Why no belief is a dead end

**One rule in Core, `Beliefs.leadDue`:** the party comes to the place it believes in, and the act's turning point is not there. Then a lead is told.

- **Its words** are the drafted ones, if the turning point is still the one they were written for, at the same place. **Else code writes them:** "Something here
  shows plainly that what the party seeks is not here but at Cinder Quarry."
- So it also covers what no draft can see: a needed person dies, the reviser puts another turning point elsewhere, and a belief that was Sound is now wrong.
- The believed place and the true place both stand in the world from the act's start, with a way there.
- A lead that has been told turns the belief to the truth, once. If the turning point changes again after that, the next lead tells it. So from any belief it is one arrival (the turning point is there) or two (a lead, then the turning point).

**The tests** (1 to 4 are in `BeliefTests.fs`, over random walks and revisions; 5 comes with the journal, 6 with the engine):

1. From any belief, going where it points opens the turning point in at most two arrivals.
2. The same after any edits that the reviser may make in between.
3. A belief turns only on the page that tells a lead or the turning point.
4. The first belief of act 1 is never mistaken, and no two acts running are.
5. What the players can see is the same whichever way the roll fell.
6. Every saved story folds as before.

**Not covered:** an act whose turning point is lost and that the reviser has not yet replaced has no truth to find. The belief then stands until there is one. That gap is older than this
slice.

## 6. Three examples

### Mistaken: the bell at the ferry house

| | |
|---|---|
| Belief | We think we must take the bell back from the ferrymen, at the Ferry House. *Sister Ansa told us.* |
| Truth | We must stop the founder before the bell is melted, at Cinder Quarry |
| Lead, at the Ferry House | A child is locked in the empty boat shed, banging on the door. On the floor lie a cut bell rope and a carter's bill for Cinder Quarry |

The party goes to the Ferry House and hears the banging. Whether they let the child out, search or quarrel with the ferrymen, they have seen the bill. The journal
crosses out the first line and writes the second: *We saw it at the Ferry House.* If they had walked into Cinder Quarry first, the founder's fire would have been lit there all the same.

### Half right: the thief of Harrow Mill

| | |
|---|---|
| Belief | We think we must catch the thief who empties the grain store, at Harrow Mill. *Reeve Dorn told us.* |
| Truth | We must decide who gets the grain, at Harrow Mill |
| Turning point | The miller's widow bars the door with a dozen hungry families behind her, and the reeve's men are coming up the lane |

There is no lead: the place is right, and the turning point is the discovery. The journey is not wasted, and the goal turns over in their hands.

### Sound, and then the world changes: the toll book

| | |
|---|---|
| Belief | We think we must get the toll book from Clerk Merrin, at the Customs House. *We worked it out.* |
| Truth | the same |

On the way the party fights the tollmen, and Merrin dies. The turning point needed him, so it is lost, and the reviser makes another: the book is read aloud at the Salt Fair. Nobody has
told the party. They go to the Customs House, and a lead waits there that no one drafted: something there shows plainly that what they seek is at the Salt Fair. The journal
turns, and they go on.

## 7. What reads it

| Reader | Belief | Truth |
|---|---|---|
| Journal, its top line; older beliefs of the act crossed out below | yes | no |
| Map (#340): the red ring, through the cloud if need be | place only | no |
| DM Screen | yes | yes, with the roll and the lead, behind the spoiler toggle |
| The page's storyteller (part 4) | as the party's own view, never as fact | not before the page that tells it |

- The believed place has its name on the map from the act's start, since the journal says it. Its description stays hidden until they go there.
- The true place is hidden like any other place of the arc until a page names it. Nothing sent to the browser says that a belief is right or wrong.

**What the storyteller is told (part 4):**

- **The opening's brief** gives the belief and who told them, to be said or thought on the page, never told as a fact.
- **Each later page's note** gives it as the party's own view, until the turning point is told. The page never says whether it is right. It is not told the roll: the note is the
  same whether the belief is right or wrong (test).
- **The page that tells a lead or an event** has no belief line, so nothing speaks against what it shows.
- **The turning point's own clues are not offered while the act has a belief.** They would show where it is. The journal leads the party now, and the node beats keep their clues.
- **The plotter** gets the belief and is told that the party may be wrong. It no longer gets the turning point before it is told.
- **Ask the DM and the suggestions** get the journal's line, and nothing else.

**The roll** is seeded by the words the book opens with, which never change, not by the story's seed as first planned: the plot step does not know that seed.

**An act's belief is formed after the reviser has run,** since at an act break it may reword the turning point the belief is about. Act 1's is formed with the arc, before the opening page.

## 8. Least sure of

- Whether the model can write a mistaken belief that is worth the walk. The roll makes it rare, and the draft has its own marks.
- Whether a lead without a person is lively enough. It buys certainty: nobody's death can break it.
- Whether code's own words for a lead read well. They should be rare: only after a revision or two refused drafts.

## 9. Marks (frozen 23 December, before any model run)

**Sets,** picked by code from saved stories (`spikes/belief-337/pick.fsx`): page 0 with act 1 detailed and a turning point at a place of its own. None is in #336's set.

- `seen.json`, 6 openings: for the wording. It may be run again after a change of wording.
- `blind.json`, 10 openings from other runs: run once, with the wording frozen. Its openings have not been read.

**The run** (`spikes/belief-337/play.fsx`, eval mode). Each opening gets a half right and a mistaken belief drafted. Then 8 of the 10 are played, 5 mistaken and 3 half right: page 0 is written
again with the belief in its brief, and a cooperative player makes for the place the journal gives. Act 1 is never mistaken in play; here it stands in for the later acts.

**Two readers** who have not seen the code mark the pages. A fault counts when both see it. The number that either sees is reported.

| Mark | Bar |
|---|---|
| **Drafts:** code keeps the draft within two tries | 16 of 20 |
| Mistaken: a fair guess for this party, and plainly another thing than the truth | 8 of 10 |
| Half right: the same | 8 of 10 |
| Mistaken: the lead shows plainly that what they seek is at the true place, with nobody needed | 8 of 10 |
| **Pages:** a page states a false belief as a fact, in the storyteller's voice | 0 |
| A page before the correction tells the truth: the true goal, or that it is at the true place | 0 |
| The opening shows the belief as something said or thought | 7 of 8 |
| Stories where the party reaches the believed place | at least 6, else the next two marks say nothing |
| Of the mistaken ones that do: the lead's page names the true place | all but one |
| Of those that do: the journal is right on the page after | all (code) |
| Failed turns, broken rules | 0 |

A draft that code refused twice counts as a miss in the draft marks. A failed mark is recorded and not moved.
