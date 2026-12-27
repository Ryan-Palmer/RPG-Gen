# Robbers: hand it over, or be robbed (#531)

Design on paper, 27 December. Nothing is built and nothing was run. Ryan's words so far: robbers take **"their gold"**, never the weapon. Ryan also asked whether "wants something" means a thing
in one's bag. So this page weighs a way out: the party hands over what the robber asks, and the fight ends.

## 1. What is there now

- Robbers (bandit, bandit captain, pirate, goblin, goblin boss) want the party's money and say so (#399). They take nothing, and they fight like any foe.
- **They may not ask.** The prompt for their line says: "They never ask for it or tell the party to hand it over, and make no bargain". Nothing in the rules could answer a yes.
- **So nobody offers.** Of 4,086 saved round pages, 1,673 have a hostile foe of a robber's kind. The player's words speak of money on 13 of them (2 different lines, one of them an offer of coins for news, none to be let go), and no page asked an op for gold.
  Most of these pages are our own scripts, so this says little of what Ryan would do.
- The party can yield. Then the Resolver writes what the foes do with captives. That is a defeat, and not a price.

## 2. Two parts, and which comes first

| | A. The party hands it over | B. A robber takes a fallen hero's gold and runs |
|---|---|---|
| Who decides | the player | the foe's rule |
| When | any round while a robber stands | a hero is down, the robber is hurt to half, and there is a way out |
| How often | every fight with robbers offers it | no purse was taken in 39 fights of the pairs; 0 to 4% of simulated fights |
| Built before | no | yes, on `claude/robbing-399`; page and log disagreed in 6 of 12 fights |

**Recommended: A first, on its own.** It is what Ryan asked about, it gives the player a choice, and every fight with robbers can use it. B is rare, and it needs a change to the rule of #401.
The ticket has B only, so this is the coordinator's to decide.

## 3. Part A: the party hands it over

1. **The demand.** When robbers want the money, one of them says so in the first round, and code gives the sum. The prompt's "never ask" goes. The sentence at the head of the beat is code's: "Rask wants 12 gold, or it goes on."
2. **The sum:** half of the gold that the party carries, rounded up. A party with no gold gets no demand. The sum is fixed for the fight.
3. **The answer** is one closed question on the player's words, in each round while the demand stands: *do these words give the robber the gold?* Yes or no, both orders, as for the other questions. It costs about 0.25 s a round
   (measured for the aim question). An unclear answer is no: gold never goes by mistake.
4. **All together.** A hero who strikes in the same round breaks the bargain, and nothing is paid. This is the rule that already lets a party leave in peace (`Aims.holdsBlow`).
5. **What follows, all by code:** the gold goes from the heroes to the robber, the richest first. All robbers of the gang leave by a way out that the players can see. The fight ends as **bought off**, an ending of its own:
   no XP for foes who still stood, XP as now for those beaten. A thrown weapon is back with its hero (#535).
6. **Other foes** who are no robbers fight on.
7. **The gold is not gone for good.** The robber carries it. Beat them later, and code gives it back, as built for B (`PurseReturned`).
8. **Told by code:** "The party hands over 12 gold. Rask and Odo leave by the harbour stair." The page's writer gets this as a fact, and the Resolver's ops on gold in that round are left out.

**No clock:** the demand stands until the robbers are beaten or gone. Nothing gets worse by waiting, except the fight itself.

**What can go wrong**

- **Too cheap?** A party with 5 gold ends a fight for 3. It loses the XP and the win, and can hunt the robbers. Hard fights have a fair way out that costs something.
- **Tricks** ("I throw him a purse of stones") are no payment: the question asks for the gold itself. The trick is an act, with its own check.
- **Another thing than gold** ("take my ring instead"): not in the first version. The answer is no, and the fight goes on.
- **An offer the player makes first,** to a foe who is no robber: as now, an act of talk.

## 4. Part B, when it comes

The two causes of the failed mark, each with its cure:

| Cause | Cure |
|---|---|
| A fight as good as won closes in the round of the taking (`FoeAi.overcome`, 5 of 6) | That rule waits while a standing robber holds a purse. The robber's run, one round later, ends it, or the heroes stop them |
| No page says that the hero has the gold back | Code's own sentence, as for a hero's try (#400): "Mira has her 9 gold back" |

The sixth fight (the robber ran, and the page had them still there) has no cure of its own. Code's sentence with the way out should help, and the new test must show it.

The code comes back from `claude/robbing-399` by hand, never by a merge: git would take the removal of #399 without a conflict.

## 5. Tests for part A (to be frozen before any run)

- **The question:** 40 labelled lines, half of them no (tricks, offers of other things, threats, one hero pays and one strikes), a tuning set and a blind set apart. Mark: no line that gives nothing is read as paying, and at most 2 of 20 payments are missed.
- **Fights:** 10 new ones with robbers. In 6 the party pays in round 1 or 2, in 2 it plays a trick, in 2 it fights on. Marks: the sum leaves the heroes once and only when they pay; the robbers are gone and the fight is over on that page; at most 1 page tells
  the sum, the robbers' leaving or who has the gold against the log, by both readers.
- **Without a model first:** Core tests, and the count of saved fights in which a demand would have stood.
- **GPU:** to be asked for when the sets are made. The aims' tests of the same shape took 2 to 3 minutes for a question and about 6 for 12 fights.
- New words in the prompts and an extra question may need the shared recording of `skirmish`.

## 6. Questions for Ryan

1. **The sum:** half of the party's gold, all of it, or a sum by the robber's kind?
2. **Is it a loss?** No XP for the robbers who leave with the gold. Is that right?
3. **Do we still want part B** (a robber takes a fallen hero's gold and runs) once the party can pay?
