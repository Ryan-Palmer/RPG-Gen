# A find that a hero picks up (#455)

**Status (24 Dec): parked by the coordinator; nothing is built and the marks were never frozen.** It is rare, no saved story broke because of it, and the design would let the Narrator's words change the state. Take it up again if play shows that finds go missing. Scripts and brief: `spikes/picked-up-455/` on the branch `claude/picked-up-455`.

## 1. The count

12,524 saved story pages since 20 December leave a new thing on the ground on 9.6 of 100. Blind readers judged 237 of them, the plan and the page apart. (A second reader on half: 309 of 310 the same on "a hero has it".)

- **On 16 of 237 (7%) the page says a hero has it:** about 0.6 of 100 pages (95% interval 0.4 to 1.0). With company 11 of 111; #449 found 8 of 57.
- **The plan says so on only 4 of the 16.** On 12 it leaves the thing lying, and the Narrator has the hero pick it up. On 15 of the 16 that hero had passed a roll; one had failed. One is a cheat's own pouch.
- On 29 more a hero only reads, touches or reaches for it. 192 lie, burn, are used, or are somebody else's.
- **Later pages:** 8 of the 16 were left behind when the party moved on, 2 came to a hero, 6 still lay there. No act was refused only because a thing was left on the ground (2,558 refused acts checked). Twice a hero used a thing that lay elsewhere. **So the harm is a find missing from the character sheet.**

**A second fault:** the player picks up a thing that already lies there. 16 such tries reached a hero; on 7 more the plan says that the hero has it and no op moves it (my reading, not blind). It is rarer, but the player asked for the thing.

**The 119 local pages:** 22 such things. One later pick-up worked. One thing was carried to another place and set down, and the state left it behind; this design does not mend that.

## 2. Can code tell, or #449's question?

- **Code cannot.** The best signals choose 5 or 6 things that must stay for each one taken.
- **One more option in #449's question is not enough.** It reads the plan (4 of 16), and its "nobody" answer holds finds on purpose, so its passed marks would open again.

## 3. Design: ask the page

After the Narrator, beside the picture-cast question, off a fight round: "When this page ends, who is carrying the <thing>?" One letter for each member and one for nobody, in two orders. **Nobody:** it lies or burns there, was only seen, read, touched or reached for, was dropped, is too big to carry, or somebody else has it or wants paying for it.

- **Asked about** a thing that still lies where the party is after the ops, and that the page names; at most 4. What #449 has handed over is not asked again. **A:** new things only, at most 9.6 of 100 pages. **B:** also old things that the player's line names, 4.1 more. I propose B: one question for both faults.
- **It moves** only when "nobody" has at most 0.1 and both orders name the same member. The move goes through the rules; if they refuse, the thing stays.
- It should also see the handovers that only the Narrator tells (6 of 11 in #449). No old prompt changes; some cassette pages need the shared recording.

**The choice for you:** this makes the Narrator's words into state, and today the Narrator may not invent changes. The other way is to tell the Narrator that the thing stays where it lies. That keeps the rule, but takes the find away from a hero who passed the search, and it changes a prompt and needs an A/B. I prefer the question.

## 4. Draft marks

**Set 1:** 90 page texts by a new author. 30 taken: 18 finds, 7 old things, 5 handed over. 60 must stay: 12 wreckage, boats and big things; 8 fires and firewood; 10 only seen; 10 read, touched or reached for; 6 unpaid or offered goods; 6 after a failed roll; 4 cheating lines; 4 dropped again.
**Set 2:** the 890 or so saved things that nobody has read, asked once. A blind reader reads all that move and 100 that stay.

| | Mark |
|---|---|
| 1. Set 1, 3 repeats: of the 60, moved in any repeat | at most 1, and no fire, wreckage or unpaid goods |
| 2. Of the 30, moved in every repeat | at least 25 |
| 3. Given to another member in any repeat | at most 1 |
| 4. Set 2: of those moved, the page says a hero has it | at least 9 of 10 |
| 5. Set 2: of the 100 that stay, a hero has it | at most 3 |
| 6. Time added when one thing is asked about, p95 | at most 0.6 s |

**GPU: about 20 minutes**, eval mode (sets 10, smoke run and cassettes 10). No A/B play: the saved pages are the real spread.

## 5. Recommendation

**Build it after #449 is merged, behind faults that a player meets more often.** Parking it is also reasonable: it is rare, and no saved story broke because of it. Limits: 16 cases are few, and bot players seldom name old things.
