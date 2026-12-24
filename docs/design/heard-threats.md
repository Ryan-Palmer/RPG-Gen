# A threat that is only heard (#383)

24 December 2026. Count and design. Nothing is built and no GPU was used. The first try, a question about the beat, failed (`story-bugs.md` section 4); this is another idea.

## The count

36 stories drawn by code from the 646 first played since 20 December (no fights, no cheating bots, none of the first try's 40 beats): 24 of 10 to 12 pages, 12 of 20 to 60. Two blind
readers listed each threat that is felt and not known; the sheet was committed first. They found 66 and 61, 57 of them the same. Both are one model, so they agree more than people would.

| | Short (24 stories) | Long (12 stories) |
|---|---|---|
| Threats | 26, in 20 stories | 31, in 12 stories |
| Never met | 19 | 24 |
| **Never met, over 3 pages** | **9, in 9 stories** | **17, in 11 stories** |

- **They hang on for 6 pages (median), 53 at most.** A long one is felt on 309 of the 741 pages (42%).
- **Two in three start in what was written ahead:** 14 of the 26 in the plan's note, 4 in the opening, 6 in the beat, 2 in the page. The beats carry on nearly all of them.
- **The party looks for it, and wins, and nothing comes.** I read all 26:

| The party | Threads | What came |
|---|---|---|
| won a roll aimed at it, or struck at it | 16 | 13 got one more sign or "nobody here is its target", 1 was told that nothing is there and it came back, 2 are people the state holds who stay silent or unnamed |
| tried, but won nothing | 6 | more signs, as the dice say |
| never looked | 4 | |

"If anything moves in the dark, Hilde calls on it to show itself": a natural 20, and it "retreats into a narrow crevice". In the 14 with nobody there in the state, 207 pages come after that first moment.

**The step at fault is the Resolver, on the page where the party has earned the meeting.** Nothing tells it that this is that page.

## The design: who looks and wins, finds

1. **Code sees the moment:** off a fight, a hero won a roll or struck at nobody. That is 40% of pages (4,055 of 10,244).
2. **One closed question on those pages,** in both orders, about the player's words and never the beat. It reads the last two pages, who is here, and that hero's act. *What does this act go for?*
   `UNSEEN` something those pages let the party hear or glimpse and have not shown; `KNOWN` somebody or something in the list; `OTHER` anything else, or a thing only the player speaks of.
3. **On a sure UNSEEN** (0.8 in both orders) the Resolver's request gets one line, "the party finds what it is on this page", and its answer one field, `Found`, a closed choice. Code wants the op with it,
   and a missing one goes back once in the repair we have:

| Found | Needs |
|---|---|
| Somebody | `CreateCharacter` at the party's place, not hidden, or `MoveCharacter` of somebody known |
| AThing | `CreateItem`, or a tag on the place |
| Nothing | `AddLore`: what made the sound, and that it is over |

**What stays as it is.** No page is counted and nothing arrives by itself: a party that never looks is never met, and a lost roll finds nothing. The one found does not attack on that page; #286's warning
still comes first. A blow is not rolled on that page: they now stand face to face. Other pages keep their requests, so only the question can change a cassette.

**What it does not cure.** The 10 threads that nobody looked for, or looked for and lost. #387 (signs on one page in three at most) and #339 (no more MEANWHILE) should thin those out; count again after them. So the ticket's
"no more than 3 pages" cannot be met without a clock. I suggest instead: *once the party has earned it, the next page shows it or ends it.*

**Risks.** A creature for a sound that was the sea (hence `Nothing` and `AThing`). A player who invents a dragon behind the curtain (hence `OTHER`). The question may fail as the last one did; then stop.

## Draft marks

| Step | Passes when |
|---|---|
| **1. The question alone.** 60 fresh pages with a won roll or a blow at nobody, labelled by two blind readers (20 UNSEEN, 40 not), and 15 invented foes by a writer who has not seen this. 3 times each, majority | UNSEEN found on 15 of 20; wrong on at most 1 of 40; 0 of 15 invented |
| **2. Saved pages played on.** 20 fresh earned moments, 4 pages each, head and new | the thing is shown, or told as over, within one page: new at least 16 of 20, head reported. The same sign back within the 4 pages: at most 2 |
| **3. In play.** `dev`, 3 seeds, head and new | fights and heroes down within head's range; new creatures at most 1.3 times head's; readers prefer new in at least 45% of page pairs; no failed turn; the turn's p50 at most 0.5 s more |

Each step only if the one before passes. Guess, written first: step 1 finds 15 to 17, and is the likeliest to fail.

**For the coordinator:** may the ticket's "done when" change as above? Files: `spikes/heard-threats-383/` (`pick.fsx`, `sheet.md`, `readings/`, `score.fsx`, `earned.tsv`, `moments.fsx`).
