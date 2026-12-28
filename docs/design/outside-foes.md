# The storyteller has a foe at the heroes that stands next door (#541, the cause)

27 December. Ryan asked: "Would another fix be preventing the storyteller attacking with foes outside the room?" The count is from saved answers; then one question was asked of saved beats (1.2 minutes of GPU). Nothing is built. Scripts, brief and verdicts: `spikes/outside-foes-541/`. The count that this starts from is in `next-door.md`.

**Result: way 1 was tried and failed its harm mark (3 of 24 foes next door were moved, 1 was allowed). Nothing is built; #541's rule stands alone. See "The run".**

**In short: the fault can be mended where it begins, but not by forbidding the attack: on most pages the foe does not attack, it only stands before the heroes, and then a hero strikes. The Resolver writes its beat first ("a corpse lunges into the torchlight") and then names a place for the foe that does not fit it. One question about the beat alone, "is this foe with a hero, or somewhere else?", would reach 30 of the 39 acts if the model reads as well as the readers do. The foe then comes in, as the beat tells it. That is not tested. #541's rule stays behind it for the rest.**

## Who has it at the heroes first?

The 39 acts were aimed at 23 foes (two guards of one name in the hunt's story among them). For each foe two blind readers read the beat alone, and two others the page alone, for every page from its making to the act. They agree on 93 of 102 beats and 99 of 102 pages.

| | Foes | Acts |
|---|---|---|
| The **Resolver's beat** has it with a hero, on the page that makes it | 15 | **30** |
| Only the **page's text** has it there; the beat had it away (4) or the readers differ (1) | 5 | 6 |
| Neither, on that page: it is still coming, or the readers differ | 3 | 3 |

- **It is seldom an attack.** Before the hero's act the beat had an attack for 5 foes (15 acts), the page alone for 1 (1 act). The other 17 (23 acts) had only stepped into the light, blocked the way or turned round, and the hero struck first. So "the storyteller may not attack from outside" would miss most of them. The question must be about **where it stands**.
- **The foes truly next door:** the beat has 25 of the 27 somewhere else, by both readers. On 2 they differ. It has none of them with a hero.
- **So the beat already tells near from far,** and the place written after it does not. All 28 foes with the heroes since 24 December: the beat has 18 with a hero, 8 away, 2 not settled.

## Way 1: beat and place may not differ. One closed question

**Which wins:** the beat, when it has the foe with a hero. The page is told from the beat: of the 15 struck foes whose beat had them there, the page has 14 there too, and on one the readers differ between coming and near. When the beat has the foe elsewhere, the place stands.

> *(the beat)* The Skeleton Guard is (its look). As this text ends, does it stand where a hero is? **YES**: beside a hero, before them, or near enough to strike them or be struck in a step or two. **NO**: in another place, only heard, only watching, still on the way, or gone.

The look must be in it: the beat tells the foe by its look, and the readers had it too. YES and NO are answers that the app can already read. It is asked in both orders, and only 0.8 or more for YES in both is a sure yes, as for #286. It is asked when a page makes a **Hostile** foe elsewhere: 74 of 10,349 pages. A sure yes puts it where the party is, before the page is written, unless the encounter budget refuses that (not for these foes: they would bring the foes here to 100 XP at most, and the smallest budget seen is 150). No op of the model is refused and nothing is written again.

| | |
|---|---|
| **Mends** | at most 30 of the 39 acts (15 of 23 foes): 23 blows, and 7 other acts that #541's rule does not take |
| **Harms** | none of the 27 if it reads as the readers do; 2 are in doubt |
| **Costs** | two one-word answers on 1 page in 140; a small step in code |

**Would it fail as the danger question did?** That question asks for a threat, and something that scrapes on the stairs *is* a threat, so YES was a fair answer. Of the 13 foes next door that it was asked about, it said yes to 8. In 7 of those 8 both readers of the beat have the foe elsewhere. So the new question asks for the thing that we need, and of a text of three sentences and not a whole page.
**But this shows only that the answer is there to read, not that Gemma reads it.** The old question also had a rule that one far off or only heard does not count, and Gemma passed over it. Only a run can tell.

**A slow explorer:** more foes will stand here, as the beat tells it already. The danger step may then warn of them, and strike if nobody answers. That is why harm is the first mark.

## Way 2: tell the page's writer where the foe is

**Today it is told nothing.** Its fact line is "Skeleton Guard appears: (looks)", with no place. The state above it lists the guard under another place, and nothing says that he cannot reach anybody.

| | |
|---|---|
| **Mends** | at most 6 of the 39 acts: those where only the page brought the foe near |
| **Harms** | none of the 27; it may keep 2 of them away whom the page brought near |
| **Costs** | one line of code; about 1 page in 100 reads a changed fact (103 pages made somebody elsewhere) |

On the other 30 acts the fact would say the opposite of the beat. From #544 I expect the page to follow the beat, and the next page to follow that page; it is not measured here. So alone it is weak. Behind way 1 it is true each time, and could follow later.

## Way 3: the prompt or the schema

**The Resolver is not told.** The prompt says only that Place takes "here" or a place's id. Nothing says that a foe elsewhere cannot be struck and cannot strike. It writes the beat before the ops, so it knows at that moment what it told.

| | |
|---|---|
| **Mends** | not known; it can hardly be more than way 1's 30, since the same beat is the ground |
| **Harms** | not known: a watcher in an alley may become "here" as well |
| **Costs** | every Resolver request changes, for a question that comes up on 74 of 10,349 pages: the labelled set, whole stories old against new, both recorded stories again |

A field for it in the schema costs the same, and changes the form that every page is written in. Not worth it while way 1 is untried.

**Seen beside it:** for 3 foes (1 of the 39 acts) the Resolver did write "here", but before the op that moved the party, so code left the foe behind. Way 1 asks about these too.

## The pick (before the run)

**Way 1, on the page that makes the foe. Keep #541's rule behind it.** (That rule is on `claude/next-door-541`, 30add7113; v2's `next-door.md` does not hold it yet.)

| Of the 39 acts | Blows | Other acts (a shove, a grapple) |
|---|---|---|
| Within reach of way 1 | 23 | 7 |
| Not: the beat had the foe away, or is not settled | 6 | 3 |

#541's rule is made for blows, all 29 of them. Way 1 adds the 7 other acts, and mends the log before a hero has to strike. The 6 blows are for the rule alone, and 3 acts stay with neither. The rule costs no model call, and cannot start a fight by itself. So #541 need not wait for this, and this does not replace it.

## Marks for way 1, before any run

**The set:** the 60 pages of `spikes/next-door-541/marks.tsv` (1 to 23 December; 25 foes with the heroes, 24 next door, 11 not settled, read from the pages by blind readers). **They were run once already, for the danger question.** Nobody has read their beats and nothing was tuned on them, but whether they still count as unspent is the coordinator's call; if not, 60 others are drawn and read in the same way. The question is asked of the beat, 3 tries each; a try is a yes at 0.8 or more in both orders, and a foe counts as moved when 2 of 3 tries are. Wording may be tried only on the pages of this count; then it is frozen, and the 60 are run once.

1. **Harm:** at most 1 of the 24 next door is moved.
2. **Catch:** at least 13 of the 25 with the heroes are moved. (Here the beat has 29 of 46 different ones with a hero, so about 16 of 25 is the most to expect.)
3. **The hunt's own page** (grey-bot 6): moved in 3 of 3 tries.
4. **Nothing else** (no model): only pages that make a Hostile foe elsewhere ask anything, and every other request stays the same.

If 1 or 2 fails, nothing is built. **GPU: about 5 minutes in all,** for up to three wordings on this count's pages and the one run (the last run, 95 pages with more questions each, took 2.2). The beats that say "coming" are the hard ones (4 next door, 4 with the heroes); they are reported apart.
If they pass, a second look comes before landing: about 10 of the moved foes played one page on, read for a fight that the player did not ask for.

**Agreed by the coordinator (27 December):** the 60 are the blind set. The tuning set (`tune.tsv`) is this count's foes, each page once, without all that is or looks like one of the 60. 85 different foes were there. 14 are out: 1 is the same page, 5 more share the opening and the foe's name with one of the 60, and 8 more have a beat like one of theirs (over half the same by `difflib`). **71 are left: 38 with the heroes, 24 next door, 9 not settled.** Wording 1 is in `stands.fsx`. The hunt's page is among the 71, so mark 3 is no blind mark.
**To choose the wording:** tuned with one try each. The one with the fewest of the 24 moved is frozen; of equals, the one that moves the most of the 38. If none is at 1 of 24 or fewer, the blind set is not run.

**Tuned** (71 pages, one try each, 0.2 minutes a wording; runs `20261227-191442`, `-191523` and `-191556-541-stands-tune-*`):

| Wording | Next door and moved, of 24 | With the heroes and moved, of 38 |
|---|---|---|
| 1 | 2: both stand still some way off and watch | 28 |
| 2: "within a few steps", and a long rule about one who stands further off | 0 | 5 |
| **3, frozen:** 1, with one sentence about one who only stands and watches from some way off | 1 | 28 |

**This is not the choice that my rule above makes.** By its letter wording 2 is frozen, with the fewest moved. The rule was badly written: it did not ask for any catch, and wording 2 at 5 of 38 would spend the blind set on a sure failure of mark 2. I take wording 3, the only one that keeps both marks' rates on the tuning set. This is written before the blind run, and marks 1 to 4 stay as they are.

## The run: mark 1 failed, nothing is built

`20261227-191632-541-stands-blind-3`, the 60 pages and the hunt's, 3 tries each, 0.6 minutes. The three tries of each page gave the same odds, and every answer was read. All GPU use for way 1: 1.2 minutes.

| Mark | Needed | Found | |
|---|---|---|---|
| 1. Harm: next door and moved | at most 1 of 24 | **3** | **failed** |
| 2. Catch: with the heroes and moved | at least 13 of 25 | 18 | met |
| 3. The hunt's page 6 (not blind) | 3 of 3 | 3 of 3 | met |
| 4. No other request changes | | | not checked, since nothing is built |

Of the 11 that are not settled, 5 were moved.

**The three:** a man who runs away through the same market as the heroes (2), something that growls at the mouth of the cave above them (12), a glint just past the torchlight in the passage ahead (56). The heroes see or hear each of them at a short distance, and the beat does not say how far. So the beat tells near from far less well than my count said: none of 27 looked wrong there, but these are other pages.

**It is far better than the danger question** (3 of 24 moved against 17, with the same catch of 18 of 25), **but not good enough for a rule that puts an enemy before a slow explorer.**

**Seen afterwards, and no result:** the three have 0.91 to 0.95 in their lower order. At a bar of 0.96 none of the 24 would be moved, and 15 of the 25; on the tuning pages 0 of 24 and 26 of 38. That bar is picked with the answers in view, so it would need 60 fresh pages, read blind, and about 1 minute of GPU. I would leave it: #541's rule already takes the blows, and way 1 would add 7 of the 39 acts at most.

**Way 2 for the 6 acts that only the page brought near:** not worth having. 4 of them are blows, which #541's rule takes; 2 acts are left.

**Ways 2 and 3 have no marks for a run, since neither is picked.** If way 2 follows later: the fact is true on every one of the 103 pages (no model), and of the 5 foes that only the page brought near, at least 3 stay away when the page is written again. If way 3 is wanted: the labelled set of the Resolver no worse than its own noise, and the same harm and catch as above.

## Limits

- "At most" means: if the model read as these readers do. They are one model with one brief; the players are bots.
- "With the heroes" was read from the page. On some, a hero had stepped into the next place while the log kept the party behind ("Pip steps into the stairwell"). There the foe is brought to the party; which of the two should move was not looked into.
- Only Hostile foes. One made calm (by the budget, #529) or neutral is not counted.
- Two windows: the 39 acts since 1 December, the 28 and 27 since 24 December. 4 foes are in both, so there are 46 different ones with the heroes, not 50.
