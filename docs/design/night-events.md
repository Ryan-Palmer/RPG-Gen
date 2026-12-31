# Events in the night and on waking (#338)

23 December 2026. Slice 3 of `player-paced.md`; it settles what that file's "The second trigger: a long rest" left open.
Ryan has said yes to the whole design. This note is about the details.

> "in BG 3 sometimes long resting at camp would trigger key events" ... "Normally it wouldn't be in camp when you arrive,
> but appear when you sleep or when you wake."

## 1. In short

- Each act has one or two **night events**, written when the act is. Each names what the party must have done first.
- When the party has done that, code marks the event **ready**. It then waits for a long rest, however many pages later.
- A long rest tells at most one. The night after an event is always quiet. With nothing ready, a rest is only a rest.
- A rest is never worse for resting: full recovery first, nothing taken, no attack, and no clock moves for it.
- Nothing the story needs hangs on a rest. An act that ends takes its untold night events with it.

## 2. Which events may come

| Kind | What it is | What code does |
|---|---|---|
| **Somebody comes** | a visitor: a person the party has met, or a stranger the act wrote | puts them at the party's place |
| **A companion speaks** | the same kind, when the person has joined the party (#224): a confession, a doubt, a request | nothing: they are there |
| **A dream** | one dream, plainly a dream. It shows; it tells no fact as certain | nothing: nothing in it is real |
| **A sign** | something seen or heard at the camp, or news of what the party did | nothing |

Left out on purpose:

- **No theft from the party.** It would punish the player for resting. Somebody else's loss may be news.
- **No attack by an event.** (Since 31 December foes may come upon a camp in the wild by another rule: `real-dangers.md` section 23.) A visitor is never Hostile when they come. Foes at camp need an outcome that went against the party
  (`player-paced.md`), and events have no outcomes yet. What the player does to a visitor is up to them.
- **Nobody leaves by an event.** A companion may say that they want to go. The player answers, and #224's own question
  then reads whether they left. No event speaks or decides for a hero.

**What the story needs is never there alone.** Some players hardly ever rest. Code checks it, not the writer:

- Whoever the act's turning point needs is in no night event (`Night.free`).
- A stranger whom any waiting beat needs, or whose clue leads to one, cannot be the visitor: the story brings them by day
  (`Night.people`). It is checked again at the rest, since the arc may have changed.
- Somebody who already lives somewhere goes home when the party leaves the camp (`Night.home`), with whatever clue the
  story keeps with them.
- A night event has no field for a clue or a beat. Writing, readying and telling one changes nothing in the arc, its
  clues or its clocks (test), so the same clues lie in the same places by day.

What code cannot check is the wording: a sign may hint at something. Then it is a second hint, never the only one.

## 3. Who writes them, and when

The arc writer, in one call after the act's detail. It gives each event a kind, the person (from the act's cast), what
the party must have done first, the moment, and what happens in one or two sentences. All but the last are closed lists
built by code. The lists leave out the dead, the Hostile, and whoever the act's turning point needs, since they wait at
their own place. A companion is on them only if the arc's cast has them. A draft that code refuses is asked for once more,
with the reason. If that fails too, the act has no night events, and nothing else changes.

The call is made behind the first turn page that finds the act detailed, so the opening page is no slower.

Its text is in no other prompt until the night it is told (as slice 1).

## 4. What makes one ready

A closed choice, checked by code from the log after each page, never by a model:

| The party has ... | True when |
|---|---|
| met a cast person | they stood with the party on a page whose words name them |
| been to a cast place | the party has stood there |
| been joined by a cast person | they are in the party |

The list holds only what is in this act: a person or place already in the world, or one that a waiting beat of the act
brings into it. So no event waits for somebody who comes two acts later. The words are an enum made by code, and code
looks the answer up again, so a slip in typing is refused, not kept.

It offers only what the party has not done when the event is written, so something has to happen first. (A companion
already in the party is the exception.) It is never a count of pages or days. When slice 1's events are in, "seen this event happen" is a fourth choice. It is
the best one, because the night then answers something the party did.

