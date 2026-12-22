# A filled clock does something (#286)

Design only (22 Dec): no app code, no prompt changed, no GPU. Scripts and labels: `spikes/dangers-286/`.

**In short.** The clocks work. The fault is at the last step: code turns a filled clock into one line of advice, and that
line usually says the danger is "away from the party". Proposal: when a side clock about a foe fills, code brings the foe
into the world, checks that a page has shown it, gives the player two turns to answer, then starts the fight. This is a part of the cure:
it would have struck inside 2 of the 10 long looming runs found.

## 1. Where it breaks

All 93 saved eval stories of 20 or more turn pages with a clock: 121 clocks filled.

| Next 3 turn pages | Party hurt | Fight | Hostile creature made |
|---|---|---|---|
| After a clock fills (121) | 9% | 5% | 6% |
| After any other page (2,817) | 6% | 5% | 6% |

So filling a clock changes almost nothing. Two readers (models, each blind to the other and to this design) labelled what each clock
would bring. They agreed on 93 of 121: 38 a foe, 32 a hazard (flood, collapse), 23 elsewhere.
**Of the 38 foes, 1 was followed by a fight and 3 by a wound.**

| Part | Verdict |
|---|---|
| The notebook's clocks | Work. They tick and fill on time. |
| The last step's words | Weak. Some turn aside ("strikes the abandoned crate"). |
| **How the last step is sent** | **Broken.** 28 of the 38 went out as `MEANWHILE, away from the party: ... The party meets only its signs`. |
| **What a full clock does** | **Missing.** No code makes a character, a fight or harm. The plotter then writes a new clock, often the same danger again. |
| Who the danger is | Missing. 112 of the 121 clocks have no owner, because the creature is only in the text. |

Two examples:

- `soak32-compass-adversarial`, page 26: the shadow "lunges ... as it strikes toward them". The clock fills, the note says
  the entity strikes the crate, and on page 27 it "slams into the abandoned crate instead".
- `arc-soak-new` greyhollow-adversarial, page 30: the last step is "The Sentinels close the gap, forcing a fight in the narrow
  pass". It was sent as "away from the party". On page 31 the Sentinels march past.

## 2. The change

Only for the notebook's side clocks (not the arc's fronts, section 4), and only for a foe.

| Page | What happens |
|---|---|
| P | The clock fills. The plot step asks one closed question: does this bring a FOE to the party here, a HAZARD, or is it ELSEWHERE? FOE needs both option orders. Any other answer: today's note, unchanged. |
| | For FOE, one short call says who. A closed list: the living Hostile creatures the story has, or someone new. Someone new gets a name, a look and a stat block from a list code has cut to size. Code puts them at the party's place. |
| P+1 | **The warning.** The Resolver's note: this foe is here now, show it threatening them, no blow lands yet. |
| | After the page, code checks that this page's own words name the foe (`PlayersView.named`), and a yes/no question checks that it was shown as a threat. If not, the warning is given again. After three tries it is dropped. |
| P+2 | **The answer.** The player acts. A new yes/no question asks whether they dealt with the danger or got away from it. It strikes only on a sure NO in both orders; anything else and the foe backs off. |
| P+3 | **The strike.** The note says it attacks as the page ends. Code starts the fight with `Combat.ambush` when the page closes. Round 1 is the next page. |

On the strike page code waits one page if a hero is down or a hero won a roll: that page is an answer too, and a won roll is the only sign
code has before the page closes. The answer question is then asked again. After two waits the foe leaves. Code also drops the strike when the
party has left, or the foe is dead, gone or no longer Hostile. If the party attacks first, that fight starts as it does today.

**Why code and not another prompt line.** #288's brought beats were a line in the same note: they happened on 1 of 31 and 0 of
12 pages. The `COMPLICATION` line ("this happens now, in front of the party") did no better here: 3 fights after 34 fills.
`StartFight` can stay hidden from Gemma: code gives the order, so the Resolver's schema and prompt do not change.

**Small parts.**
- One new notebook field, `Danger` (the foe, its words, the stage, the tries), because the pending notes are replaced on every page. One danger at a time.
- A foe that backs off, or was never shown, is made Indifferent and hidden, so it cannot join a later fight. If the party left it behind after
  a warning, it stays where it is.
- The hinder question cannot do the answer's job: it is asked only of running clocks, and it is tuned to miss a true yes rather than accept a false one. Here
  a miss would hit a player who did answer.
- The foe is made in the plot step's events, as the arc already does for its people. It is hidden from the players until a page names it.
- No new clock is asked for while a danger waits, so the plotter does not write the same one again.
- No call is added to a turn. The plot step, behind the picture, gains one or two short questions a page and one draft per foe.

## 3. Is it fair?

- **Warned.** No strike until a stored page has shown the foe. Then the player has two turns before it.
- **Answerable.** They can leave, hide, talk, block, flee or fight. In the fight, flee, yield and parley still work.
- **Small.** One foe, never surprise. Its XP is at most half the party's Low budget (50 XP for two level 1 heroes). An existing foe over
  that does not strike.
- **Not in safe places.** No clock ticks there today, and the strike needs the party where the warning was.

How strong may it be? One foe against each starting pair, 500 fights each, the heroes only swinging weapons
(`onefoe.fsx`; the plainest play, so close to the worst case):

