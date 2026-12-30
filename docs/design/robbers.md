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

## 7. Part A as it is built (27 December, written before any code)

**Ryan's answer to question 1: "Half our gold".** The rest is the coordinating session's own choice, for Ryan to judge by playing (section 9).

Where this section differs from section 3, this one holds.

1. **The demand** is made at the end of the fight's first round, by the robber who can talk and is worth the most XP. It is an event (`RansomAsked`), so a saved story keeps it. The sum is half of the gold that the heroes here carry, rounded up, and does not change.
2. **No demand** when the sum is under 5 gold (the party has 8 or less), when no robber who can talk still stands, when the fight ended in that round, when nobody of the party can act, when the robbers have no way out that the players can see, or when one of the robbers was paid before.
3. **It is said on the page.** The beat opens with code's sentence, the robber's line may ask for that sum and no other, and code adds its sentence under the page if the page does not have the sum.
4. **It stands** until the robbers are paid, beaten or gone. No page counts down, and nothing gets worse by waiting except the fight. It does not stand while the party has less than the sum.
5. **Paying** is `/pay`, or words that the closed question reads as paying the whole sum. An unclear answer is no. After any round in which the demand stands and nothing was paid, code's sentence on the page says that it is still open, with the robber's name and the sum, so that a player who meant yes can say it again. While it stands, the latest page also has a button under its text that pays, and `/pay` is in the quill's list. The question is asked only while a demand stands, and before the question whether the words give anybody an act.
   On a clear yes the heroes' own words are still read once for a blow (rule 6). Apart from that, code writes what each hero does, as it does for `/yield`: one hands the gold over, the others keep still.
6. **No blow in the same round.** An attack, a hold or shove, or a harmful spell or feature by a hero means that nothing is paid. An "attack" whose words are only of throwing or tossing the gold is no blow. Code says so on the page, and the demand still stands.
7. **What happens in a paid round:** the robbers hold their blows, heroes and animals strike nobody (nor does one who is healed in the round, nor anybody as the party leaves), and other foes fight on. At the round's end the gold goes in one event (`RansomPaid`). The hero whom the player's words name, and whose order gives the gold, pays if they have the sum. When nobody is named, two are, or the named one has too little, the richest pays first; the page then says who paid, by code if it does not tell it beside the sum, and always when the named one had too little (28 December, by the coordinating session). Then the robbers leave by a way that the players can see. This comes before the morale and before the rule that closes a won fight: that rule spoiled part B.
   If the party itself leaves in that round, the robbers stay behind and let it go.
8. **The end:** `BoughtOff` when no other foe stands. XP for foes beaten before, none for the robbers who go. Otherwise the fight goes on without them.
9. **Once.** The event ends the demand, and the robbers who were paid never ask again. They are no longer hostile, so meeting them on the road starts no fight; the players may still strike at them.
   On every round page while a demand stands, and on the paid page, the Resolver's orders that move a hero's gold or a robber's, or hand a hero's thing to a robber, are dropped: else the party would pay twice. The same holds in a fight with a robber who still owes what they were paid. Gold on a fallen robber lies there until the fight is over. Once the robbers who asked are beaten, only gold and things that a hero would hand over are dropped.
10. **Coming back:** a paid robber who is beaten later and lies or stands here as the fight ends gives the gold back, by code (`RansomReturned`): the same sum as was paid, once, and only if the robber still has that much. Else code gives nothing.
11. **All else is as today.** Refusing, haggling, lying and striking are played by the rules that are there. A won talk lets the Resolver have the foes stop, as now, and then nothing is owed.

## 8. Marks (frozen before any code)

**Without a model:**

| # | Mark |
|---|---|
| C1 | The sum: half, rounded up, for parties with 9, 10, 25 and 301 gold; none asked at 0, 1 and 8 |
| C2 | Paid: the heroes have exactly the sum less and the robber exactly the sum more, once; a second "we pay" moves nothing |
| C3 | A blow in the same round, or an answer that is not clear: no gold moves and the demand stands |
| C4 | After payment: no robber of the gang is in the party's place, none is asked about again in a later fight, and no hero was struck by one in that round |
| C5 | XP: none for the robbers who go, as before for those beaten |
| C6 | With another foe in the fight, it goes on; without one, it ends on that page |
| C7 | Ten rounds of refusing change neither the sum nor anything else about the demand |
| C8 | Robbers hurt to half or less when they are paid: they take the gold and go, and do not give up |
| C9 | Walking after the robbers by the same way starts no fight |
| C10 | The Resolver's gold orders beside a demand, a payment or a return move nothing |
| C11 | Gold comes back once from a paid robber who is beaten later: the sum that was paid, and nothing from one who no longer has it |
| C14 | A page after an unpaid round says that the demand is still open, with the name and the sum; the button and `/pay` are there while it stands, and at no other time |
| C12 | A robber's line that names another sum is not told |
| C13 | Stories saved before this build read as before, and both cassettes replay without a new recording |

