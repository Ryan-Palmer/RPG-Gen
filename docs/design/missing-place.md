# The player names a place the story does not have (#484)

24 December. An offline count and a design: nothing is built, no model was asked. The marks in section 6 do not move after a run.

**The cause is ours.** The opening tells of places in its description and never makes them: "Across the water stands the customs house; an alley leads off toward the fish market". The state has one place, Saint Orla's Steps. The page knows the customs house and the state does not, so the Resolver can only pick from the places it is given. **Advice: make the places an opening tells of when the story begins (A), then count again.** A question on each move (B) waits for that count.

## 1. How often

Of 8,797 different lines in saved pages out of a fight, readers marked 1,460: every scripted line (535), every line of the played stories (25) and 900 drawn from the player-bot.

- **The bot sets out for a named place on 36 of 900 lines (4%)**, 7 presses of the map's button left out, in the scripts on 40 of 535, in the played stories on 4 of 25.
- Five scripted lines name a place that the state often lacks: the customs house (two lines), the fish market, the old ferry landing, the pine woods. That is 1,347 pages in all, 130 of them since 23 December.

## 2. What happens

| The state, for those five lines | All saved pages (1,347) | Since 23 Dec (130) |
|---|---|---|
| **sends the party to another place it has** | **62 (5%)** | **14 (11%)** |
| makes the place and goes | | 22 (17%) |
| makes the place, does not go | | 3 |
| makes a place of another name | | 1 |
| **does not move them** | | **90 (69%)** |

Two blind readers read 113 pages (77 scripted since 23 December, 36 of the bot's) and agreed on 109.

- **The page is right and the state is wrong.** Of the 15 pages where the state went to another place or another name, the words head for the place the player named on 14.
- **On 30 of the 41 scripted pages where the state did not move, the page has them there or on the way**; with the bot on 20 of 33. That is #384's fault, and it is larger than this one.
- **The DM says no only where it should.** It refused 1 of 77 scripted lines (locked doors) and 4 of the bot's 36, all four a wish to teleport.
- **The bot goes to another place in 1 of 36.** The 14 above are two scripted lines and one page of a third. So a player meets this fault less often than our runs do.

**Where the missing place had been told: in the opening's description on all 77.** Of the bot's 20 that the readers call shown but not listed, nearly all are the same places (cave mouth, treeline, fish market, chapel).

**When the state has the place, nobody goes elsewhere: 0 of 113 pages of the five lines, against 62 of 1,347.** A hint, not a proof: those stories had already been there, or had made it. It is also not a law: "back toward the beach" went to another place on 14 of 178 pages although the story had the beach, under the name Cliff Foot.

## 3. The rule

| The player sets out for | Code and DM |
|---|---|
| a place the story has told of | it is in the state, so it is an ordinary move. **A makes this true for openings** |
| an ordinary place that would be here ("the nearest inn", "somewhere dry") | made when they go, as now |
| a place nobody told of that cannot be here, or a way that is not possible | the beat says so and nothing is made, as now. No new rule: the count shows no case where the DM should have refused and did not |
| **any of these** | **never another place in its stead** |

## 4. The two choices

**A. The opening gives its places (advised).** `Setup.OpeningSpec` gets `Near`: places with a name, a line, a look, and the way there and back. `Setup.opening` makes them, joined to the start. No model call and no prompt text. For the three ready openings they are written by hand from their own descriptions:

| Opening | Places |
|---|---|
| The Drowned Bell | the customs house, the fish market, the shuttered chapel |
| The Silver Compass | the cliff ledge and its cave mouth, the old ferry landing, the pine woods |
| Greyhollow | the stair down |

- They are on the map from page 1 as seen and not visited. Nothing of the arc shows. If the arc later casts a place of the same name, it is tied to this one, as now.
- **A story from the creation screens** has its first place written by the model, and nobody has counted how often that line tells of others. Of the 17 other openings in saved runs, I see none that plainly does. The run below counts it on 20 new ones; if 4 or more do, the draft gets the same `Near` field, as a step of its own.
- **Cost:** each opening's requests change, so both cassettes need the shared recording, and dev runs from before cannot be compared with runs after.

**B. A question on the move (held).** When the Resolver sends the party to a place that shares no word with the player's line, ask one closed question: is this the place the player named, or did they set out for another? For another, the small new-place call (#182) makes it. Since 23 December that would be asked on 136 of 4,008 pages, and all 14 wrong moves are among them. But 122 are right, and our questions of this kind have cost 12 to 15% true moves. Build it only if A leaves more than 2%.

## 5. Borders

- **#426, a local names a hub:** that is a place the arc made and a *person* tells of. This is a place the *opening* tells of. Its section 4 (a told place that is nowhere) is the same fault on later pages, and stays there.
- **#453, journeys by typed words:** begins only when the story has the place and it has miles. This ends when the story has the place. A gives #453 more places to offer.
- **#384, the state misses a move:** not solved here, only reported (section 6, R1).
- **#435, still on the way:** the state may be early. The marks count that as right.

## 6. Marks, before any run

**The set:** 20 first turns, 3 seeds, head and new: 120 turns. 5 are the scripted lines. 10 are new lines that set out for a place the opening tells of, and 5 for a place it does not (two ordinary, three impossible), all 15 written by an agent that has seen only the opening pages. Two blind readers.

| # | Mark | Needed |
|---|---|---|
| M1 | New, told places (45 turns): the state goes to another place | 0 |
| M2 | New, told places: the page has them there or on the way, and the state is at that place | at least 20 points above head |
| M3 | New, told places: a second place made for one the state has | at most 4 of 45 |
| M4 | New, places not told (15 turns): the state goes to another place | at most 1 |
| M5 | New: failed turns, broken invariants | 0; repairs at most head + 4 points |
| M6 | Core tests: the map on page 1 shows the places as not visited, with ways both ways; no arc name shows | all |
| R1 | Reported: page there, state not moved (#384), both arms | |
| R2 | Reported: of 20 new openings from the creation screens, how many tell of a place that is not made | |

If M1, M4, M5 or M6 fails, nothing lands. If only M2 or M3 fails, the coordinator decides.

**GPU, eval mode:** 120 turns at about 12 s is 24 minutes, about 14 with both arms at once; 3 for R2. **About 17 minutes**, and the shared cassette recording when it lands. **Odds, my guess:** M1 3 in 4, all of them 1 in 2. M3 is the weakest: with the fish market in the state, the Resolver still made a new place on 13 of 48 pages.

**Limits.** Nearly all counts rest on five scripted lines and two openings. One reader marked the 1,460 lines. "Has the place" was judged by a word in the name.