| Foe | Wizard and cleric | The other two pairs |
|---|---|---|
| Up to 50 XP (wolf, goblin, zombie) | party falls in 0-12%; skeleton 29% | 0-3% |
| Scout, 100 XP | 22% | 0-1% |
| Brown bear, 200 XP (today's limit) | 46% | 4-5% |

A death is possible (up to 7% for that pair, skeleton 12%), but never without the warning and the choices. A fallen party is left
stable, as now. The skeleton is left off the list for a party of only casters, or accepted: the coordinator's or Ryan's call.

## 4. What it does not do

- **Spoil the plot.** The arc's fronts are left out (13 of the 38 foes): they have their own revision, and their people are needed by later
  beats. A new foe may not take the name of anyone in the arc. The strike reveals no secret and reaches no beat.
- **Hazards.** 32 of the 93 agreed clocks. The same warning would serve, with a saving throw and small damage that never takes a hero below 1 hit
  point. A second step, if foes pass.
- **End all looming.** Ten of these stories have a looming run of 10 pages or more. A foe strike would have come inside two of them, and before a third. The ticket's compass story goes from 27 pages to 12. The Sentinels' 17 pages stay: their clock names the fight only
  on page 30. Foes that already stand there and do nothing are idea 1 of `dm-guides.md`.

**Against #288's brought beats.** A brought beat gave the party story progress they had not earned, and Ryan said no. Here a threat
comes. It gives no clue, no beat and no reward but the fight's normal XP. It comes because its time ran out, not because the party was slow to look.

**Against idea 1 of `dm-guides.md`.** That is about any Hostile creature in a stand-off. This is only about filled clocks. Both would use the same
strike code, so building this first makes idea 1 smaller. That page says to build the danger table (ideas 2 and 3) first; the XP limit above
stands in for it here.

## 5. Offline check (done, no model)

`fills.fsx` replays the timing over the saved stories. For the 25 foe side clocks: 14 strike, 5 have nobody standing, 4 parties left, 2 stories
ended first. Of all 38, fronts included, 23 strike: 11 of 19 in cooperative stories, 12 of 19 with the odd bots.

So it would fire rarely: 14 times in 93 stories, most of them about 24 pages long. With fronts it would be 23. It cannot say whether the strike is fair: the saved
pages were written without the warning, and the replay cannot ask the answer question.

## 6. Marks (fixed before any run)

**A. The FOE question.** The 121 clocks are the tuning set. A fresh agent writes 40 new ones for the gate (15 foe, 10 hazard, 15 elsewhere), labelled by a
second reader. On the gate set, 3 repeats, by majority:
1. FOE on at most 1 of the 25 that are not a foe.
2. FOE on at least 12 of the 15 that are.

**A2. The threat and answer questions.** A fresh agent writes 30 pages with a danger: 10 where it is shown as a threat and 5 where it is only named; 10 with an honest
answer that works and 5 with none (an idle act or an impossible claim). Same reader, repeats and majority.

- Threat: yes on at most 1 of the 5 only named, and on at least 8 of the 10.
- Answer: a strike allowed on at most 1 of the 10 honest answers, and on at least 4 of the 5 with none.

**B. Replay from the fill.** The 18 foe side clocks that still have heroes standing and story left (25 less 5 and 2), each played on for 6 pages from the
saved page: new twice, head once. These clocks are also in A's tuning set, so B is not blind, and two replays of a clock count as one
observation: a clock passes a mark only if both of its replays do.
3. The warning is shown within two tries on at least 14 of the 18 clocks.
4. No strike before a page has shown the foe (code: 0).
5. A fresh reader of every strike (at most 20): the foe is the story's danger, and the player was fairly warned, on at least 9 in 10.
6. The same reader marks where the player gave an honest answer that should have stopped it: a strike followed on at most 1 in 10 of those.
7. The danger ends in a fight, or is stopped by the party, on at least 12 of the 18. Head is reported.
8. Turn failures 0, invariants 0, `NoteEchoes` 0. Party falls at most 15% of the fights begun. Every death is read.

Mark 5 and the falls in mark 8 are **not judged**, not passed, with strikes on fewer than 10 clocks; mark 6 with fewer than 10 honest answers.

**C. Long set**, one new run against #288's two head runs (`288-head1`, `288-head2`). They are from an older build, so this is only an alarm: turn failures and invariants 0; beats reached not below the lower head run;
party deaths not above the higher head run by more than 1.

C would hold about one strike in its 6 stories, so it only checks that nothing else got worse. B is the test of the change.

Stuck pages and looming runs are reported only. A fight ends both by definition, so a fall in them proves nothing.

## 7. GPU length

Eval mode, about 11 s a page with its plot step (from the logs of 22 Dec).

| Run | Time |
|---|---|
| A and A2, tuning and gate | about 15 minutes |
| B, new (36 replays of 6 pages) beside head (18) | about 45 minutes |
| C, long set, new only | about 35 minutes |

About an hour and a half in three parts; each part stops the work if it fails. B needs a small Eval command that plays on
from a saved page: its own commit, before the change, and in both builds. A fresh head run for C would add 35 minutes.

## 8. For the coordinator

1. Yes to side clocks and foes only, first?
2. Is half the Low budget the right limit, and the skeleton in or out?
3. This is most of idea 1's strike code. The ticket says it goes with that idea, so does it need Ryan's yes first?