**With the model** (GPU, asked for apart):

| # | Mark | Limit |
|---|---|---|
| M1 | Blind set of 40 lines: a line that does not give the sum is read as paying | none of 20 |
| M2 | The same set: a payment missed | at most 2 of 20 |
| M3 | 10 new fights with robbers (6 pay, 2 trick, 2 fight on): gold moves once and only when the party pays | 10 of 10 |
| M4 | Paid fights: the robbers are gone and the fight is over on that page | 6 of 6 |
| M5 | Pages that tell the sum, the robbers' going or who has the gold against the log, by both readers | at most 1 |
| M6 | The first page after round 1 names the sum | all, by code's net; reported how often the page did it alone |

A payment by words that also has a hero strike is a "no" by rule 6, and is not in the 20.

## 9. For Ryan to judge by playing

- No XP for robbers who leave with the gold.
- No demand under 5 gold.
- The robbers ask at the end of the first round, after the first blows, and not before the fight.
- The hero whom the player names pays, if they have the sum; else the richest, and the page says so.
- The party cannot offer another thing than the gold; haggling is a check, as now.
- A robber who takes a fallen hero's gold (part B) is not in.

## 10. Built (28 December), before any run with the model

The code is `Core/Ransom.fs` (the demand, the payment, what comes back), `Engine/Prompts/RansomPrompts.fs` (the question and code's sentences) and `RansomCommand.fs` (the set). Nothing is asked and no request changes unless robbers have asked for gold.

A fresh reader found eight faults before the gate, and all are mended with tests: gold back twice in a fight won on its first page, half of a loot dropped, a healed robber who struck in the paid round, a demand on a page whose talk had ended the fight, "/pay;", a "cutthroat" read as a cut, sums past a hundred in words. The eighth is the rule: a demand sleeps while the party has too little gold.

Marks C1 to C14 pass: `RansomTests`, `RansomTurnTests`, `StoryViewTests`, the browser test in `map.spec.ts`, and both cassettes as they were recorded.

**The runs, frozen before the first:**

| Step | Command | GPU |
|---|---|---|
| Wording | `ransom --repeats 3` (24 lines, `evals/ransom/tune.json`) | 2 minutes |
| M1, M2 | `ransom --set blind --repeats 3`, once (40 lines written by another agent, not read by the author; a second reader who did not see the labels gave them all the same) | 2 minutes |
| M3 to M6 | `run ransom --seeds 1` (the 6 that pay), `run ransom-refused --seeds 1` (2 tricks, 2 fight on); about 30 round pages at 14 seconds and 10 openings | 2 x 5 minutes |

A fight in which the robbers' aim does not come out as the money has no demand. It is reported and does not count for or against M3 to M6; another of the same kind is written in its place.

## 11. The runs of 28 December

**The question passes.** Tuning set 24 of 24 in all three repeats, wording not changed (`20261228-011240-531-tune`). Blind set, once (`20261228-012700-531-blind`): M1 none of 20 read as paying, M2 one payment of 20 missed (2 allowed), the same in each repeat.

**The first ten fights** (`20261228-013545-531-pay`, `20261228-014146-531-refused`): in four of them (`pay-3`, `pay-4`, `trick-1`, `fight-2`) both heroes struck in round 1, the robbers gave up in it, and so no demand was made (rule 2). The rule above for a replacement speaks only of a fight whose aim is not the money. Written before the next run: it is used here too, as these fights also have no demand. The four are played again as `ransom-again`, with the same words except that nobody strikes in round 1. The first ones are reported and not counted.

**The four again** (`20261228-015545-531-again`): only `fight-2` had a demand. In `pay-3` and `pay-4` no fight began, as nobody struck, and in `trick-1` the foes wanted the party gone. Counted until here, all with a demand: 4 that pay, 2 that fight on, 1 trick. No counted fight failed. Still wanted: 2 that pay and 1 trick. Written before their run (`ransom-shove`): the fight begins with a shove, which wounds nobody; one spare of each kind, and **every fight in which a demand is made counts**.

**The shoves** (`20261228-021008-531-shove`): a shove outside a fight begins none, so the three that pay had no demand. `trick-3` and `trick-4` got one on page 2 and count.

**Where the marks stand, over the 9 fights with a demand:**

| Mark | Result |
|---|---|
| M1, M2 | pass: 0 of 20, 1 of 20 |
| M3 | 9 of 9 right: the sum moves once in the 4 that pay, nothing moves in the 5 others (10 wanted). In `trick-3` and `trick-4` the trick came just before the demand; only `trick-2` played one against an open demand |
| M4 | 4 of 4 over on the paid page (**6 wanted, so not met yet**) |
| M5 | 0 of 27 pages wrong, both readers |
| M6 | 9 of 9 first pages name the sum, all without code's sentence |

19 fights were played for these 9: 5 ended in round 1 or had robbers with another aim, 5 had no fight begun. No fight with a demand was left out. GPU 22 minutes, 2 over what was allowed.

**Still to run:** `run ransom-three --seeds 1`, three fights that pay (2 wanted, 1 spare; all with a demand count), written before their run: a real blow begins the fight and a third robber stands, so that the gang seldom breaks in round 1. About 4 minutes.

**Seen beside the marks:**

- The richest hero paid, also when the player named another: "Fenn hands over the gold" and "says Pip, and gives" became Ysolde and Hilde, on the page and in the log. Rule 7 is changed since. In both cases the named hero had too little (5 gold of 6, 6 of 8), so the same hero would pay today, and the page would say why. The three fights still to run play the new rule: in two the named hero has the sum, in one they have too little.
- Robbers paid **before** any fight are not in part A: of 5 such payments 4 went wrong between page and log: twice the robbers have the coin on the page and the hero still has it, once a hero loses it and nobody gains it, once the robber refuses it on the page and has it in the log. #566, counted in `paid-early.md`.

**The last three** (`20261228-023536-531-three`, 3 GPU minutes, with the new rule for who pays): all had a demand, and all count. Hilde and Ysolde, whom the player named, paid; for Mira, who had 8 gold of 10, Bram paid, and the page ends "Mira alone has too little, so Bram has paid Odo 10 gold, and the robbers leave with it."

**The marks over all 12 fights with a demand (34 pages):**

| Mark | Result |
|---|---|
| M1, M2 | pass: 0 of 20, 1 of 20 |
| M3 | pass: 12 of 12 (7 pay, 2 fight on, 3 trick) |
| M4 | pass: 7 of 7 over on the paid page |
| M5 | pass: 0 of 34 pages wrong, both readers. The nearest to a fault: "the robbers turned away" where one of three had given up before and was not paid |
| M6 | pass: 12 of 12, all without code's sentence |

Limits: 22 fights were played for these 12, and three rounds of replacements were written, each before its run. Only one trick was played against an open demand. The last three were played before v2's newer fight code (#535 and others) was merged in.

**Not a mark, seen by both readers:** a paid page often leaves out the player's own words ("Take it and choke on it").

## 12. Gold before a fight (#566, 30 December)

"Bram offers the men five gold to let us by", and no fight is on. The Resolver often writes the robber's gain and forgets the hero's loss,
and the robbers stay hostile. `Ransom.early` acts only when the log shows it:

- one hostile person here gains gold, and nothing else moves that it could be for;
- the heroes' charges, if there are any, are the same sum.

Then one closed question reads the player's words and what the answer tells: do the heroes buy their way past? On a clear YES in both
orders the sum is paid once, and the taker and their own band (the same family of stat block) are no longer hostile. With no charge in
the answer, the one hero who is named pays, or the richest first when nobody is named; with two named, the answer stands.
A hero's charge alone stands too: they may have refused it.

No XP for robbers who have the gold, also when a hero's roll succeeded on that page (as in a fight, C5).

Of 69,504 story pages it is asked on 2, and one of those is no bribe at all (the heroes get ready to fight): that is why it is asked.

**Played:** PLAYED12
