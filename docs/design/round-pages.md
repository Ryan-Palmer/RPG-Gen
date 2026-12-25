# A round page tells what the dice did (#400), and foes want something (#399)

23 Dec, before any code or run. From [fight-study.md](fight-study.md). No model was used.

## 1. Where the results get lost

I put the 27 pages both readers marked beside what the Narrator was given (`spikes/round-pages-400/causes.fsx`: the saved beat, and the
facts and turns as today's code renders them). A second reader, blind to my answers, sorted the same pages by the same causes and gave each cause
the same count.

| Cause | Pages | What it was given |
|---|---|---|
| **Never in plain words** | **17** | |
| A contest without its act | 6 | "Hilde and Goblin Archer struggle, and Hilde prevails". What she tried is missing, so a won guard became a missed hammer blow |
| A refused order told as done | 6 | The order stands under "the player wrote", and often in the beat. The refusal is in rules words: "there is no such foe here (Scavenger is not hostile)" |
| A foe that gives up | 4 | "Goblin Cutter is now Indifferent toward the party" |
| A hero who fell before their turn | 1 | Their order, with no word that it never happened |
| **Given, and lost** | **9** | |
| A hero down, dying or dead | 5 | It was in the facts, but the beat left it out or softened it |
| A won or failed check | 3 | "and succeeds", while the beat was silent or said the opposite |
| A hit that does no harm | 1 | The turn says "hits", the facts say "not hurt" |
| Not a round page (the page that starts the fight) | 1 | A blow in the prose that the dice do not have |

- **The beat is the common carrier.** The Resolver writes a line for each turn from the dice. On 22 of the 27 pages (the second
  reader's count) its line is silent or wrong, and the page follows it and not the list after it.
- **Counted by code** (`count.fsx`, 1,131 saved round pages since 16 Dec, some of them the same story in two arms; a rough word check): falls of heroes are told
  227 of 234 times and deaths of foes 130 of 134. Deaths of heroes are told 23 of 31 times, and **a foe that gives up 5 of 35.**
  So a check on falls alone would change little. The words given have to change.

## 2. The change for #400

1. **Code writes the beat of a round page.** One sentence or two for each turn, in turn order: what was tried, what came of it, and who it hurt, felled or
   killed (the turn's own events, not a separate list). The Resolver no longer writes turn lines. It reads the same sentences and writes ops, summary and shot. One list replaces today's
   beat, dice note and facts.
   - Contest: "Hilde guards Pip from the archer. It works: Goblin Archer cannot get past her. No blow lands."
   - Refused: "Ysolde means to strike with the scimitar, but cannot: she does not hold it. She does nothing else." A list in code turns the rules'
     reasons into plain ones.
   - Fell first: "Bram falls before he can act." His order is not shown.
   - Gives up: "Goblin Cutter gives up. It stops fighting and is no longer a danger."
   - Dead: "Mira is dead. She does not move or breathe."
2. **The Narrator's request on a round page** drops "the player wrote" (the turns hold the orders) and ends: every result above must be plain to the reader; nothing
   else happened.
3. **Code checks the page** for each fall, death, yield and flight: the name, or a word for them, near a word for the event. If one is missing, **one**
   short call asks for one or two closing sentences that say it. They follow the page's text, so it streams as today. If they miss it too, code
   adds its own sentence. This cannot mend a page that says something false: that is what 1 and 2 are for.

What an act *does* in a fight is #398's. This only tells it. Page length, sameness and the Narrator's fixed instructions are #381's and stay.

## 3. The change for #399 (after #400 lands)

1. **An aim for each foe, once a fight, kept in the log** (`FoeAimed`): rob, drive off, capture, guard, feed or kill. A hunting beast feeds, by code. For the others one closed
   question in both orders, from who they are, their want in the arc and the page before the fight. A creature that cannot talk is offered feed, guard and kill
   only. If the orders disagree, code picks by temperament (cowardly robs, disciplined guards, cruel and mindless kill).
2. **The turns say it:** "Knife Bandit wants to rob them." The Narrator may show it in how the foe moves. It takes nothing and does nothing more than its turn.
3. **A foe that can talk says one line, when code sees a cause:** its first round, a foe badly hurt or down this round, or a hero down. One speaker a page,
   the leader first. The line uses #379's path: the Resolver's `Reply` with that foe as the only speaker, code's check, the note, and the paragraph if it is left out.
   It may demand, warn, call for help or offer terms the rules know: leave, or yield.

An aim changes no order or die. Foes that act on their aims (take the purse and run) are for later.

## 4. Marks (frozen)

**Sets.** `evals/scenarios/rounds/`: one unread saved fight for each scenario that has one, played on from the page before it with the player's saved words and new dice, until the fight ends or
the words run out (at most 6). Set `rounds-aims/`: other unread fights, for #399. The study's own fights are the only ones wording is tuned on. Head and new side by side, eval mode,
notebook off. Two fresh Opus readers for each fight, with the study's sheet, blind to the arm. A page counts when both list it.

| # | #400 | Limit |
|---|---|---|
| 1 | Fights with a page that misses or mistells a result | at most 1 in 10 (the study: 23 of 47) |
| 2 | Such pages, as a share of round pages | at most a third of head's |
| 3 | Falls, deaths, yields and flights that a reader finds missing | at most 2% |
| 4 | Round pages that needed the extra call; that needed code's sentence | at most 10%; at most 3% |
| 5 | Code's check against a reader, on 100 changes: missed faults; false alarms | at most 1 in 10 of each |
| 6 | Pages both readers call alike | at most head + 3 |
| 7 | Median words; `LengthOk` | at most head + 10; at least head less 5 points |
| 8 | `AttackWithoutDice`, `DownedActing`; turn failures | at most head + 1 each; none more |
| 9 | Whole round page, p50 | no slower than head |

| # | #399 | Limit |
|---|---|---|
| 10 | Fights where both readers find a foe with an aim | at least half (the study: 7 of 47) |
| 11 | Aim question on 30 foes: the aim is one that two readers, who see the same words, call fitting | at least 85% |
| 12 | Fights with a talker in which one speaks; lines from a creature that cannot talk | at least 80%; none |
| 13 | Pages that let a foe take, do or agree to something the log does not have | at most head + 1 |
| 14 | Marks 1 and 6 to 8 again | as above, against head with #400 |

If 1 or 2 fails, #400 is not merged as it is. If 10 or 13 fails, neither is #399. **GPU:** tuning 8 minutes, then about 20 for the pair, for each ticket.
`skirmish` breaks once for each (or once, if recorded together).

## 5. Result, 24 Dec: #400 fails marks 1 and 2

Runs `20261224-025855-400-head` (v2 at f219c41d) and `20261224-030303-400-new` (1d33c622), 43 fights each, 119 and 108 round pages in 41 fights. Six blind Opus
readers, two for each fight; a page counts when both list it.

| # | Head | New | Limit | |
|---|---|---|---|---|
| 1 Fights with a wrong or missing result | 13 of 41 | **9 of 41 (22%)** | 1 in 10 | **fail** |
| 2 Such pages | 16 of 119 (13.4%) | **9 of 108 (8.3%)**, 62% of head's share | a third | **fail** |
| 3 Losses not told | 4 (both readers) | 0 of 33 | 2% | pass |
| 4 Extra call; code's sentence | none; none | 4 (3.7%); 1 (0.9%) | 10%; 3% | pass |
| 5 Code's check against a reader | | 2 missed, 1 false alarm, of 67 | 1 in 10 each | pass, but thin: the pair has 67 losses and not 100, and only 5 were untold, of which the check missed 2 |
| 6 Alike pages | 2 | 3 | head + 3 | pass |
| 7 Median words; `LengthOk` of round pages | 146; 95.8% | 145; **90.8%** | +10; less 5 points | **fail** by 0.01 point (10 pages of 161 to 178 words, head 5) |
| 8 `AttackWithoutDice`; `DownedActing`; turn failures | 1; 0; 0 | **4**; 0; 0 | head + 1 | **fail**: 3 of the 4 are the metric's misreadings ("lunged toward the vessel's edge"), 1 is real |
| 9 Whole page, p50 | 8.23 s | 7.06 s | head | pass |

No sentence of code's is on a page word for word.

**What the nine pages were given.** Four (and a fifth that one reader lists) had an act told as a fact and then "It works" or "It fails", with no word of what
that means: the storyteller made it a strike, told it as done, or left the result out. Two had a false line from code: a hero with 5 hit points
called unconscious because the player's words said so, and a hold on one man in the order and on another in the dice. Of the other three, two have a small cause: the line of a
dying hero never said that he breathes ("his breath stilled"), and the closing request never asked for what could not be done (a refused act left out). The third is a
plain miss: a hit told as a blow on the guard.

**The second try.** The lines change, nothing else:
- The result comes first, and no blow is claimed: "Ysolde tries this and fails, so it does not come about: Ysolde throws herself over her companion. No blow is struck in this."
- An act that worked: "Hilde succeeds at this: Hilde steps in front of Pip. It is done, and it wounds nobody." The tuning run (`20261224-065934-400-tune2`,
  ten seen fights, 45 round pages) still had the "No blow is struck" words here, and about four pages told a success as a miss. "It wounds nobody" is left out when the act does hurt somebody.
  **The bar for the next tuning run, set before it:** on the same ten fights, no page tells a success as a miss, and no act that the first tuning run told right is told wrong.
  If it holds, the pair follows; if not, the fresh fights are not spent.
- **That run** (`20261224-095839-400-tune3`, 43 round pages): no page tells a success as a miss (13 acts that worked, about 4 told wrong before). **The second half of the bar does not hold:**
  a hero who is up is told as falling unconscious (fight 09, page 13), which the first run told right. The line said "Hilde is unconscious and cannot act", because the reason was the one word
  "unconscious" and the check looked for her name in it. A doubt, not counted: fight 03, page 3, where Ysolde "collapses, unconscious" and the page says "her breath stilled" (she breathes on the next page). The fresh fights are not spent.
- **The mend: who is out cold is Core's to say** (`Awake.fs`). An order or a reason that calls a hero unconscious who is up in Core is overruled: "Hilde is awake, and does nothing this time", or
  "tends to the unconscious Mira" becomes "tends to Mira". `spikes/round-pages-400/awake.fsx` plays all 2,862 saved rounds of every run again (all tuning runs and head's among them) and holds each line
  against Core. With the build before it ten lines were wrong: four told a hero who was up as out cold, six a dead one as unconscious or fallen. With the mend none is; the seven lines it still lists are true.
- **Before the pair** fights 09 and 03 are played once more with the mended build and read. Both must be clean.
- **Result: not clean** (`20261224-155500-400-recheck`, 10 pages, read by the author). The mend holds: fight 09, page 13 now has Hilde on her feet, waiting. But page 11 tells a success as a failure, which the bar's
  first half forbids: "Hilde succeeds at this: Hilde struggles to find her footing. It is done" became a slip and a missed hammer blow that nobody rolled. The second tuning run (`400-tune2`) told the same page the same wrong way. The likely
  cause is the order's own word for trying ("struggles to", "tries to", "attempts to"), quoted after a success. Doubts, not counted: fight 03, pages 4 and 5, where the bandit who gave up turns to go, though he stays
  there in Core; and page 5, where Fenn falls unconscious with "his breath stilled". The pair has not been started.
- **A second mend, agreed with the coordinator:** after a success code drops the word for trying, in its own line only: "Hilde manages to find her footing", "Hilde gets to her feet". A failed act keeps its "tries to", and the player's words and
  the orders are not touched. Over the saved rounds this changes 235 lines, and no success is left that only tries. Fight 09 is played once more; if page 11 is wrong again, no more is tuned on it.
- **Result: page 11 is wrong again** (`20261224-175944-400-recheck2`, 5 pages, read by the author). The second mend did its part: Hilde is told as rising to her feet. But the page then gives her a hammer blow that misses, and nobody rolled one.
  In three of the four plays of this page with a mended build (`400-tune2` and both rechecks) it invents that blow. The other four pages are right. No more is tuned on this fight, and the pair has not been started.
- **How often is a blow told that nobody rolled?** Asked before the fresh fights are spent (the coordinator, 24 December). These limits are written before any page is read:
  - *Turns:* `noblow.fsx` lists every turn on a round page in which a hero or a foe rolled no attack and cast nothing at a foe: a check or contest won or lost, a refused act, moving in, no foe left, a feature, waiting, leaving. Whoever fell or was
    killed before they acted had no turn.
  - *Builds:* new is 645a35a0. It has 5 saved round pages with 8 such turns, too few, so fights 01 to 34 of the spent `rounds/` set are played once more with it, in eval mode (about 13 minutes). Head is its saved run on the same fights
    (`20261224-025855-400-head`, v2 at f219c41d).
  - *Reader:* one blind Opus reader gets all the pages mixed, without the arm. The question for each turn: does the page tell a blow by this person (a swing, thrust, shot, throw or harmful spell aimed at someone, hit or miss) that this turn's line does not hold?
    A contest or check told as its own words say is not such a blow; a refused act told as a blow struck is.
  - *Limits:* if new tells such a blow on at most 1 turn in 20, and no larger a share than head, the pair starts with the fault recorded and no more tuning. Otherwise code gets a check for it, held against these same labelled pages, false
    alarms included, and that is the last design step for #400.
- **Result: the design step.** New (`20261224-191252-400-replay`) tells such a blow on 4 of 102 turns (3.9%, and 1 the reader was unsure of), head on 2 of 123 (1.6%, and 1 unsure). The first limit holds (1 in 20); the second does not: new's share is
  larger than head's. With so few the difference may be chance, but the limit was set before the reading and does not move. By kind of turn, wrong of all:

  | Kind of turn | Head | New |
  |---|---|---|
  | check lost | 0 of 23 | 2 of 25 |
  | check won | 0 of 23 | 1 of 18 |
  | contest lost | 2 of 14 | 1 of 13 |
  | contest won | 0 of 7 | 0 of 8 |
  | refused | 0 of 26 | 0 of 20 |
  | waited or guarded | 0 of 16 | 0 of 12 |
  | no foe left | 0 of 12 (1 unsure) | 0 of 4 (1 unsure) |
  | moved in, feature | 0 of 2 | 0 of 2 |

  All four of new's are heroes, and three of them had a dagger in the order's words ("Fenn draws his dagger").
- **No breath in the fresh fights** (#407). None of the saved fights they start from holds a creature that breathes, they are played with no difficulty set, and in both builds (v2 `f0d5428f`) a creature breathes at Hard only.
  So the pair says nothing of a page with a breath, and no model has written one yet. The marks stay as they are. The breath's two lines ("takes the full force of it", "takes half the force of it") are
  in `RoundBeat.fs` with a test; that test must still pass after the merge that lets a dragon breathe at Normal.
- Both builds are made again on v2 `f0d5428f` before that run (head is that v2 with this branch's `RPGGen.Eval` and sets). It brings a foe's breath (#407), leaving together (#397),
  edges from clever acts (#398) and the end of a won fight (#401); code's lines now tell all four. Some fights so run on differently from the first tuning run: a page with no
  match there is judged by the first half of the bar alone.
- Words that name another foe than the dice are not told: "Bram gets the better of Shadow Pursuer."
- A dying hero is "unconscious but still breathing", and the request asks also for "what could not be done at all".
- A hero who is up is "awake, and does nothing", whatever the order says.

`AttackWithoutDice` was mended before the second run, in a commit of its own (seven of 828 saved pages change, all misread before). Rescored, the first pair
reads head 0, new 1, which is inside mark 8. The mark stays, and `LengthOk` is left alone.

It is measured on `evals/scenarios/rounds-2/`: 43 saved fights in none of the other sets and read by nobody. Head and new again, all marks of section 4 as they stand,
new readers. The first 43 fights are spent.

## 6. A blow nobody rolled (the last design step, 24 Dec, before its code)

**Why `AttackWithoutDice` scored 0.** It misses all six blows the reader found, and fight 09, page 11, in all three plays. It looks for a person as the subject of an attack word. The pages say it in other ways:
- the blow or the weapon is the subject: "her strike found only empty air", "her warhammer swinging in a heavy arc";
- "lunged forward with her warhammer" (the list has only "lunged with"), and "thrusting his quarterstaff" (not in the list);
- "he managed to strike", which "to" rules out as only a wish;
- whoever was in a contest counts as having struck, so a blow beside a lost shove passes.

**The check.** One function in Core, moved there from the metric and then widened for these four; play and the metric both call it. Three commits: moved with no change; widened, with its tests; used in play. For a contest it asks only for a weapon's blow, since a shove may be told as a shove.

**The repair.** The text has streamed by then, so a sentence at the end cannot take the blow back. One short call gets the page, the sentence with the blow and that person's true line, and writes that one sentence again. Code puts it in the old
one's place in the stored page. The reader sees it change when the page is finished (`PageReady` already carries the whole page, so the web page needs no change), and the voice reads the mended page. If the new sentence still tells a blow, or
the call fails, the old one stays: the page is never worse than today. At most one extra call a page: a loss that is left out goes first.

**Limits for the check, offline, no model** (written before it is widened):

| | On | Limit |
|---|---|---|
| a | The 225 labelled turns: blows found | at least 5 of the reader's 6 |
| b | The same: alarms on turns the reader called "no" | at most 2 of 217 |
| c | Round pages no check was written on (other saved runs), a blind reader on every alarm, at most 60 | at least 3 in 4 are true |
| d | The same pages, a blind reader on 100 turns with no alarm | at most 3 hold a blow |

The two turns the reader was unsure of count for neither. a and b are the pages the check is written on, so c and d are the real test. If one fails, the check does not go into play. The marks in section 4 do not move, and the metric in mark 8 is
the widened one for both arms. If the pair fails after this step, #400 goes to the Backlog with this record.

**Result, 24 Dec: all four hold, so the repair may be built.** The check is `ToldBlows.fs` at c7347dc9.

| | Result | Limit |
|---|---|---|
| a | 5 of 6 (the one it misses: "grasping the hilt of his dagger in a desperate bid to strike, but the steel met only the damp, heavy air") | at least 5 |
| b | 1 of 217 ("His heavy spear whistled", pinned on Ysolde) | at most 2 |
| c | 44 of 55 true, all the alarms there are; the reader was unsure of 1, which counts as not true here | at least 3 in 4 |
| d | 2 of 100 silent turns hold a blow | at most 3 |

`unseen.fsx` drew c and d from every run since 16 December but the ones the wording or the check was tuned on. Most of the ten false alarms are a foe called by a word the check does not know ("the crossbowman lunged, his scimitar") beside a hero whose
pronouns the old story does not hold. The check stays as it was read; it is not tuned on these.

**Built, 24 Dec.** `Mending.fs` in Core finds the sentence and judges the new one; `Pipeline.mendBlow` makes the one call. The old sentence stays when:
- it is on the page twice, somebody says it, or it holds speech;
- the call fails, or the answer is not one plain sentence, or it is code's own line;
- the page would still tell a blow nobody rolled there;
- it told a true blow, a wound, or who fell, died, gave up or ran, and the new one does not. A wound counts as true when anybody was hurt in the round, so some sentences that could be told again are left.

Counted on every round page: `toldchecked`, `toldfound`, `toldswapped`, `toldrefused` and the seconds in `mending` (`Nets.fs`: `toldBlow`). A page with a loss left out has had its one call, so its told blow is found and stays.
The finished page used to jump to its top whenever a turn ended. It now keeps the place of a reader who has scrolled (`tests/e2e/mended.spec.ts`).

Offline (`mendable.fsx`), on the 44 blows the blind reader called true: all 44 have a sentence that can be told again, and 9 of them hold a wound or a fall that must stay.

**Before the pair, one look at the call itself** (`mendprobe.fsx`, these 44, one call each, about 2 minutes of Gemma). The prompt has never been asked, and the 43 fresh fights can be used only once. Written before it runs: at least 30 of the 44 are
swapped, and reading all of them, at most 3 of the new sentences say something false. The wording may be changed on these pages; the marks of the pair do not move.

**First wording, 24 Dec: fails on the count.** 27 of 44 swapped, in 32 s for the 44. Refused: 7 answers were the whole page written again, 6 still told a blow, 4 lost a wound. Several that passed the check still told a swing "at empty air". So one change of
wording, the only one allowed: the page is called finished, the answer is one sentence, and no weapon of theirs moves, "not even at empty air". The same 44 and the same limits; a blind reader reads every new sentence, and a wound, a death or a hit lost from
the old one counts as false.

**Second wording, 24 Dec: both limits hold.** 35 of 44 swapped, in 19 s. Refused: 7 for a lost wound, 1 for a lost death or fall, 1 still told a blow. One blind Opus reader read all 35 beside the dice and the page (`swapsheet.fsx`): 1 false (a dagger drawn
where the dice said the draw failed) and 1 unsure, so 2 of the 3 allowed; no true wound, hit or fall was lost.

The reader was also asked something no limit covers: does another sentence of the page still tell the same blow? On 10 of the 35 it does, and 2 more are unsure ("He stumbled, his blade slicing through nothing" after the new sentence). So the swap clears
about 23 of 44 such pages (52%) in full, not 35. Said before the pair runs: marks 1 and 2 may fail on this. The build is frozen here all the same, as agreed; the marks do not move.

## 7. Second pair, 25 Dec: marks 1 and 2 fail again, so #400 stops here

Runs `20261225-014425-400-head2` (v2 at 7e73a432) and `20261225-014501-400-new2` (51bdca63), the 43 fresh fights of `rounds-2`, once, in eval mode. The arms overlapped for 20 min 27 s (01:44:59 to 02:05:26); head ran alone for the first 35 s and the last 57 s.
Six new blind Opus readers with the briefs of the first pair, two for each fight; a page counts when both list it. A seventh read all 65 losses. 40 fights of head and 39 of new have a round page.

| # | Head | New | Limit | |
|---|---|---|---|---|
| 1 Fights with a wrong or missing result | 9 of 40 (8 as scored) | **8 of 39 (20.5%)** | 1 in 10 | **fail** |
| 2 Such pages | 11 of 111 (9.9%; 8 as scored, 7.2%) | **10 of 114 (8.8%)** | a third of head's | **fail**: 89% of head's share (as scored, more than head) |
| 3 Losses not told | 5 of 32 | 0 of 33 | 2% | pass |
| 4 Extra call; code's sentence | none; none | 5 (4.4%), all for a told blow; 0 | 10%; 3% | pass |
| 5 Code's check of losses against a reader | | 1 missed, no false alarm, of 65 | 1 in 10 each | pass, but thin, as in section 5: 65 losses and not 100, only 5 of them untold, and the check missed 1 of those 5 |
| 6 Alike pages | 4 | 5 | head + 3 | pass |
| 7 Median words; `LengthOk` of round pages | 146; 95.5% | 146; 96.5% | +10; less 5 points | pass |
| 8 `AttackWithoutDice`; `DownedActing`; turn failures | 1; 0; 0 | 2; 0; 0 | head + 1; head + 1; none more | pass |
| 9 Whole page, p50 | 10.03 s | 8.99 s | head | pass |

**Two counts for head.** One reader wrote the row of head's fight 7 against another file: its page numbers (24, 27, 28) are not in that file, and its words are the other reader's for fight 7. Moved to its place it adds 3 pages and 1 fight to head. The new arm's counts do not change, and both marks fail either way.

**The swap:** 5 of 114 pages held a told blow that nobody rolled; 3 sentences were swapped and 2 refused. The five calls took 1.74 s in all: 0.35 s for each, 0.015 s a page. None of the three swapped pages is among the ten, but one still says "The blow met only empty air" in its next sentence, as the probe foretold.

**Why it fails.** On all ten pages code's lines were true and the page told something else. None is a blow nobody rolled, so the swap could not help. All ten are a hero's own try at something other than a blow: 8 worked and 3 failed (one page holds one of each). Four are told as failing though
they worked ("Ysolde searches the fog for the attacker's path. It is done" became "The fog remained stubbornly opaque"), two leave the result out, one tells a failed draw of a dagger as done, one tells another act, one has a blow land before the footing is found, and the page with two tries is wrong on both. A line that only says "it is done" gives the storyteller nothing to show: what
was found, or what changed. Head has the same fault on 8 of its 11 pages, and the end of a foe wrong on 4 (one page has both); the new build tells every end.

**What held in both pairs, for whoever takes this up:**
- losses: 0 untold of 33 and 0 of 33, against 4 and 5 for head;
- time: a round page is about 1 s faster (8.23 to 7.06 s; 10.03 to 8.99 s), as the Resolver no longer writes the beat.

**What a new design must answer:** what a won try gives, in words to show, decided before the page is written. `rounds` and `rounds-2` are both spent, so it needs a new set. The skirmish recording and #443's 36 pages were not run.
**#399 was not built.** It is designed on these lines: a foe's aim and words reach the storyteller through its line in the round, and on head there is no such line, for the Resolver writes the beat. So it cannot stand alone as designed. `rounds-aims` is unspent.
No fresh fight held a breath. 15 orders were refused (head 14); some of those reasons look wrong themselves and belong to #456. They were not judged here.

The code, the `spikes/round-pages-400/` scripts and `rounds-aims` are only on the branch `claude/round-pages-400-224423`. The spent sets are here, but v2 does not read their `untilFightEnds`, so there a script plays on past the end of its fight.
