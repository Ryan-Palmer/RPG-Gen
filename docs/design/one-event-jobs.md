# A side job as one waiting event (#272)

**Status (23 Dec): a proposal on paper. Ryan has not decided. No code, no GPU.** It would replace the five-part job of
`side-quests-in-play.md` (hook, obstacle, setback, climax, reward), whose drafts failed three times (§8 there).

## 1. What it is

A job keeps its offer and its pay. Between them there is **one event at one place**: who is there and what is happening
when the party arrives.

1. **Offer.** Someone in a town has work, with a title, a goal and a pay (built).
2. **Taken.** The party agrees (built). The model then writes one event: a place, one sentence, whom and what it needs. Code
   checks it. The journal's quest line names the place, so the player knows where to go.
3. **It waits.** No clue, no count of pages, no push. The player may go now, later or never.
4. **Arrival.** The next page tells the event, once. What the party does about it is play.
5. **Done.** The quest ends as every quest does today. Code then makes the giver's promise of pay, and the giver pays it.

If the draft fails twice, the job stays an ordinary quest, as today. Code then promises no pay.

## 2. Why it should draft better

- The three fresh readers marked 27 five-part stories that had a draft. They found a fault in the climax of 5, so **22 of 27 had
  a climax they did not fault.** Only 17 of the 27 passed whole. One of the 5 faults was a clue, and this form has no clues.
- This is a hint, not a result: a reader may stop at the first fault, and a climax is not yet an event that asks for an answer.
  It needs its own run on new situations (`situations2.json` is spent).
- **One cause of failure stays:** a job that itself asks for someone the main story needs (`new-04`) cannot be drafted. So
  the check moves to the offer: such a job is never offered.

## 3. One record with #336

#336 already has the record, the arrival test (`cameTo`), the gathering of people (`gathered`), the telling
(`HappeningTold`) and the draft type. A job uses all of them. The shape below is
agreed with #336's session, and its part is in `events-336` at `25506ce0`.

| | An act's event (#336) | A job's event |
|---|---|---|
| Owner | `OfAct of int` | `OfJob of HookKey` |
| Waits since | the act began | the page the job was taken |
| Cast is kept | in the arc | on the hook, so a job never enters the arc's prompts |
| The player knows the place | no | yes, in the journal |
| What happens there | secret until told | secret until told |
| Not allowed | the turning point's place and people | where the party stands now; anyone the main story still needs |
| How many | two an act | one a job |