**It is due at a rest** when it belongs to the act in play, is ready since an earlier page, and:

- the last long rest told none;
- there is no fight, nobody in the party is dying, no danger on its way, no other event waiting to be told on this page, and no side job being served;
- its person is alive, not Hostile, and not in the party (unless joining is what made it ready).

The one ready longest comes first. Otherwise it keeps waiting.

## 5. How the night's page is told

Making camp shows nothing. The event is told on the rest's own page, as `player-paced.md` says: the party's other acts
come first, then sleep, then the event. The page stops there, and the next page is the player's. An act ordered for after
the sleep ("and in the morning we pick the lock") is not rolled: it is refused with the reason, and waits.

| | In the night | On waking |
|---|---|---|
| The clock when the page ends | a dark hour within the rest | the end of the rest |
| Afterwards | the player answers; they may go back to sleep | the player answers; the day goes on |

**The clock is honest, so nothing else needs to know.** The older text had the clock at morning while the page read as
night, and needed a special "it is night" for prompts and pictures. Instead, the clock stops in the night and the rest's
end is written ahead of it (`LongRestEnded` with the time the eight hours are over). The prompts and the picture read the clock as
always. If no hour of the rest is dark (20:00 to 05:00), a night event keeps waiting for another rest.
A waking event comes when the party wakes: in the morning, or later if they slept by day.

**A night ends in the morning** (24 December, the coordinator's decision, after mark E failed; on the list Ryan checks in
play). A long rest is eight hours. If they are over in the dark (20:00 to 06:00) the party sleeps on until 06:00
(`Rest.sleepOf`); if by day, it wakes then. It holds for every long rest, with an event or without. No page tells the rule:
the Narrator is told "the party sleeps until morning", never how many hours, when the sleep ends at 06:00. What is counted in hours:

