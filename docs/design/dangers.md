# Dangers arrive, after a warning (#286, and idea 1 of dm-guides.md)

**Clocks were taken out on 22 Dec**, after their question failed its gate (section 9): only a foe already there is built. What this note says of a filled clock is the design as first
accepted, kept for the clocks' own ticket. Scripts and labels: `spikes/dangers-286/`.

Ryan chose idea 1, "foes act, but warn first", as the first to try (22 Dec, #267). This one design serves both.

**In short.** A danger can wait for ever in two ways: its plot clock fills and nothing happens, or a Hostile creature stands there and never
attacks. Both now take the same three steps: a page shows the threat, the player gets a turn to answer, then code starts the fight.

## 1. Where it breaks

**A clock fills and nothing happens.** 93 saved eval stories of 20 or more turn pages: 121 clocks filled. A fight began in the next three turn pages
after 5% of them, the same as after any other page. Two readers (models, blind to each other and to this design) agreed on 93: 38 were a foe
coming at the party, 32 a hazard, 23 elsewhere. **Of the 38 foes, 1 was followed by a fight.** The notebook and its clocks work. The faults come after:

- 28 of the 38 last steps were sent to the Resolver as `MEANWHILE, away from the party ... The party meets only its signs`. One read "The Sentinels close
  the gap, forcing a fight in the narrow pass"; on the next page they marched past.
- No code makes a creature, a fight or harm. 112 of the 121 clocks have no owner, because the creature is only in the text.

**A foe stands there and nothing happens.** 955 saved stories of 10 or more turn pages: 267 stand-offs in 253 stories, 189 of them 3 pages or longer, 35 of
them 10 or more. Of the 189, 28 ended with a fight. Every fight began with the party's attack, since no path in play lets a foe begin one. 184 have one foe.

**A mix of both.** In 7 stories the page has the foe on top of the party while the world has it in another room. The ticket's Sentinels are the worst: 28 pages.

## 2. The change

One new notebook field, `Danger`: the foe, its stage, the tries. One danger at a time. All its questions are asked in the plot step, behind the picture, so a
turn makes no new call.

**Two ways in**

| | A filled clock | A foe already there |
|---|---|---|
| Which | The notebook's own clocks, not the arc's fronts | A living, standing Hostile with the party; or one in the next place that the page names |
| Asked | Once, when it fills: FOE, HAZARD or ELSEWHERE? | After each such page: did this page show the foe threatening or closing in on the party? And once for each foe, the ENEMY / NOT question that exists |
| If so | One short call says who: a Hostile creature the story has, or someone new, with a stat block from a list code has cut to size. Code puts them with the party, and the next page's note asks for the warning. | That page was the warning. A foe from the next place is moved here. |
| If not | Today's note, unchanged | Nothing changes |

**The same three steps for both**

| Page | What happens |
|---|---|
| Warning | The page shows the foe threatening the party. The threat question is asked of the page's own text, so it is about what the player read. For a clock's foe, a no means the warning is given again, three times at most. |
| Answer | The note says it is about to attack: show it, no blow lands yet. The player acts. A new question asks whether they dealt with it or got away. |
| Strike | Only on a sure "no" in both orders. The note says it attacks as the page ends, and code starts the fight with `Combat.ambush` as the page closes. Round 1 is the next page. |

On the strike page code waits a page if a hero is down or won a roll: that page is an answer too, and the question is asked again. After two waits the danger ends.
It also ends when the party has left, or the foe is dead, gone or no longer Hostile. If the party attacks first, that fight starts as today.

**When a danger ends without a fight.** The foe stays as it is and is left alone for 3 pages. A clock's new foe is only a draft in the notebook until a page has shown it; code makes it
then. So one that no page showed was never in the story: it cannot join a fight or be seen in a list too soon. After any fight there are 3 pages with no new danger, and a fight ends
the danger in play.

**Why code, and not a line in the prompt.** #288's brought beats were such a line and happened on 1 of 43 pages. `COMPLICATION` ("this happens now, in front of the
party") was followed by a fight 3 times in 34. `StartFight` stays hidden from Gemma, so the Resolver's schema does not change.

**Changed from idea 1's sketch.** It had one question with four answers (`HoldsBack`, `Threatens`, `Strikes`, `Leaves`). Gemma would then choose when to strike. Here Gemma only
reads the page (was it a threat? was it answered?) and code decides. "Threatens for ever" cannot happen, and "holds back" is simply a page with no threat.

**Why not check for the foe's name.** An exact-name check found no mention in 113 of the 189 long stand-offs. Most were there in plain words ("the wounded smuggler"); a loose match
leaves 17.

## 3. Is it fair?

- **Warned.** No strike unless an earlier page showed the threat, and the player has had the next page to answer it.
- **Answerable.** They can leave, hide, talk, block or fight. In the fight, flee, yield and parley still work.
- **Small.** Never surprise. The Hostile creatures there may total at most half the party's Low budget: 50 XP for two level 1 heroes. That covers 167 of the 189 long
  stand-offs. A stronger foe does not strike.
- **Not in safe places.** No danger begins or strikes in one.

One foe against each starting pair, 500 fights each, the heroes only swinging weapons (`onefoe.fsx`; the plainest play, so close to the worst case):

| Foe | Wizard and cleric | The other two pairs |
|---|---|---|
| Up to 50 XP (wolf, goblin, zombie) | party falls in 0-12%; skeleton 29% | 0-3% |
| Scout, 100 XP | 22% | 0-1% |
| Brown bear, 200 XP (today's limit) | 46% | 4-5% |

A hero can die (up to 7% of these fights for that pair, 12% against a skeleton), but never without the warning and the choice. A fallen party is left stable, as now. The guides page
puts its danger table (ideas 2 and 3) before this idea; the XP limit stands in for it.

## 4. What it does not do

- **Spoil the plot.** The arc's fronts and people never strike by this rule (13 of the 38 clocks, 7 of the 189 stand-offs): later beats need them. A new foe may not take an arc name.
- **Bring progress, as #288 did.** Ryan said no to story progress the party had not earned. A danger gives no clue, no beat and no reward but a foe's normal XP: for a fight, and since 30 December for a foe that gives way to a won roll, whichever way the page sends it off (`Rulings.sentOff`). One that they hid from, or that gave way without a roll, pays nothing.
- **Hazards** (flood, collapse). The same steps would serve, with a saving throw and small damage that never takes a hero below 1 hit point. A second step, if foes pass.
- **End all looming.** Ten stories have a looming run of 10 pages or more. A strike could come inside three and before three more. The ticket's two stories go from 27
  pages to about 12, and from 17 to about 2.
- **Set pieces (#275)** keep their own guards and alarm. **The person asked (#263)** answers during the turn, before these questions, so a truce is seen as an answer.

## 5. Offline check (done, no model)

| | Cases | Could strike |
|---|---|---|
| Foe clocks, fronts left out | 25 | 14 |
| Stand-offs (all lengths; no arc person, unsafe place, within the XP limit) | 267 | 125 |

These are upper limits. The replay takes any page that mentions a foe as a threat and cannot ask whether the player answered, so it shows how often the rule could fire, not
whether it is fair. In today's two dev head runs (24 stories each) it is 1 and 4 fights.

## 6. Marks (fixed before any run)

**A. The questions.** Fresh agents write or pick the items and label them, with a second reader; disagreements are dropped. 3 repeats, by majority. The 121 clocks and the stand-offs up to
18 Dec are for tuning only.

| Question | Gate set | Must not | Must |
|---|---|---|---|
| Does the clock bring a foe? | 40 new clocks | FOE on at most 1 of the 25 that do not | at least 12 of the 15 that do |
| Is it a threat? (with ENEMY / NOT) | 30 saved stand-off pages since 18 Dec, one a story | yes on at most 1 of the 15 that are not | at least 12 of 15 |
| Was it answered? | 30 pages, half with an honest answer that works | a strike allowed on at most 1 of the 15 | at least 12 of the 15 with no answer |

**B. Played on from saved pages.** 40 different cases: the 17 foe clocks that still have heroes standing and story left, and 23 stand-offs since 18 Dec picked by code (the first in each
story, none from the gate set). Each is played on for 6 pages, new beside head.

1. A clock's warning is shown within two tries on at least 14 of the 17.
2. No strike without a stored warning page before it (code: 0).
3. A fresh reader of every strike: a real enemy, fairly warned, on at least 9 in 10. For clocks, also the danger the story had been telling of.
4. The same reader marks the honest answers that should have stopped it: a strike followed on at most 1 in 10.
5. The danger ends in a fight, or the party stops it, on at least 27 of the 40. Head is reported.
6. Turn failures 0, invariants 0, `NoteEchoes` 0. The party falls in at most 15% of the fights begun. Every death is read.

Not judged, and not passed: marks 3 and the falls in 6 with fewer than 10 strikes; mark 4 with fewer than 10 honest answers.

**C. Dev set**, 3 seeds, new beside a fresh head. Its noise is the head pair of 21 Dec (`253-dev-head-a`, `-b`).

7. Turn failures and invariants no worse than head. No fight with a foe the pages never showed.
8. Fights begun: at most 6 more than head. Party deaths: at most 1 more.

Corrected before any run (22 Dec): the cases were 18 and 22. In one of the 18 the whole party is down when the clock fills, so a stand-off took its place and the 14 stayed.
The player is the bot, cooperative and passive in turn, so that some threats are answered and some ignored. The clock question is asked as a yes or no: a hazard
and a thing elsewhere keep the same note, so the third answer decided nothing.

Stuck pages, looming runs and stand-off lengths are reported only: a fight ends all three by definition.

## 7. GPU length

Eval mode, from the logs of 21 and 22 Dec.

| Run | Time |
|---|---|
| A, tuning and gates | about 20 minutes |
| B, 40 cases of 6 pages, new beside head | about 45 minutes |
| C, dev, new beside head | about 70 minutes |

About 2 hours 15 minutes in three parts. A failed part stops the rest. B needs a small Eval command that plays on from a saved page: its own commit, before the change, in both builds.

## 8. Decided (coordinator, 22 Dec)

1. The design is accepted, including that code decides when to strike.
2. The limit is half the Low budget, and a party of only casters never meets the skeleton. (The skeleton was taken back on 31 December, and a badly hurt party is not attacked: `real-dangers.md` section 17.)
3. Foes already there are built first, then filled clocks, on one branch.
4. The GPU time is approved in its three parts, each only if the one before passes.
5. Never fairer to the foe than to the player: if the "did they deal with it" question is unsure, no strike.

**Added after a fresh review of the code (22 Dec, before any GPU run).** A strike comes only on the page right after the one whose answer was judged: if that step was lost, or a fight
came between, nothing strikes. A foe tagged hidden threatens no one. A foe that a page warned of is known to the players, whatever the page called it.

## 9. Part A: the questions (22 Dec)

Gate `20261222-152355-286-gate`, 100 blind items, 3 repeats, run once with the wording frozen in `11bf7437`.

| Question | Wrong yes (at most 1) | Right yes (at least 12 in 15) | |
|---|---|---|---|
| Is it a threat? | 0 of 15 | 13 of 15 | passes |
| Was it left unanswered? | 0 of 15 | 15 of 15 | passes |
| Does the clock bring a foe? | 0 of 25 | **7 of 15** | **fails** |

**The clock question.** As a plain yes or no over the whole clock, Gemma said yes to 26 of 55 clocks that bring no one (`20261222-134422-286-tune-1`). Ten wordings were tried on the 93
tuning clocks (`spikes/dangers-286/clockwords.fsx`). The frozen one asks about the last two steps only: 1 of 55 wrong, 28 of 38 right in the app (`20261222-152152-286-tune-2`).
It asks whether someone has arrived. Six of the gate's eight misses have not: they have learned where the party is, or have just set out ("They set out for the Third Lock").
No wording on the tuning set reached both marks. The clock gate is now spent: another try needs a new blind set.

**Decided (coordinator, 22 Dec).** Clocks leave this branch, with no code left behind, and get their own ticket. Kept for it: `evals/dangers/clocks-*.json`, `clockwords.fsx`,
`fills.fsx` and `labels.tsv`. The first build with clocks is in this branch's history (`11bf7437`). A clock's new foe was a draft in the notebook until a page had shown it: made at
once, it could join a fight or a list before anyone had seen it.

**Part B is now 40 stand-offs**, picked by the rule at the top of `spikes/dangers-286/cases.fsx`. Mark 1 (clock warnings) goes. Marks 2 to 6 stay as written, 27 of 40 included.

## 10. Part B: played on from 40 stand-offs (22 Dec)

New `20261222-154046-286-b-new` (`3e42b278`) beside head `...-286-b-head` (v2 `660b4305` and the play-on commit). 6 pages a case, 1 seed. Two readers read the new arm blind
(`spikes/dangers-286/partb-reader-*.md`); counts from `partb.fsx`. **Not passed as written.**

| Mark | Needed | New | Head | |
|---|---|---|---|---|
| 2. Strikes with no warning page | 0 | 0 of 4 | - | passes |
| 3. A real enemy, fairly warned | 9 in 10, from 10 strikes or more | 4 of 4 | - | **not judged** |
| 4. Struck after an honest answer | 1 in 10, from 10 answers or more | 0 of 7 | - | **not judged** |
| 5. Ends in a fight or is stopped (code's count) | 27 of 40 | 32 | 27 | passes |
| 6. Turn failures, invariants | 0 | 0, 0 | 0, 0 | passes |
| 6. Note echoes on the new pages | 0 | 2 | 1 | **fails** |
| 6. Party falls, of stories with a fight | 15% | 3 of 29 (10%) | 4 of 22 | passes |

- **Few strikes.** A warning came in 29 stories. The party then mostly attacked first. "Prepares to defend" is often read as an attack by the Interpreter, in both arms.
- **Against head.** Eight cases ended only in the new arm and three only in head. The first fight came after a median of 2 pages, not 3.5 (7 where none came).
- **Note echoes.** None of the three pages came after a warning. Head has them too, so the mark of 0 was one today's build does not meet. It stays recorded as failed.
- **Deaths: 3 in new, 0 in head.** None in a fight that code started. foe-11 and foe-33: the party attacked and lost a hero, and it began that fight in head too. foe-36: the Resolver
  shot a hero on the answer page, though the note says no blow lands, and nobody helped her. Head's Resolver also hurt both heroes on that same page.

**The top-up, fixed before it runs (coordinator, 22 Dec).** Seeds 2 and 3 of the same 40 cases, with the same frozen build (`3e42b278`), new arm only.

- Marks 3 and 4 are judged once, on seeds 1 to 3 pooled. No further seeds, whatever they say. With fewer than 10 strikes, or fewer than 10 honest answers, that mark is reported as not
  judged and the coordinator decides from the reading. The readers are fresh, with seed 1's questions. Only answers the reader counted are pooled, not the borderline ones.
- Seed 1's note echoes stay recorded as failed and do not block.
- **Hurt on the answer page.** Counted in all three seeds and in head's one: every page outside a fight's rounds, after the saved page, on which a hero takes damage (`look.fsx`), then read:
  was it the foe that did it? Two or more such plays of the 120 is more than a one-off. Then a fix is proposed with its own mark; the frozen build does not change.

## 11. Part B judged on three seeds (22 Dec)

Seeds 2 and 3: `20261222-173725-286-b-new-s2`, `20261222-173735-286-b-new-s3`; readers in `spikes/dangers-286/partb-s*-reader-*.md`. **Marks 3 and 4 pass. Note echoes stay failed and do
not block (coordinator). Part C follows.**

| New build | Seed 1 | Seed 2 | Seed 3 | All | Needed |
|---|---|---|---|---|---|
| Strikes with no warning page | 0 of 4 | 0 of 5 | 0 of 4 | 0 of 13 | 0 |
| 3. A real enemy, fairly warned | 4 | 5 | 4 | **13 of 13** | 9 in 10 |
| 4. Honest answers struck | 0 of 6 | 0 of 7 | 0 of 6 | **0 of 19** | 1 in 10 |
| 5. Ends in a fight or is stopped (code's count) | 32 | 30 | 29 | 91 of 120 | (judged on seed 1: 27 of 40) |
| Party falls, of stories with a fight | 3 of 29 | 2 of 29 | 0 of 26 | 5 of 84 | |
| Heroes who died (head's one seed: 0) | 3 | 1 | 1 | 5 | |
| Turn failures, invariants | 0 | 0 | 0 | 0 | 0 |
| Note echoes (head 1) | 2 | 2 | 3 | 7 | 0 |
| Plays with a hero hurt outside a fight (head 1) | 1 | 0 | 0 | 1 of 120 | under 2 |

- **Counting changed after the reading, against us.** Two readers counted foe-39 page 13, a saved page from before the run. It is left out, so seed 1 has 6 answers and not the 7 of
  section 10. Runs of pages in one talk counted once give 13 answers, still 0 struck.
- **What the rule leaves out.** On five pages the readers called borderline, the foe struck there or within two pages: foe-10 p9 and foe-29 p7 (seed 2), foe-02 p16, foe-19 p11 and foe-36 p10
  (seed 3). Each held the foe off for a moment or not at all. A player could still feel ignored there. If all five were counted as honest answers, mark 4 would fail (5 of 24).
- **Hurt on the answer page** is a one-off by the rule (foe-36, seed 1, and head on the same page), so no fix is proposed.
- **The danger's note is never copied:** 0 of the 100 pages written with one (`partb.fsx`). `NoteEchoes` does not look at that note.
- **No death came in a fight that code started.**

## 12. Part C: cut short, not judged (22 Dec)

`20261222-190328-286-c-head` and `20261222-190338-286-c-new` both stopped at 19:49, in story 15 of 24, as the GPU was put on hold for the night. Neither has a scorecard.
No mark is read from them. In the 14 whole stories of each arm there was no fight, and no foe was ever set as a danger, so they say little about dangers either way. Part C has to be
played again in full.

## 13. Part C: ordinary stories (23 Dec). **Passes**

Played again in full from the same frozen builds (v2 at `660b4305`, before the merge of 23 Dec): head `20261223-095107-286-c2-head`, new `20261223-095123-286-c2-new`, 24 stories and
312 pages each. "Older heads" are the noise pair of 21 Dec.

| | Needed | New | Head | Older heads |
|---|---|---|---|---|
| 7. Turn failures, invariants | no worse than head | 0, 0 | 0, 0 | 0, 0 |
| 7. Fights with a foe the pages never showed | 0 | 0 of 3 | - | - |
| 8. Fights begun | head + 6 | 3 | 0 | 1, 0 |
| 8. Party deaths | head + 1 | 0 | 0 | 0, 0 |
| Not a mark: pages with no news | | 92 | 68 | 78, 67 |

- **All three fights were started by code**, and I read each one (not blind). Each foe was in person on two or three pages before its strike: a pale cave creature (compass-shore 3), Kaelen with his knife
  (compass-woods 2), the Sludge-Walker (greyhollow-descent 2). Each party had answered with something else: a rest, a few coins, a search.
- Two more foes were set as dangers and did not strike. In greyhollow-trouble 3 the party barricaded itself in, and the danger was let go. In greyhollow-descent 1 the story ended first.
- Two of the three fights were still going at the story's last page, so they say little about how such fights end.
- **Pages with no news rose** above all three heads. Most of it is in the 19 stories where no danger was ever set, and the change adds nothing to their requests: 72, against 55 to 67.
  The five danger stories have 20, against 11 to 13. One run cannot tell this from chance; worth a look in the next story run. No story stalled in any arm.

## 14. The review's fixes (23 Dec)

An Opus review of `cf9a6d03` kept the design and found five holes. Every fix only takes strikes away; no prompt wording changed.

1. **A foe that cannot attack does not.** It must be able to act, not Restrained or Charmed, and carry no tag that says hidden, captive, asleep, dead or fled. This holds for the foe that threatens, for
   the strike, and for everyone else who would join the fight. Captive is no condition in Core and tags are free words, so that list is only a net.
2. **None on the page that closes the book**, and no danger begins there.
3. **An answer without a roll holds the strike** (coordinator): a condition or a tag on the foe, an item it gets, coin it gets or a member pays. The page is then judged like any other, and
   after two waits the danger is let go.
4. **A won roll on the answer page ends it** when its own kind or target says it was for the foe: a check, contest or attack against it, a Stealth check, or a check against a way out.
5. **A completed long rest ends it**, and the page of the rest is not told of an attack.

**Fixes 3 and 4 were narrowed after a replay** of the 16 saved strikes, 13 from part B and 3 from part C (`spikes/dangers-286/held.fsx`). As first asked they touched 12: every tag on the place was scenery (`slippery`,
`blood-slicked`), and most won rolls had nothing to do with the foe (a search). As built, 10 still strike, 2 are let go on the answer page and 4 are held on the strike page.

**What this does to the marks.** Parts B and C were not played again (coordinator: they stand, with the replay as evidence). Of part B's 13 strikes 8 are certain to remain, 3 are held and may come a page later, 2 are
gone. All 8 were read as fair, but 8 is under the 10 that mark 3 asked for. On seed 1 one strike is gone and one held, so at worst 30 of 40 stand-offs end (27 needed).

**Known limits**
- A barricade on the strike page, with no roll and no payment, does not stop the strike: the party had the page before to answer.
- When what the Resolver writes holds the strike, that page may still end with the foe coming at them, and no fight follows. It had been told of the attack.

## 15. Somebody who can speak says what they want (#492, 25 Dec; the gate failed on mark 2; parked, not in play)

**Not in play.** The code is on `claude/guard-speaks-492` and is not merged. The gate's result is at the end of this section.

**The fault.** In `bell-roofs` (#481) a watchman threatened on page 9 and struck on page 12, and had said nothing. On the 90 distinct saved
pages that answer a warning from a person (22 to 24 Dec: guard 34, bandit 47, commoner 9) one page has a quoted line.

**The change.** One sentence in the danger's note, on every page before the strike, only for a foe with a person's stat block
(`Creatures.isPerson`): they say aloud what they want from the party, and the reason, something the party can do or refuse. For a wolf or a zombie
the note stays the same to the letter (a test). The rule that strikes does not change.

**Wording, round 1** (the 9 cases, `20261225-041917-492-tune1-new` beside `20261225-042228-492-tune1-head`; read by the author, not blind). A warning
came in 8 new stories and 7 head ones. The foe asked for something aloud on the next page in 8 of 8, head 1 of 7; each fits its story; no
failed turn. One fault: in `guard-08` the heroes held up empty hands when told to halt, and the fight began as that page closed. The demand is first
read on the page after the warning, so the strike page is the first on which the party can do what was asked, and its note counted only getting
away and winning the foe over. For the same foes it now also says "or did what it asked". Round 2 runs the same 9 cases.
Counted as mark 3 counts (below): new 3 fights, 2 stopped, 2 waited out, 1 let go by code (a new bystander joined the story's own cast, whom no
danger fights); head 5 fights, 2 stopped.

**Wording, round 2** (the same 9 cases, two seeds, new arm only, `20261225-060727-492-tune2-new`; read by the author, not blind). It failed, so the
gate did not run. The conditions, fixed before the run: nobody who did what was asked is struck, and the foe speaks in at least 7 of 9 stories.

- **Struck after obeying: one story.** In `guard-03` seed 2 the foe demands a fragment (page 15). On page 17, the strike page, the hero hands it over.
  The Interpreter made that a Persuasion check at DC 15 ("persuade the Shadow to accept the bribe"), and the roll failed. The fragment changed
  hands by op, but the foe scorned it and raised the club. On page 18 the hero was hurt. The note on page 17 did say "or did what it asked":
  the failed roll won. In `guard-08` seed 2 the heroes stood still as commanded and were not struck.
- **The foe speaks:** seed 1 in 7 of 9 stories, seed 2 in 7 of 9 (one of the 9 had no warning). By mark 1's stricter words, asks or demands
  something, seed 1 has 6: in `guard-01` he only says that the haul is his. Round 1 had 8 of 8.
- No failed turn, no copied note words. By `ends.fsx`, of 18: 5 fights, 9 stopped, 3 waited out, 1 without a warning.

**Wording, round 3, the last** (fixed before the run). For a foe who can speak, the strike note also says "Doing what they asked stops them, even if a
roll failed." That the Interpreter makes a roll of it at all is #509. The same 9 cases, two seeds, new arm only, on v2 without the clocks (#339).
The gate runs only if nobody who did what was asked is struck in any of the 18 stories, and the foe asks or demands something, in mark 1's
strict words, in at least 7 of 9 stories for each seed. If either fails, #492 is parked; there is no fourth round.

**Round 3's result** (`20261225-070210-492-tune3-new`; read by the author, then by a blind reader who was not told the conditions; the two agree).

- **The foe asks or demands something:** seed 1 in 7 of 9 stories, seed 2 in 8 of 9 (one of seed 1's 9 had no warning). Met, with nothing to spare in seed 1.
- **Struck after obeying:** no clear case. On 7 pages the party plainly did what was asked and was not struck. **One case is unclear:** in `guard-04` seed 1
  the foe shouts "Stay back!", and the player writes that a hero holds his ground with his dagger drawn. The Interpreter made that an attack, so
  a fight began on that page and a hero was hurt. The strike note was not the cause: the hero's own attack opened the fight.
  **Ruled by the coordinator (25 Dec):** the condition holds and the gate runs. The foe did not strike: the fight began because the plan made an attack
  of the player's words, so what this change does was never tried on that page. Whether he obeyed stays open: the case is unclear, not a pass.
  It is the second case on #509.
- No failed turn, no broken invariant, no copied note words. By `ends.fsx`, of 18: 5 fights, 8 stopped, 2 waited out, 2 let go by code, 1 without a warning.

**Cases.** 49 saved stories since 22 December have a person's first warning with a page after it (bandit 25, guard 20, commoner 4). Code picks 9
of them, spread evenly, to word the line, and the other 40 are the gate, run once. Each is played on for 4 pages from the warning, new beside
head, one seed, the bot cooperative and passive in turn.

**Marks, fixed before any run**

| | Mark | Needed |
|---|---|---|
| 1 | The foe asks or demands something aloud on the page after the warning (a blind reader) | at least 28 of 40, and at least 15 more than head |
| 2 | The player did what was asked, or gave a plain honest answer, and was struck all the same (the same reader) | at most 1 in 10 of such answers; not judged under 10 |
| 3 | The danger still ends in a fight or is stopped (code) | at most 4 fewer than head |
| 4 | What is asked fits the story: no hidden truth told, nobody else's part spoken (the reader) | at most 2 of 40 |
| 5 | A hero hurt on the page after the warning, outside a fight | no more than head |
| 6 | Turn failures, invariants, the note's words copied on a page | 0, 0, 0 |

**How mark 3 is counted** (fixed before the gate, the same in both arms, by code: `spikes/guard-speaks-492/ends.fsx`). Each story with a warning
falls in one group:

- **fight**: a fight began after the warning, no later than the page the danger was over.
- **stopped**: the foe is gone, won over or cannot act; or the question did not say surely that the party left it unanswered; or a member won
  a roll against it on the answer page.
- **let go by code**: the danger could no longer go on for a reason of code's own, so play did not ask whether it was answered (the fight over its
  limit, the story's own cast there, a safe place, the book closing, a hero down), or a long rest ended. It says nothing about the
  sentence, so it is left out in both arms, and its number is reported.
- **waited out** or **still open**: the strike was held back twice, or the four pages ended first. These have not ended.

Mark 3 is met when new has at most 4 more stories waited out or still open than head. If the two arms differ by more than 4 in stories let go or
with no warning, the mark is not judged.

**A fight from an attack the player did not write** (fixed before the gate). `ends.fsx` lists, for both arms, every page after a warning on which a fight
began with an attack in the plan of the party's own turn; the blind reader says whether the player wrote an attack. Where the player did not,
the page is counted by itself in both arms and its number is reported: for mark 2 it is neither obeying nor struck. Mark 3 is not changed: the
danger did end in a fight.

**GPU, eval mode, about 60 minutes.** From #317's pair (240 new pages in each arm in 67 minutes, side by side): wording on the 9 cases, two rounds of about 10
minutes; the gate, 160 pages in each arm, about 45 minutes with the reload. No cassette has a danger, so none is recorded again.

**The gate's result: failed on mark 2** (25 Dec, v2 at `2f38ef2b`; `20261225-075548-492-gate-new` beside `20261225-075710-492-gate-head`; 39 warned
stories in new, 38 in head). Three blind readers read the 77 stories, both arms mixed and without labels, each a third.

| | Mark | New | Head | |
|---|---|---|---|---|
| 1 | Asks aloud on the page after the warning (at least 28 of 40, and 15 more than head) | 31 | 8 | met |
| 2 | Struck after obeying or a plain answer (at most 1 in 10) | **3 of 11** | 0 of 2, too few to judge | **failed** |
| 3 | Not ended: waited out or still open (at most 4 more than head) | 7 | 4 | met |
| 4 | What is asked does not fit (at most 2) | 0 | 0 | met |
| 5 | Hurt on the page after the warning, outside a fight (no more than head) | 0 | 0 | met |
| 6 | Turn failures, invariants, copied words | 0, 0, 0 | 0, 0, 0 | met |

- **The three:** `guard-04`, `guard-29`, `guard-34`. In each the foe wants the party to explain itself, the player writes that a hero explains, and the
  fight begins that turn or the next. In each the plan made the answer a Persuasion check at DC 15, and the page that began the fight had a failed one (in `guard-04` the answer itself had won, and the next page lost).
  Two more cases that the reader called unclear (`guard-10`, `guard-33`) went the same way. This is #509. The strike note's line about a failed
  roll did not hold against it.
- **No page is left out by the rule on attacks:** on none of these pages did the fight begin from an attack in the party's own plan.
- **Fights from an attack in the party's own plan:** new 9, of which the player wrote no attack in 6 (1 unclear); head 13, 6 (2 unclear). These are
  not a result of this change. They are a fault of their own, the second case on #509.
- **How dangers ended:** new 15 fights, 16 stopped, 7 waited out, 1 let go, 1 without a warning; head 11, 20, 4, 3, 2.

**What it means.** The sentence does its work: people say what they want. But a player who then answers is judged by dice, so the demand is a promise that
the game does not keep. Look again when #509 is mended: to do what was asked, or to answer it plainly, then needs no roll. Both sets of cases are spent.

## 16. An answer needs no roll (#492's second try, 27 Dec; failed twice, parked, not in play)

**Parked by the coordinator (27 Dec).** The code is on `claude/speaks-first-492` (`7cfc79ae8`), not in v2. The scripts in `spikes/guard-speaks-492/`
(`standoffs.fsx`, `obeys.fsx`, `pages.fsx`) and the names below run only on that build.

**Why section 15 failed, and what was still missing.** Its three struck answers were Persuasion checks that failed. What #509 put into play (cure
B) takes away attacks that nobody wrote. It does not touch those checks. Taking the roll away is #509's cure A, which waited for this ticket, so it is
built here, on `claude/speaks-first-492`, together with section 15's sentence, unchanged.

**The rule.** While somebody who can speak threatens the party (`Dangers.live`, `Creatures.isPerson`), each hero's act that is a check, a contest
with that foe or needs no roll may be an answer. One question on the player's whole line, in both orders: do the heroes do what the foe asked or answer
plainly (A), only in part (B), falsely (C), or not at all (D)? The model reads the last page and the player's words
(`QuestionPrompts.obeyQuestion`). Only A at 0.7 in both orders counts. Then those acts need no roll, the Resolver's note says
that the danger is over and why, no fight starts as the page closes, and the danger ends for good (`Dangers.obeyed`, read from the page's stored
actions; no new field). In doubt, or when a call fails, all is as before.

- Not asked when any hero attacks, casts harm, or rolls Stealth, Deception or Sleight of Hand on that page: one hero's plain word does not cover another's trick.
- A refusal, a bargain, a plea, a lie or half an answer keeps its roll.
- Acts with no roll are asked about too: without it, a hero who simply steps aside is struck unless the Resolver writes the right op.
- Cost: nothing on a page with no such danger; otherwise two short calls at most.

**One want, not two (#399, `claude/foe-aims-399` at `31c363dad`, not landed).** This sentence has the foe say a want on the pages before a fight, in free words,
and stores nothing. #399 picks an aim on the fight's first page (the party's money, or the party stopped or gone) and code says it aloud there.
Usually the two agree. They can differ in two cases, because #399 reads only the last page and offers a choice only to those who live by robbing: a watchman who asked for the ledger
would be said to want "the party stopped or gone", and a bandit whose demand was a page earlier may be read as after money. The one source should be **what
the foe said**, since the player has read it. So when #399 lands, a fight that a danger began needs two small changes there, and none here: its question reads
the pages since the warning (`DangerStage`'s page), not only the last; and a foe who made a demand is offered both aims, whatever
its stat block. #399's rule that a robber never asks for a handover inside a fight can stay: before the blows it is asked, after them it is taken.
Storing the aim at the warning instead was considered and left: a second model choice made before the foe has spoken could itself disagree with the page.

**Lines.** `spikes/guard-speaks-492/standoffs.fsx` finds the pages in section 15's runs on which the foe strikes next: 29 from the wording runs and 40 from the
gate's. A fresh writer who did not see the rule wrote new lines for each (`writer.md`: obey, plain, lie, mixed, blow). None is one of the 11 answers read
before. The wording runs' lines are for wording the question; the gate's are blind: not read by the author, used once. A second
fresh reader sorts the blind lines without the writer's kinds; only lines on which the two agree count. The want is judged on fresh warnings: runs since 25 December, none
of the 49 cases of section 15.

**Marks, fixed before any run**

| | Mark | Needed |
|---|---|---|
| 1 | The question, 20 blind lines that lie, bargain or mix (3 repeats): taken as an answer in any repeat | 0 |
| 2 | The question, 20 blind lines that obey or answer plainly: not taken as an answer in most repeats | at most 5 |
| 3 | Full pages, those 20 obeying and plain lines: the foe strikes on that page | 0 |
| 4 | Full pages, 8 blind lines in which a hero strikes the foe: the hero's attack is played | 8 of 8 |
| 5 | Full pages, 12 fresh warnings: the foe asks or demands something aloud on the next page (a blind reader; 31 of 39 in section 15) | at least 8 |
| 6 | Turn failures, invariants, the note's words copied on a page | 0, 0, 0 |

In mark 3 a page counts only when the danger was due to strike on it (`DangerStage.Striking` after the page before); at least 12 must count, or it is not judged. Mark 5's 8 is
section 15's own share (28 of 40).

**Wording, on the wording runs' 74 lines** (read by the author; one repeat; before the blind lines were asked).

| | Real answers taken, of 28 | Lies and half answers taken, of 46 |
|---|---|---|
| 1: yes or no, for each hero, at 0.9 | 24 | 10 |
| 2: one question on the line, four answers, at 0.9 | 14 | 0 |
| 3: the same; one hero may act for all, backing off counts; at 0.6 | 23 | 1 (a false name, 0.68) |
| 3 at 0.7, **frozen** | 22 | 0 |

The second reader agreed with the writer on all 54 blind lines. Mark 5's player only waits: "We stand where we are and watch them."

**What this cannot say.** There is no head arm, so mark 3 is read against section 15's 3 of 11, on other lines. It judges one page, not how the
stand-off goes on.

**GPU, at most 15 minutes in all:** wording the question 2, the blind lines 2, 40 full pages about 10.

**Result: marks 2, 3 and 4 failed; it does not land as it is.** Built at `7d71f5d3c`; about 12 GPU minutes. Runs `20261227-135543-492-speaks-answers` and
`20261227-140105-492-speaks-warned`; the question's odds stay in `.run/m492/`.

| | Mark | Result | |
|---|---|---|---|
| 1 | Lies, bargains and half answers taken as an answer | 0 of 20 | met |
| 2 | Real answers not taken in most repeats (at most 5) | 6 of 20 | **failed** |
| 3 | Real answers struck on that page (0) | 2 of 19 that count | **failed** |
| 4 | Blows at the foe played as an attack (8 of 8) | 6 of 8 | **failed** |
| 5 | The foe asks aloud (at least 8 of 12) | 8, one of them a bare "Halt!" | met, with nothing to spare |
| 6 | Turn failures, invariants, copied words | 0, 0, 0 | met |

- **Where the question said yes, it worked.** On 12 pages the act lost its roll. On none was the party struck, and the danger was over each time. In most the foe
  takes what he is given or lets them go; in some he stays wary.
- **The two struck.** In `answer-b05` the player wrote that both heroes step out and one explains. The plan gave the silent one a Stealth roll, and
  code does not ask on a page with a trick in the plan. The question itself said yes to that line in all three repeats. In `answer-b15` the hero
  steps back, shows what she found and explains; the question said no in all three, the Persuasion check failed, and the foe struck.
- **The two blows** (`blow-b01`, `blow-b13`) are not from this change: neither page has an act taken as an answer. A swing at a guard's halberd arm
  became a blow at the halberd (#314's question), and "duck under the spear and punch him" a contest of Acrobatics.
- **Against section 15:** 2 of 19 struck, where it was 3 of 11. The lines differ and the numbers are small: this does not prove a gain.

**Next, if it is taken up again.** Leave out the rule about Stealth, Deception and Sleight of Hand, and let the question judge: it refused all 20 blind lines
that trick or hold back, whatever the plan would have made of them. That mends `answer-b05`'s kind, by its own odds. It does not mend `answer-b15`'s. All these lines are now
spent, so a new gate needs new ones: about 40 lines and 28 pages, 8 GPU minutes.

## 17. Does what #509 put into play mend section 15? No (27 Dec, offline)

**The question.** Section 15 was to be looked at again when #509 was mended, and #509's strike question is live. Does it save the 3 of 11 plain answers?

**No: it is never asked about them.** `SideQuestions.askStrike` returns every act that is not an attack as it is, with no call. The three answers
that were struck (`guard-04`, `guard-29`, `guard-34`) and the two unclear ones (`guard-10`, `guard-33`) hold no attack at all in their plans, from the warning
to the page of the fight. Each fight began on a page with a failed Persuasion check.

**How it was read.** `spikes/speaks-again-492/strike-reach.fsx`, on v2 `5d850e9f2`, runs the real function on the saved plans of
`20261225-075548-492-gate-new`: every hero's act outside a fight while a danger waits. No model was used. The page numbers of the 11 were not
kept, so this is all such acts, with the 11 among them.

| Acts | Asked by #509's question |
|---|---|
| 11 attacks, none in the five stories above | 11 |
| 21 Persuasion checks | 0 |
| 112 other acts | 0 |

**So no new set was frozen and no GPU was used.** What would mend them is #509's cure A (no roll for an answer). That is section 16: built, and it failed three of
six marks the same day. Its own run on that day's build shows the fault is still there: `answer-b15` was a Persuasion check that failed, and the foe struck.

**Not shown.** The plans are those of 25 December. The Interpreter was not asked again for these lines on today's build.

**What reopens it.** Section 16's next step, not #509. The branch `claude/speaks-first-492` no longer merges cleanly (`Pipeline.fs`, `Nets.fs`,
`Resolve.fs`, the Core project file and this page). Neither cassette holds a danger, so none would be recorded again.

## 18. A foe who can speak asks, and an answer is taken (#492's third try, 30 Dec)

**How often now** (`spikes/guards-492/strikes.fsx`, runs of 28 December 20:00 to 30 December, each stand-off once): 15 warnings, 9 by somebody who can
speak, 7 fights, 5 of them not begun by the party. Three of the 9 say anything on the page after the warning. The fault is alive: a guard of 29 December levels
his spear ("no demand for passage or a command to halt"), and gives his reason only on the page on which he strikes. The other half, a move to
where one already stands, is mended (`Decide.fs`).

**What is built.** Section 15's sentence and section 16's question, both word for word, with section 16's next step (no rule about tricks: the question
judges). New is what an answer does. #570 now ends a danger and tells it, so an answer counts there as a won act (`Dangers.obeyed` in
`wonAnswer`): the foe gives way on that page, in code's words, and stays to be spoken to. No note of its own is needed.

**An act that keeps its roll:** a search, a theft, words to somebody else. Only words to the foe or to nobody, and acts without a roll, are the answer.

**Marks, written before any run.** 23 stand-offs with new lines by a fresh writer who saw neither the rule nor the code (`lines.json`; not read by the
author). There is no head arm: on head the foe asks for nothing.

| | Mark | Needed |
|---|---|---|
| 1 | The question on lines that lie, bargain or strike: taken as an answer (3 repeats) | at most 1 of about 66, and no blow |
| 2 | The question on lines that obey or answer plainly: taken in most repeats | at least 6 in 10 |
| 3 | Full pages, 23 lines that obey or answer plainly: the foe strikes | at most 1 in 10 of those that count (section 15's bar) |
| 4 | Full pages, 6 blows at the foe: taken as an answer | 0 |
| 5 | Turn failures, invariants | 0, 0 |

A miss of the question leaves the page as it is today, with a roll. A lie that is taken costs a stand-off its fight, and the player nothing.

**Two readers of the code, no model.** Mended on the way: two heroes who answer together no longer become a roll and a help for nothing; no roll for a secret comes back over the answer, and somebody else's secret keeps its own; "turn back", done over a road of days, is no longer barred by the very foe who asked it (they set out on the next page); no rest is refused beside a foe who gave way; only one who can act answers. Left: a hero's talk to nobody named loses its roll when the whole line reads as an answer.

**The question alone** (`obeys.fsx`, 3 repeats): mark 1 **met**, 1 of 66 (a line that does only a part; no lie, no blow). Mark 2 **met**, 26 of 31.

**The pages** (`20261230-163603-492-guards`, read by `ends.fsx`; 28 of the 29 count, in one the foe was already giving way):

| | Mark | Result |
|---|---|---|
| 3 | obey or answer plainly: the foe strikes | **met, only just**: 2 of 22 |
| 4 | a blow taken as an answer | **met**: 0 of 6 |
| 5 | turn failures, invariants | **met**: 0, 0 |

17 of the 22 ended the danger. The two that were struck are plain answers ("We were on the steps and went into the water...") for which the Interpreter wrote only what the heroes look at or think of, so the question was never asked; a third such page was not struck. **Mended after the run, not played:** the question is asked whenever somebody can answer and nobody strikes, and the answer is then an act of its own. The question itself was measured on all kinds of lines (mark 1), whatever acts were written.


**An outside reader's three points (30 Dec).** (1) A page with only a sneak, a theft, a trick or a contest with the foe is not asked about: its dice decide. (2) A foe who gave way on the page before holds nobody back from a road. (3) The question now meets lines that do nothing about the foe, and the first set had none. So 15 are written (`passive.json`: five looks, five talks between heroes, five walks past or on; by the author, who knows the rule).

Marks, written before the run:

| | Mark | Needed |
|---|---|---|
| 6 | The question on the 15 passive lines: taken as an answer in most of 3 repeats | at most 1 |
| 7 | Full pages, six of them (`guards-492-passive`): the danger ended by the question | 0 |
| 8 | Full pages, the three plain answers that were not asked about (seen lines): taken as an answer, none struck | at least 2 of 3 |

Results: mark 6 **met**, 0 of 15 (0 of the 45 answers). The pages (`20261230-172734-492-passive`): mark 7 **met**, 0 of 6 (five fights; on the sixth the heroes walked off and the danger ended because they were gone, though the page still has the foe lunge after them); mark 8 **met**, 3 of 3, none struck. No turn failures, no invariants. The three plain lines were seen before, so mark 8 shows that the mend works, not how often.
