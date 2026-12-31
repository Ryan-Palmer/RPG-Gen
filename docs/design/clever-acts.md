# Clever acts pay off, and a won fight ends (#398, #401)

23 Dec. The design and its marks, before any code or run. Counts come from saved eval stories since 16 Dec: 266 stories, 1,127 round pages (`spikes/clever-acts-398/`, no model).

## 1. What the counts say

**Acts (#398).** Heroes won 293 checks and contests in fights. On the pages of 129 of them (44%) something other than a blow changed. By what the words ask for (sorted by keywords, so rough):

| Act | Won | Something changed | | Act | Won | Something changed |
|---|---|---|---|---|---|---|
| Shield, brace, take cover | 48 | 15 | | Search, snatch | 25 | 12 |
| Shove, trip, drive back | 46 | **7** | | Hold, pin | 25 | 22 |
| Find or make an opening | 35 | 14 | | Threaten, plead, shout | 20 | 15 |
| Tend | 33 | 24 | | Hide | 3 | 1 |
| Stand up, find footing | 30 | 8 | | Other | 28 | 11 |

- Holds and tending pay because code applies them. The rest is left to the Resolver, which gives nothing.
- A shove that pushes a foe away does nothing by design (`Rulings.contestCondition`). A shove rolled as plain Strength is not read at all (21 won).

**Decided fights (#401).** Playing each saved fight on 60 times, with every hero attacking, shows when it is won. The rule in section 3 fires in 72 of 259 fights. Of the 47 whose end is saved, 46 were not lost (42 won, 4 fled) and 1 was. The rounds after it fired come to 171.

It finds all 5 pages that both readers of #357 called decided in fights the heroes won. **But 10 of the readers' 13 fights were being lost, not won.** There the decided page is mostly the last hero's last stand.

## 2. A won act gives an edge (#398)

Code asks one closed question before the dice, as the rulings' questions do (#181): in both option orders, read from odds, and seeing only the act's one line. No current prompt or schema changes. The edge counts only if the roll is won.

| Answer | What the dice use | Ends |
|---|---|---|
| OPENING | The party's attacks on that foe have Advantage | After three more rounds |
| HINDER | That foe's attacks have Disadvantage | After three more rounds |
| GIVEUP | A foe at half health or less, or the last one left of several, makes the morale save we have (DC 10); if it fails, it runs or yields by its nature. Any foe told so has Disadvantage on its next attack. One that held is not asked again | The save is at the round's end; the Disadvantage goes when used, or after the next round |
| OTHER | Nothing; the Resolver tells it, as now | |

- **No question** where the rules already say what is won: tending, breaking free, a hold, a knock-down. A won **Stealth** roll is the SRD's Hide: attacks on the hero have Disadvantage and their next attack has Advantage, until they attack or the next round ends.
- **A shove away** (the contest question's PUSH): the foe goes from Close to Near and is left open, as by OPENING. Our zones are too coarse for the SRD's five feet, so this is a house rule. Contests of plain Strength are read like Athletics.
- **Unclear odds:** HINDER; a failed call gives nothing. A typed `/check` is asked too (31 Dec), on code's own words ("Una makes an Intimidation check"), so nothing in them says what was tried: not yet measured with the model. **Which foe:** the contest's opponent, else the one whose name the act says most of, else the nearest. The Resolver may not add a condition to a foe that an act gave an edge on this page.
- **Edges do not add up:** one of each kind on a foe, and a new one only renews it.
- **Knocking a foe down stays the SRD's shove.** A plain check cannot do it, since an easy check would beat the contest.
- **Told:** as a fact in the act's own turn, to the Resolver and the Narrator. Stored as events, so tearing out a page works. The DM screen shows it.

## 3. A won fight ends on the page it is won (#401)

At a round's end code plays the fight on 60 times from its own dice stream, with every hero attacking. The fight is won when 9 in 10 tries are won with no more heroes down, **and** the foes together have half their hit points or fewer. Then each foe left does, at once, what its broken morale would make it do: run or yield. One held or helpless is taken (it yields). One that cannot run or yield (the undead, a beast with no way out) falls, unless it has more than half its HP: then the fight goes on (24 Dec, section 4). XP is paid as now. No dice are shown for it: the page is told "the fight is won: X falls".

- **A fight the party is losing is not ended by code.** The player can still run, yield or try something clever, and of 109 fights that looked 90% lost with code's own orders, 5 were won and 13 got away. Those endings belong to #396, #397 and #389.
- **A round that changed nothing** is flagged by Core (`Combat.stale`). What the next page then brings is text, so it belongs to #400's session.

## 4. Marks, frozen before any code

**By simulation** (Core only; levels 1 and 3; parties of 1, 2 and 3; Normal budget; acts at DC 15, DC 10 reported beside it):

- **S1** One hero using any one edge every round never loses fewer fights than attacking every round, by more than 3 points, in any cell.
- **S2** Nor fewer than the better of shove and grapple every round, by more than 3 points on average.
- **S3** One edge in round 1 loses at least 3 points fewer fights than a wasted round 1, on average.
- **S4** Where section 3 ends a fight, playing on would have been won at least 95% of the time.

**Result, scored once on fresh seeds (from 300001, 2,400 fights a cell; `spikes/clever-acts-398/marks-4.txt`): S1, S2 and S4 pass, S3 fails.**

| Edge | S1, at best (≤ 3) | S2 (≤ 3) | S3 (≥ 3) |
|---|---|---|---|
| Opening | −14.0 | 2.1 | 2.9 |
| Hinder | −13.7 | 2.5 | 2.5 |
| Give up | −14.0 | 2.3 | 1.2 |
| Hide | −14.0 | −0.7 | 1.4 |
| Push | −14.0 | 1.6 | 2.7 |
| All | | | **2.2** |

S4: 98.1% of 1,956 fights ended early would have been won. A blow in round 1 is worth 4.9 points, so an act that is tried (and won about half the time) gets back a little under half of it.

How it got there. Three earlier versions were scored on the way: S3 1.3 with S2 broken by give up (5.2), then 1.7 (3.9), then 1.6 with S2 held. Then, all on the seeds from 200001: edges for the whole fight (S3 2.2, hinder over S2 at 3.2), and a give up that also opens the foe (S3 2.7, but S2 3.6 to 3.8). The last breaks S2, so give up stays weak. **S3 at 3 needs give up over S2, or a Hide stronger than the SRD's.**

**Ryan accepts S3 as it is (23 Dec: "Yes, accept it").** It is an exception: the mark stays failed, and the edges are judged again in play-testing.

If S1 or S2 fails, the edge gets weaker; the mark stays.

**The question,** on a blind set of 60 acts written by a fresh agent that sees neither the prompt nor this page, run once:

- **Q1** At least 85% get the labelled answer. **Q2** At most 15% of the OTHER acts get an edge.

Seen runs (at most 3, to word the question; `20261224-012141-398-seen-1` is the first): Q1 76.7%, Q2 56.4%. Acts that only watch, study, get up or take something were read as an opening. The second wording names the roll and says that watching an enemy does nothing to it: Q1 87.5%, Q2 17.9% (`20261224-012400-398-seen-2`). The third says that an act to scare off or calm is "stop" and one that blocks or disarms is "weak", even when it also distracts. **The rule for the choice, set before the third run:** of the two wordings, the one with fewer wrong answers on the seen set goes to the blind set, as it is; on a tie, the second. The third: Q1 94.2%, Q2 10.3%, unclear 14.2% (`20261224-012518-398-seen-3`), 7 wrong against 15. **It is frozen here, and the blind set is run once with it.**

**Blind run (24 Dec, `20261224-012600-398-blind`, 60 acts x 3): Q1 97.8%, pass. Q2 8.9%, pass.** Unclear 3.3%. Every opening, hindrance and give up is right; 4 of 45 answers on two OTHER acts give an edge. The blind acts are easier in one way: each spells out its aim, and none holds two heroes' acts, against 26 of the 40 seen ones. Play often does, so expect it to be nearer the seen 94% and 10%. The blind set is spent.

**Live,** on a new frozen set of fights whose scripts try clever acts, the old build beside the new:

- **L1** At least 8 in 10 won acts change something on the page (counted by code).
- **L2** Two blind readers agree that the words mattered on at least 4 in 10 pages with a won act.
- **L3** Both readers find a decided round in at most 1 in 10 fights that the heroes win. Lost fights are reported beside it, not hidden: the ticket asks for 1 in 10 of all fights, and this design alone cannot reach that.
- **L4** No failed turns and no broken invariants.

**One script, for the time only (24 Dec; `20261224-014416-398-live-old`, `-014519-398-live-new`, act-compass-1, seed 1).** 63 s on v2 (`f219c41d`), 100 s on this branch (`1d3ed018`), eval mode, 8 pages each, no failed turn. The new run was slower in every step, on the page outside the fight too, so most of it is likely the other run on the GPU. The edge question took about 0.26 s an act. Four acts were asked about.

**The live runs, as they will be scored (written before them).** The six `acts` scripts, seeds 1 and 2 on this branch, seed 1 on v2 (`f219c41d`). The marks are for this branch; v2 is shown beside it. `spikes/clever-acts-398/live.fsx` counts L1 and L4 and writes the readers' packets; `readers.md` is their brief. L2 is the share of this branch's pages with a won act where both readers say YES; L3 the share of its won fights where both say YES.

**The live runs pass all four marks (24 Dec; this branch at `6d0c6183`: `20261224-081026-398-l-new-a1`, `-081353-398-l-new-b1`, `-081847-398-l-new-a2`, `-082401-398-l-new-b2`; v2 at `f219c41d`: `-081559-398-l-old-a1`, `-082042-398-l-old-b1`).**

| Mark | This branch (12 stories) | v2 (6 stories) | |
|---|---|---|---|
| L1 won acts that changed something, at least 8 in 10 | 14 of 15 | 2 of 10 | pass |
| L2 both readers say the act mattered, at least 4 in 10 | 13 of 15 | 6 of 10 | pass |
| L3 both readers find a decided round, at most 1 in 10 won fights | 0 of 7 | 0 of 3 (one reader, 1) | pass |
| L4 failed turns, broken invariants | 0, 0 | 0, 0 | pass |
| Lost fights | 3 | 2 | reported |

**What this does not show.** L2's mark is weak: v2 passes it too, because the storyteller already told of effects that the dice did not have. 13 of 15 against 6 of 10 is not a sure difference; L1 is the one that shows the change. L3 rests on 7 won fights, and v2 had no agreed case either, so the live runs do not show that #401's fault is gone; the simulated marks do that. The readers agreed on all 25 pages and on 9 of 10 fights. The runs were made before v2's dragon's breath was merged in.

**When hiding ends (24 Dec, a second review).** Hidden outlasted Divine Spark, a shove, a grapple and the hero's own fall. It now ends with any act against a foe, won or lost (a trick counts when the edge question says that it aims at the foe), with any spell, and when the hero falls. Closing in, a refused act and hiding again do not end it.

**Hiding before the fight (31 Dec).** Three evenings played by hand: a hero hid with a won roll, shot on the next page, and had Disadvantage, for the fight began with no edges and the foe was Close. A Stealth won on the page before the first round is now `Hidden` in that round (`Combat.hidBefore`), unless this page walked first. A foe who cannot see the shooter does not hamper the shot (SRD 5.2.1). Hiding and shooting in one line is still one act. The die says why it is two: "The lower of two dice: an enemy is too close for a clear shot" (`TwoDice`, `Checks.whyTwoDice`).

**Hiding before the fight (31 Dec).** Three evenings played by hand: a hero hid with a won roll, shot on the next page, and had Disadvantage, for the fight began with no edges and the foe was Close. A Stealth won on the page before the first round is now `Hidden` in that round (`Combat.hidBefore`), unless this page walked first. A foe who cannot see the shooter does not hamper the shot (SRD 5.2.1). Hiding and shooting in one line is still one act. The die says why it is two: "The lower of two dice: an enemy is too close for a clear shot" (`TwoDice`, `Checks.whyTwoDice`).

**With the dragon's breath (#407):** a hindrance or a foe thrown off balance has no effect on a breath, which makes no attack roll; the edge lasts for the attacks after it. The tries that decide a won fight play the breath and its recharge too.

**A won fight can end over an unhurt foe (24 Dec, no model; found by the `skirmish` cassette at seed 42).** Bram kills the grey wolf in round 1 with one ordinary hit. The scarred wolf has all its 11 HP, but the dead wolf's HP count toward "half their hit points or fewer", and the beach has no way out, so code strikes it dead. The odds are right: over 1,000 seeds of that page 54 end so, and 53 of them are won if played on, in 1.8 rounds more (`skirmish-fair.fsx`). S4 asks only that, so it did not see this. Over 488 early ends in S4's kind of fights (`marks.fsx 600 500001 fresh`), 29.7% leave a foe with more than half its HP, and 4.5% strike such a foe dead. That the others run or yield is a fair reading of broken morale; killing an unhurt foe with no dice is not.

**So code never strikes dead a foe with more than half its HP (24 Dec, the coordinating session's decision): the fight goes on, and such a foe can still run or yield. S4 asked only whether the fight would be won, not how it ends.** S4 again with the rule, on the seeds it was scored on (`marks.fsx 2400 300001 fresh`): 98.1% of 1,903 early ends would be won (98.1% of 1,956 before; mark 95), and none strikes such a foe dead. S1 to S3 are played with no early end, so the rule does not touch them. The `skirmish` page no longer ends in round 1 on any of the 1,000 seeds.

## 5. For the coordinator to decide

1. Is it right to leave lost fights alone, and to judge L3 on won fights? I recommend it: ending them for the player would take away the last stand.
2. The push that hinders is a house rule. Without it, a shove away still gives the dice nothing.