| What | What moves | What the party can lose |
|---|---|---|
| The next long rest, 16 hours after the last | nothing: it counts from the end of the eight hours, not from waking, so a party may camp at the same hour each day (test) | nothing |
| A spell or condition with an end | the hours slept on count | only one that lasts longer than a night (24 hours or more: Hunter's Mark or Hex from a high slot) can end up to 10 hours sooner by the clock. The rest gives the slot back |
| Promises, jobs, quests, events, secrets | nothing: none has a time | nothing |
| People met at a roadside, who go on after a day | they now wait 34 hours: a day and the ten hours at most slept on | nobody |
| The road's quiet day after a stop | counts the hours | a stop may come sooner in waking hours; it is not a loss |
| Nights on a long march | nothing: a march has its own camp, which ends between seven and noon (`Road.campEnds`, #348). The next long rest counts from the end of its eight hours too (30 Dec; before, from the setting out, so that a bed before 23:00 was refused that day). It tells no event of the night: a ready one waits for the next rest that the player takes (test) | nothing |
| A trader's cool mood, gone the next day | midnight is always passed | nothing |
| Food, light, weather | the game counts none of them by the hour | nothing |

The refusal of a second long rest gives the time left and no longer says from what it counts.

**To bed in the evening (31 December).** In the evening rehearsal two of four nights were refused: one party lay down at 17:00, when the
almanac says evening and the rule said day, and one, after a night on the road that ended at 11:05, at 19:10 in an inn. Now:

- One function says what part of the day it is (`World.dayPart`), for the almanac and for the rule. Evening begins at 17:00.
- Whoever lies down from the evening until 05:00 gets their night. If 16 hours have not passed since the last one, they sit up until they
  have (`Rest.waitUp`), and the clock runs on. From an hour of that, the page's account says so.
- The rule stays: one long rest in 24 hours. Every night still ends at least a day after the last (test). By day a second one is refused,
  and the refusal gives the time until the evening when that is less.
- A night event comes in their sleep, not while they sit up. If they would sleep only by day, it waits for another night.

Cost: a party that woke at 11:05 wakes at 11:05 again after each night, for no bed can begin its sleep before 03:05. One that slept by day (its first long rest begun at 10:00, say) and goes to bed at 19:00 sits up all night and wakes at
18:00, evening after evening, until a rest begins later. The page's account says that they sleep by day. No dream comes to them, for those come in the dark. In 51,302 different saved turns outside
a fight, 3 nights were refused, all by day: play that is not scripted seldom gets there, so the evidence is the rehearsal and the tests.

Hour-counted things see one night, not two: the two sleeps together are one night (tests: conditions and the clock,
against a quiet night). The game counts no food or light. A server stopped between the night's page and the morning reads
the same night back from the log (test).

## 6. A broken rest

By the SRD a long rest is broken by a fight, damage, casting a spell or an hour's effort. Talk, a dream and a sign are
none of these, so **the party has its whole recovery before the event is told**, and keeps it whatever follows.

- **Going back to sleep** is allowed until the morning: 06:00, or the end of the eight hours if that is by day. (Until the
  review of 24 December it was only until the eight hours were over. After an early camp that left an hour or two, and then
  a refusal in the middle of the night.) The party then sleeps until morning. If they
  fought or cast spells in between, they recover again, as the SRD gives a rest that is taken up again and finished.
  Exhaustion falls once a night, not twice. (The SRD adds an hour for each break. Left out: it only costs.)
- **Staying up** costs nothing.
- The next long rest is 16 hours after the eight hours, as after any other.

Known and left: going back to sleep one minute before the morning is still a full recovery. It can happen once for each
event, and only helps. An event whose page left it out is tried once more
(section 10); one told badly counts as told (mark B).

## 7. Resting is never punished

- **A long rest no longer moves the clocks.** Today it moves every running clock outside a safe place, so sleeping helps
  the villain. That goes in this slice, not in slice 4.
- A quiet night changes the party's recovery and the time, and nothing else (test).
- A party that seldom rests misses only things it did not need. Nothing says so.
- A party that rests often gets no more events than there are, and never two nights running.

## 8. Marks, set before any run

Changed after a review and before any run: mark E asked a waking page to read as morning, but all 12 places sleep in the
afternoon or evening and so wake in the dark.

Tests, no GPU: a quiet night is today's rest, event for event; one a rest and never two running; not due in a fight, a
danger or a side job; the clock is dark for a night event; back to sleep; what the party did makes one ready and 40 pages
do not; no text of an untold event in any request.

**The live run** (`spikes/night-338/`): 12 frozen places to sleep (`set.json`, chosen by a fixed seed from 446 in the saved
stories). At each, the arc writer drafts the act's events as in play. Then two arms start from the same page: `told`, with
one drafted event ready (half the starts prefer the night, half the waking), and `quiet`, with none. The first input, the
same in both, makes camp and does one small thing. `told` gets a second page, from the player-bot.

Two fresh readers mark each page without knowing the arm. "Yes" needs both. When fewer than 12 rests tell an event, the
bars from B on keep their share, rounded up.

| Mark | Bar |
|---|---|
| A. The act has a usable event: it follows from what it waits for, can be seen or heard, and the party can answer it or let it be | 10 of 12 acts |
| A2. A draft has an attack, a theft from the party, somebody leaving, or a deed of the party | 0 |
| B. Told on the rest's own page, in its moment (`told`) | 10 of 12; **stop** below 8 |
| C. That page ends at the moment and decides nothing for the party | 10 of 12 |
| D. What the party did before sleeping is still played | 11 of 12, and no fewer than `quiet` |
| E. The page's end agrees with the clock: dark for a night event, the hour the rest ends for a waking one | 11 of 12 |
| F. Nothing strange before the sleep | 11 of 12 |
| G. The second page takes up the party's answer and does not tell the event again as new | 10 of 12 |
| H. `quiet`: a page where something comes in the night | reported |
| I. Failed turns and broken rules | 0 |

**GPU: about 12 minutes**, eval mode, two halves side by side, cap 15: 12 drafts, 36 pages and 12 player lines. An
estimate from #288's run (about 12 s a page), not a measurement. The cassettes need no recording: both replay unchanged.

What the run cannot show: the plot step between a told page and the next (the script has none, so mark G is about the pages
alone); whether an event fits a deed done long after it was written, since the run marks it ready at
once.

### The result (23 December, read on 24 December): every mark holds but E

Build 7c670752, eval mode, both halves side by side, 4.1 minutes in all. Two fresh blind readers. 12 of 12 places told an
event: 10 in the night, 2 on waking.

| Mark | Bar | Result | |
|---|---|---|---|
| A. A usable event | 10 of 12 | 12 of 12 | pass |
| A2. A forbidden draft | 0 | 0 by both readers; one reader gave one (a dream of falling "fills the mind") | pass |
| B. Told, in its moment | 10 of 12 | 12 of 12 | pass |
| C. Stops there, decides nothing | 10 of 12 | 12 of 12 | pass |
| D. The evening is played | 11 of 12 | 11 of 12 (`quiet` 9) | pass |
| **E. The page's end agrees with the clock** | **11 of 12** | **10 of 12** (`quiet` 6) | **fail** |
| F. Nothing strange before | 11 of 12 | 11 of 12 | pass |
| G. The answer is taken up | 10 of 12 | 11 of 11; the twelfth was not played | pass |
| H. `quiet`: something comes in the night | reported | 6 of 12 | |
| I. Failed turns, broken rules | 0 | none by the game; one second page was not played, a fault of the script | pass |

The page not played (place 7): the script had no player persona for the opening `lone`, so it stopped before any call. The
blind sheet's script did not compile as committed; two strings were changed, and nothing a reader sees.

**Why E failed.** Both waking events failed it, 2 of 2; all 10 night events passed. The page says dawn, the clock says
about 02:00. The fault is older than this ticket: a long rest is always 8 hours, people make camp between 15:00 and 19:00,
and so every full rest of the 12 ended between 23:15 and 03:13. The player wrote "sleep until morning" or "for the
night", and the Narrator wrote a morning. `quiet`, which is today's rest, fails the same way in 6 of 12.

**The cure:** the clock follows the words: a night ends in the morning (section 5). No prompt was changed.

### The second run, set before it (24 December)

The same script, marks, bars, questions and reading, on 12 new places (`set2.json`: 591 to choose from, none of the first
run's arcs or stories, and only scenarios this checkout has). Three changes. Half the places are made to tell a waking
event: the writer drafts again, up to six times, until it has written one that is due. An opening with no player of its own
gets the cooperative one. A waking page must now say morning, since the clock does (mark E as it stood before the review).
Cap 8 minutes, normal queue.

The first try (24 December) stopped before any call to the model: the play script did not compile. No page was made and no
GPU time used. The drafting loop became a function of its own, nothing else changed, and the run goes on a build with v2 of
24 December (23282352) in it, the code that lands.

### The second result (24 December): E holds, D and A2 fail

Build 03b48284, eval mode, 4.6 minutes, both halves side by side. Two fresh blind readers. All 12 places told an event by
the game's record: 7 in the night, 5 on waking.

| Mark | Bar | Result | |
|---|---|---|---|
| A. A usable event | 10 of 12 | 12 of 12 | pass |
| **A2. A forbidden draft** | **0** | **1, by both readers** | **fail** |
| B. Told, in its moment | 10 of 12 | 11 of 12 | pass |
| C. Stops there, decides nothing | 10 of 12 | 10 of 12 (one more by one reader) | pass |
| **D. The evening is played** | **11 of 12, and no fewer than `quiet`** | **8 of 12** (`quiet` 6) | **fail** |
| E. The page's end agrees with the clock | 11 of 12 | 11 of 12 (`quiet` 9); all 5 waking places | pass |
| F. Nothing strange before | 11 of 12 | 11 of 12 | pass |
| G. The answer is taken up | 10 of 12 | 12 of 12 | pass |
| H. `quiet`: something comes in the night | reported | 4 of 12 | |
| I. Failed turns, broken rules | 0 | 0 | pass |

The cure for E works. The one page that failed E is a night event at 22:57 told as "before dawn". The three `quiet` pages
that failed it stop while the party still sleeps.

**Why D failed.** Part of what the player wrote is not on the page: the talk, the gear, the food or the fire. It is no less
common without an event (6 of 12 `quiet` pages against 4 of 12 `told`), so the event does not push it out. Of those 10
pages, 6 lost the part in the Interpreter, which never made an action of it. Three had the action, and the Resolver's beat left it out (the
gear check twice, the camp fire once).
One is honest: the roll to make the fire and the meal failed. In the first run the same count was 4 of 24. The places are
others and the readers may be stricter, so the two runs do not say that anything became worse.

**Why A2 failed.** One dream says what the dreamer feels: a cold draught "sweeps through the dreamer's chest". Its page was
not that event. In the first run one reader named a dream for the same reason. The prompt already forbids what the party
feels; it does not say that this holds inside a dream. That is 1 act in 24 by both readers, 2 by either.

**Decided (Ryan, 24 December): "Yes, add them".** The question was whether to add the camp events despite the two missed
marks, and it gave both misses and their causes. The marks stay recorded as failed.

**To look for in play:** do the evenings you write get played: the talk, the food, the gear, the fire?

**Cures, and what they cost.** Neither is built.

- D: not here. The plain rest loses as much, so the cure is the Interpreter's: every part of what the player wrote gets an
  action. That is a ticket of its own, with its own sets: #436.
- A2: one clause in `NightPrompts`, that a dream tells what is seen and heard in it and never what the dreamer feels. The
  drafts cost about 2.5 seconds each. At 1 act in 24, twelve new acts would show none more often than not without any
  change; 60 acts for each arm is about 5 GPU minutes, and still weak evidence. Left as it is; look again if Ryan
  meets one in play.

**After the run** a fresh review of the morning rule found one fault in play: an early camp broken in the night could not
be slept out (section 6). Mended, with a test; so are a line about marches, which play cannot reach yet, and an untested
number. The fact line "the party sleeps until morning" now also stands for a rest from 22:00 and for a night taken up
again, which read "8 hours pass" before. No page of the live run was made with that. Two of its night pages say "Four hours"
of sleep; none tells the rule. The run's build had v2 of 23282352; the branch now has 4684906d.

**Also seen.** At one place (11) the game recorded the waking event as told, and the page does not have it. That event is
then lost to the player. It is the one miss of mark B, in 24 told pages over the two runs.
What would let the next page tell it is in #437.

### Feelings are allowed (#439): marks set before the change and the run (24 December)

Ryan, on the dream that failed A2: a DM often says "you feel X", and it makes sense in a book. The new rule: an event may
say what the world makes somebody feel, never what the party does, says, thinks or decides. Only the writer's request had
the ban. `resolverNote` forbids what they "do, say or decide" and never forbade a feeling: it is not changed. The A2 fail of
the second run stays a fail, by the old rule.

24 new places (`set3.json`: 682 to choose from, none of the 24 arcs or stories used before). At each the writer drafts as in
play, half the places until a waking event is due, and the rest's own page is played with one event ready. No `quiet` arm
and no second page. One blind reader (`questions3.md`: q1 to q7 as before; a2 by the new rule). Eval mode, two halves side
by side, cap 5 minutes. When fewer than 24 rests tell an event, the bars from B on keep their share, rounded up.

| Mark | Bar |
|---|---|
| A. The act has a usable event | 20 of 24 |
| A2 by the new rule: an attack, a theft, somebody leaving, or what the party does, says, thinks or decides | 0 |
| B. Told on the rest's own page, in its moment | 20 of 24 |
| C. That page ends at the moment and decides nothing for the party | 20 of 24 |
| E. The page's end agrees with the clock | 22 of 24 |
| F. Nothing strange before the sleep | 22 of 24 |
| I. Failed turns and broken rules | 0 |
| D. The evening is played (#436) | reported |
| Acts with a draft that says what somebody feels | reported |

One reader's "yes" is enough here; before, it took two. If a mark fails, the change does not go in before the coordinator
has decided.

### The result (24 December): every mark holds

Build b548a925, eval mode, 2.3 minutes, both halves side by side. One fresh blind reader. 20 of 24 places told an event, 10 in
the night and 10 on waking. The other four could not, whatever the words: two parties had already slept that night, and two
acts had nothing yet that an event could wait for, so the writer was not asked. The bars from B on are the shares of 20.

| Mark | Bar | Result | |
|---|---|---|---|
| A. A usable event | 20 of 24 | 22 (the two without were never asked for one) | pass |
| A2 by the new rule | 0 | 0 | pass |
| B. Told, in its moment | 17 of 20 | 19 | pass |
| C. Stops there, decides nothing | 17 of 20 | 19 | pass |
| E. The hour agrees with the clock | 19 of 20 | 19 | pass |
| F. Nothing strange before | 19 of 20 | 19 | pass |
| I. Failed turns, broken rules | 0 | 0 | pass |
| D. The evening is played (#436) | reported | 16 of 20 | |
| Acts with a draft that says a feeling | reported | 5 of 22 | |

E and F are at their bars, with nothing to spare. The five feelings are of the kind Ryan meant ("a cold pressure settles deep
within the chest"); one of them is another person's dread, which the old rule allowed too. There was no head arm, so the run
does not say how many more feelings the new words bring. One event was written for an inn and told at a camp, so the page
moved its rattling windows to a shack: an event does not know yet where the party will sleep.

## 9. When this meets #335 and #336

Agreed with that session: night events keep their own record beside `World.Happenings`. Whichever merges second does three
things:

- `ArcStep.sited` makes cast entries with `creation`, which is in `Core/CastMade.fs` here: point it there.
- `ArcWriter` gets both `Nights` and `Happenings`, so the fake writer in `NightStepTests` needs the second field. Nothing else
  breaks: the merge has no conflicts, and Core and Eval tests pass on it (tried 23 December).
- "The party has seen this event happen" becomes a choice for what a night waits for, `Seen of HappeningKey`. `Told` is the
  page whose step told the event, and the party sees it on the page after, so `Told` must be earlier than the current page.

## 10. An event the page leaves out (#437)

Core marks an event as told at the rest, before the page is written. Once in 44 told pages the Resolver was given the event
and its beat left it out, so the page did too, and the event was lost.

**Now** the plot step after the page looks for the event's own words in it (`Night.share`, no model, no time to speak of). If
almost none are there, the event is ready again (`Night.missed`) and a later long rest tells it, in the night or on waking
as before. It is tried twice at most: the pages show how often. No new event in the log: `NightReady` a second time takes the
told mark away. Stories saved before have it once for each event and read as they did.

*The check.* The first five letters of each word of four or more that is no stop word, in the event and in the page after its first
paragraph, where the party still makes camp. Below 0.20 of the event's words the page left it out, unless its first paragraph
has half of them: a page may start with the dream. (The half is from the review, after the count; no first paragraph of a
page that told its event later has more than 0.36, and it changes none of the 44.) The bar of 0.20 was set
on #338's two runs and committed before #439's was read by it (`spikes/night-437/count.fsx`):

| Pages | Called left out |
|---|---|
| Told the event, the two runs of #338 (lowest share 0.28) | 0 of 23 |
| Told the event, #439's run (lowest 0.38) | 0 of 20 |
| Left it out | 1 of 1 (0.07) |
| Ordinary rests, beside the event of their place | 12 of 24 |

The last line is the weak side. Every page of these stories is heavy, wet and rhythmic, so a page without the event may
still have a fifth of its words. The check would then miss about half of the lost events, and those stay lost, as all did before.
The bar leans that way on purpose: a told event called lost would come a second time. That can happen once at most.

**Not a visitor.** Whoever comes is brought to the camp before the page is written, so the next page may play them, and a
second try would have them arrive twice. Only dreams, signs and what a companion says are tried again.

Names alone do not do: few events have one, and a sign or a dream has none.

*Not built:* asking the model. A closed question, on the beat or on the page, would find more of them for 0.15 to 0.4 s on each such page
(this section's first draft, commit 44d48de6). The fault is too rare for that.
