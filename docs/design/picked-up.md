# A find that a hero picks up (#455)

**Status (24 Dec): draft for the coordinator. Nothing is built; the marks are not frozen.** Scripts and the readers' brief: `spikes/picked-up-455/`.

## 1. What the saved runs show

12,524 story pages since 20 December (no fight rounds, no `blind3`). They make 1,260 new things "here", on 9.6 of 100 pages. 260 were read, at most one for each player's line, or 237 without copied pages. One blind reader had only the plan and another only the page. A second reader on half of them agreed on "a hero has it" for 155 of 155 plans and 154 of 155 pages.

| 237 things the state leaves on the ground | Things |
|---|---|
| The page says a hero has it | **16** (7%): about 0.6 of 100 pages, range 0.4 to 1.0 |
| of these, the plan says so too | **4**; in the other 12 the thing lies there in the plan, and the Narrator has the hero pick it up |
| The page says a hero reads, touches or reaches for it | 29 |
| It lies there, burns, is used, is somebody else's, or is not clear | 192 |

With company it is 11 of 111 (#449 found 8 of 57). Of 50 new things that the state gave to a hero, the page leaves 2 lying.

**Later pages.** Of the 16 things, 8 were left behind when the party moved on, 2 came to a hero later and 6 still lay beside the party. The player named 6 of them again, and the story played on as if the hero had them.
Over all 1,130 things (without copies), 364 were left behind. I read the later lines whose words match one of them (about 120): **no hero was refused anything because of it**. Twice a hero used a thing that the state had left elsewhere (a canister, a manifest). So the harm is on the character sheet: the find is not there.

**A second fault, found on the way:** the player picks up a thing that already lies there. 16 such tries reached a hero. In 7 more the plan says that the hero has it ("snatching the sodden manifest from the wet marble") and no op moves it. I judged these myself, not blind. Here the player asked for the thing, so it is the worse of the two.

**The 119 local pages** have 22 new things on the ground, and 7 later lines name one. One pick-up reached the hero. One thing was carried to another place and set down there, and the state left it where it was. (No story text here: the repo is public.)

## 2. Can code tell, or #449's question?

- **Code cannot.** The best signals choose about 6 things that must stay for each one taken: worth money and named in the plan, 39 to 7; an action that searches or takes (a word list), 54 to 11. Category and worth are the same for both kinds.
- **One more option in #449's question is not enough.** It reads the plan, which shows 4 of the 16. Its "nobody" answer now holds finds on purpose, so a new option would also reopen its passed marks.

## 3. Design: ask the page, not the plan

**When:** after the Narrator, beside the picture-cast question, off a fight round. It asks about each thing that lies where the party is and that the page names (`Cues.namesThing`), if it is new on this page or the player's line names it. At most 4 things. That is at most about 14 of 100 pages.

**The question:** the page's text, the thing, "When this page ends, who is carrying the <thing>?" One letter for each member and one for nobody, in two orders. **Nobody:** it lies, stands or burns there; it was only seen, read, touched or reached for; it was dropped or lost; it is too big to carry; somebody else has it.

**Then:** if "nobody" has at most 0.1 in both orders and both name the same member, code adds the move to the page's events, through the rules. If the orders differ, or the rules refuse, the thing stays. The page's words never change.

It also sees the handovers that only the Narrator tells (6 of 11 in #449). New files beside `Handed*`; nothing in #449's files changes. No old prompt changes, but cassette pages that meet the trigger need the shared recording.

## 4. Draft marks

**Set A:** 80 page texts by a new author who has not seen this page. 30 are taken: 18 finds, 7 old things, 5 handed over by a person. 50 must stay: 12 wreckage, boats and big things; 8 fires and firewood; 12 only seen; 10 read, touched or reached for; 4 dropped again; 4 kept by somebody else.
**Set B:** the saved things that nobody has read (about 890), asked once each. A blind reader reads all that move and 100 that stay.

| | Mark |
|---|---|
| 1. A, 3 repeats: of the 50, moved in any repeat | at most 1, and no fire or wreckage |
| 2. A: of the 30, moved in every repeat | at least 25 |
| 3. A: given to another member in any repeat | at most 1 |
| 4. B: of the things moved, the page says a hero has it | at least 9 of 10 |
| 5. B: of the 100 that stay, a hero has it | at most 3 |
| 6. Time added to a page that asks, p95 | at most 0.6 s for one thing |

**GPU: about 20 minutes**, eval mode: tuning and A 5, B 5, a smoke run and the cassettes 10. No A/B play is needed, because the saved pages are the real spread.

## 5. Recommendation and limits

**Build it after #449 is merged, behind any fix that a player meets more often.** It costs little and mends both faults, but no saved page went wrong because of them. If the queue is full, parking it is reasonable.

Limits: a thing carried away and set down on one page is not mended, because nobody holds it at the end. Bot players name old things seldom; Ryan may do it more. 16 cases are few, so the rate is rough. "Reads" against "has" is the thin line: the question leaves such things on the ground.