- Already in #336's code: `Of: Occasion` in place of the act's number, and `When: Trigger` (`OnArrival of place`) in place of the place.
- For the job, when it is built: the case `OfJob`; keys with a prefix of their own (an act's are `h<act>-<n>`); `happeningDue` takes each owner's page and cast; `ofHappenings` takes the
  count and what is not allowed as arguments.
- If a job and an act's event wait at one place, the job's is told first. The other waits for the next arrival.

## 4. What stays and what goes

| Part of slices 1 to 4 | |
|---|---|
| Jobs on offer, hubs, the taken question, choosing between jobs | stays |
| **Pay** (`JobPayment.fs`) | stays; the promise is made when the quest is completed and its event was told, not at a climax |
| **Arrival** | the rule stays, my code goes: `cameTo` and `gathered` do it |
| **Which story a page belongs to** | goes. It decided whose clues and beats a page gets, and a job would have none |
| The draft of a job, its shapes, stakes, hand-in, clues, checks and stages | goes |

**Lines, counted by function on `26246ffd` (an estimate, nothing is deleted yet):**

| | Goes | New |
|---|---|---|
| Core | about 660, of them 390 in `SideQuests.fs` (645) | about 70 |
| Engine and Server | about 265 | about 80 |
| **App** | **about 925** | **about 150** |
| Tests | about 1,000 | about 250 |

- Eval's draft commands (about 260 lines) are rewritten, not deleted.
- No saved story in `stories/` holds a job, and the server never made one. So the event types can go too.
- **Several jobs at once cost nothing more.** Each waits at its own place. Slice 5 is no longer needed.
- **The main story does not stand still during a job** until #339 removes its clocks. Ordinary quests have the same fault today.

## 5. What is lost, and what is not known

- **A job is shorter.** The way there has no planned trouble and no turn. What happens on the road is the page's own.
- **Clues go.** A mystery job becomes a place with an answer in it. Finding things out must happen there.
- **Escorts and races suit it least:** the job is the journey, and the event is one stop on it (job 3 below).
- **The end leans on the quest being marked completed.** I have no figure for how often a page does the job and the quest stays
  open. If it does, the giver promises nothing. This is the first thing to count.
- If one event feels thin in play, a job can have a second one at another place. That is more of the same record, not a new system.

## 6. Three jobs, both ways

I wrote all six by hand, so both forms are at their best. The model's five-part jobs passed a reader 17 times in 30.

### 1. The Fog Bell

*Tilda Marsh, who runs the ferry: "Somebody took the bell off my landing. Without it no boat comes home in fog. Bring it
back."*

**Five parts**
1. **Obstacle.** Fog lies so thick on the Reedmere that the channel posts cannot be seen from the boat.
2. **Setback.** A second bell answers from the wrong side, and the boat is sliding onto a mudbank.
3. **Climax.** In the drowned chapel three otter-folk children haul on the stolen bell. They are calling their mother, lost two nights
   in the fog.
4. **Reward.** Tilda hangs the bell again and pays.

*Nine clues lead to parts 1 to 3: wet prints on the landing, a cut rope, a fisher who heard ringing at midnight, and six more.*

**One event**
- *Journal:* The bell was heard at the drowned chapel, out on the Reedmere.
- **At the chapel.** Three otter-folk children haul on the stolen bell. They are calling their mother, lost two nights in the fog.
  The smallest shows her teeth and will not let go of the rope.
- Tilda pays when the bell is home.

### 2. The Mill That Grinds at Night

*Osric Penn, miller, in the inn: "My stones turn after dark, and there's no one there. Make it stop."*

**Five parts**
1. **Obstacle.** The mill door is barred from the inside, and the stones are grinding behind it.
2. **Setback.** The wheel turns backwards, against the stream, and the loft floor starts to shake loose.
3. **Climax.** Osric's apprentice, white with flour, feeds the stones his own grain. "If they stop, it wakes up." Something heavy moves
   under the floor.
4. **Reward.** Osric pays, and finds the lad his wages.

*Nine clues: flour on the apprentice's boots at breakfast, empty sacks in the ditch, dead fish below the wheel, and six more.*

**One event**
- *Journal:* Penn's mill, below the weir.
- **At the mill.** The wheel turns backwards, against the stream. Osric's apprentice, white with flour, feeds the stones his own grain.
  "If they stop, it wakes up." Something heavy moves under the floor.
- Osric pays when the stones are quiet.

### 3. Nine Geese to Harrow Fair (the kind that suits one event least)

*Wenna Tull, goose-girl: "Walk me and my nine to Harrow Fair. All nine, mind."*

**Five parts**
1. **Obstacle.** The drove road is under water at the ford, and geese will swim off downstream.
2. **Setback.** A fox has bitten through the wicker by morning. Eight geese are in the pen.
3. **Climax.** At Harrow Bridge the toll-keeper has roped the way shut. He holds the ninth goose, and round its neck is his lady's
   lost ring.
4. **Reward.** Wenna pays from her first sale.

*Nine clues: a drover's word about the ford, fox tracks, a notice about a ring, and six more.*

**One event**
- *Journal:* The road to the fair goes over Harrow Bridge.
- **At the bridge.** The toll-keeper has roped the way shut and wants the white goose. Round its neck, under the feathers, is his
  lady's lost ring. Wenna says she has never seen it before, and does not meet your eye.
- Wenna pays at the fair.
