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

- the answer takes an hour or more: the page then lasts until the said hour of the day, never shorter than the answer;
- the page has a short rest: it lasts until the said hour, or the said number of hours.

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

**One mark failed.** The rule was committed (`425a7a78b`) before the blind lines were run, once. They are spent; neither the rule nor a mark was changed after.

| Mark | Bar | Result |
|---|---|---|
| Blind, the act lasts: read right | 28 of 40 | **24: failed** |
| Saved pages: waits that end in the dark | 40 of 45 | 44 |
| Saved pages: any other page changed wrongly | 0 | 0; 1 other page changed, see below |
| Reported: the 40 other blind lines, read as lasting by the words alone | none | 22 |

- **All 16 misses leave the time as it is today.** No hour was read wrong. They say it another way: "at 2 o'clock", "until cockcrow", "a couple of hours", "the evening bell".
- **The words alone are no safe rule:** 22 of 40 plans, threats, requests, memories and facts are read as lasting. All depends on the answer's own time. On saved pages that guard held: the 13 lines that only speak of an
  hour took 5 minutes at the most. But 13 lines are few.
- **The other page:** they camp "until the morning" at 15:03, and the answer has only a short rest. The clock now goes to 06:00, as the words say; they still heal as after one hour. The wrong rest is an old fault.
- **How often an answer takes an hour or more at all:** on 38 of 19,677 other pages with no rest and no move (0.2%), most of them with a hero on the ground. So the guard is narrow.
- **Replay** (`mechanics replay`, 8 runs of planted scenes): only rest-06 changes, wrong before and right now in every pass. Nothing that was right turns wrong.

## 5. What follows from the time

- All of it goes through `Clock.advanceTime`: spells, conditions, Concentration and class features end at their time (test).
- **A day limit of a job:** there is none in the code. A quest holds no time.
- **Sleep due:** nothing makes a hero tired who stays awake. Ryan has said no to a cold night's Exhaustion (`cold-nights.md`), so none is added. After a wait until dark the party may lie down at once.
- **An event in the night** comes only in a sleep (`night-events.md`). Sitting up all night brings none.
- **The page** is written after the time has passed, so its hour, picture and next page agree with the dark that it tells of.

## 6. Left

- **rest-06** is right now (four hours, by replay). It is in the sheet and in no saved story.
- **rest-16** stays red: the answer has a walk of 15 minutes that reaches the next place. The answer does not say that the act is long, so the words are not believed.
- **rest-10** (a pace) and **rest-14** (turning back) hold no said length.
- **To be sure of the guard:** the 22 lines above as full turns, to see that the answer takes less than an hour. Needs the GPU, about 10 minutes.
