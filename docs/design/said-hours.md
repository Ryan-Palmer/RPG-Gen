# The hours that the player's words say (#582, #587 fault 30)

31 December 2026.

## 1. The count, before any rule

Saved stories since 24 December: 22,077 different pages (21,805 of bots, 272 of rehearsal evenings). Pages of the mechanics sheets are not counted.

| | Different lines | Pages |
|---|---|---|
| Words of a length or an hour of the day | 37 | 121 |
| - a night's sleep, which the rest rules time | 19 | most of the rest |
| - **the heroes wait until dark** | **1** | **45 different** |
| - an hour's rest, an afternoon's dig, a minute | 4 | right as they are |
| - speech, a question, a plan, a thing told or asked of others | 13 | 5 minutes at the most, as it should be |

- **The one loss: "until dark".** It is typed at 06:15. The clock ends before the evening on 44 of 45 pages, and 38 of those pages tell of the dark. So the page says night and the clock says eight in the morning, and
  the next page and its picture have daylight. Before 24 December it was the same on 255 of 262.
- It is one scripted line of one story, played many times: the loss is sure, how often a player meets it is not known.
- **The Resolver knows that it takes hours** (45 minutes once, one hour or more on the other 44). It cannot reckon how many: nothing tells it that dark is at eight in the evening.
- "Sleep four hours" and "walk on through the night" are in no saved story, only in the sheet.
- "Rest until dawn", begun in the morning, is a long rest by day and ends in the afternoon. That is the rest rule, and is left.

Of the sheet's four lines two hold a said length: rest-06 (four hours) and rest-16 (through the night). rest-10 is a pace, rest-14 a distance.

## 2. The rule

Code reads an hour of the day after "until", "till" or "wait for", "all night" and its like, and "for N hours", outside quotes. **It believes them only where the page's own answer says that this act is long:**

- the answer takes an hour or more, and nobody goes anywhere: the page then lasts until the said hour of the day, never shorter than the answer;
- the page has a short rest: it lasts the said number of hours. Not until an hour of the day: a night must not pass for one hour's healing.

A journey does not count as long: 266 of 2,401 pages with a move take an hour or more by the walk alone, and would so prove nothing about the words.

No list of plans, threats or questions is needed: on those the answer takes minutes, and nothing changes. Nothing changes either in a fight, on a page with a night's sleep, where a night was refused, or when it is already that time of day.

## 3. Marks, written before the rule and before the blind lines were read

`spikes/said-hours/blind.json`: 80 lines by a writer who saw neither the rule nor this page. Run once.

| Mark | Bar |
|---|---|
| Saved pages: waits until dark that end in the dark | 40 of 45 |
| Saved pages: any other page whose time changes, wrongly | 0 |
| Blind, 40 lines where the act lasts: the said hour or number is read right | 28 |
| Blind, 40 other lines: read as lasting, by the words alone | reported, no bar: the answer's own time is the guard, and only the model can show it |

## 4. Result

**One mark failed.** The rule was committed (`425a7a78b`) before the blind lines were run, once. They are spent; no mark was changed after. After the run a reviewer found two holes, and the rule got narrower: not on a journey, and a rest reads no hour of the day. The reader that the blind lines test is the same.

| Mark | Bar | Result |
|---|---|---|
| Blind, the act lasts: read right | 28 of 40 | **24: failed** |
| Saved pages: waits that end in the dark | 40 of 45 | 44 |
| Saved pages: any other page changed wrongly | 0 | 0: no other page changes |
| Reported: the 40 other blind lines, read as lasting by the words alone | none | 22 |

- **All 16 misses leave the time as it is today.** No hour was read wrong. They say it another way: "at 2 o'clock", "until cockcrow", "a couple of hours", "the evening bell".
- **The words alone are no safe rule:** 22 of 40 plans, threats, requests, memories and facts are read as lasting. All depends on the answer's own time. On saved pages that guard held: the 13 lines that only speak of an
  hour took 5 minutes at the most. But 13 lines are few.
- **How often an answer takes an hour or more at all:** on 38 of 19,677 other pages with no rest and no move (0.2%), most of them with a hero on the ground. So the guard is narrow.
- **Replay** (`mechanics replay`, 8 runs of planted scenes, this build against `joined/mechanics`): only rest-06 changes, wrong before and right now in each of the four whole passes.

## 5. What follows from the time

- All of it goes through `Clock.advanceTime`: spells, conditions, Concentration and class features end at their time (test).
- **A day limit of a job:** there is none in the code. A quest holds no time.
- **Slots** come back only by a rest, so a wait gives none back; a spell that is on ends when its time is up.
- **What else reads the clock,** after a jump of up to eighteen hours (from noon until dawn): a new day begins only past midnight. Then a cool trader is civil again, one who would not answer may be asked again, and a sum paid today counts as another day's. A prisoner left tied up elsewhere
  may get away, and the people of a stop on the road move on, each after its own patience. A companion who left more than eight hours ago, with a morning between, has slept. All of that is what the time means.
- **Sleep due:** nothing makes a hero tired who stays awake. Ryan has said no to a cold night's Exhaustion (`cold-nights.md`), so none is added. After a wait until dark the party may lie down at once.
- **An event in the night** comes only in a sleep (`night-events.md`). Sitting up all night brings none.
- **The page** is written after the time has passed, so its hour, picture and next page agree with the dark that it tells of.

## 6. Left

- **rest-06** is right now (four hours, by replay). It is in the sheet and in no saved story.
- **rest-16** stays red: the answer has a walk of 15 minutes that reaches the next place. The answer does not say that the act is long, so the words are not believed.
- **rest-10** (a pace) and **rest-14** (turning back) hold no said length.
- The guard is tried with the model in section 7.

## 7. The harm, as full turns: mark written before the run

The 22 blind lines that the words alone read wrongly are `evals/mechanics/hours.json`: 12 by day at the crossroads (14:00), 10 in the evening at the smithy, so that the named hour is still to come. Three passes, 66 turns, on Gemma, by the
build merged with `joined/mechanics`. Each page is played again from its saved answers by a build without the rule: what differs is what the words moved.

**Mark, for each pass of 22:** the words move the clock on one line at most, and on none by more than an hour. If it is missed, the rule for "until" and an hour of the day is judged alone, with its own numbers.

**Result: the mark holds.** Run `20261231-165551-said-hours`, build `4da1ffbb3`: the words moved the clock on **0 of 66 turns**, in each pass 0 of 22. The same pages played again without the rule are the same to the byte.

- On 63 turns the page took 20 minutes at the most, 15 where nobody went anywhere: far below the hour that the guard asks for.
- The other three are one line, in all three passes: a stable lad is told to keep watch all night, and the heroes sleep the night (740 minutes). That is the rest rule, with or without this one. It may be what the player means.
- The sheet's own count (51 of 66 right) holds other things: a place walked to, gold that changed hands. None of them is about time.
