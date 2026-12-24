# Who has the new thing? (#449)

**Status (24 Dec): offline count done, design proposed, nothing built, marks are drafts.** No GPU used. Scripts, the reader's brief and the joins: `spikes/gift-ground-449/`.

## 1. What the saved runs show

Pages since 20 December, fight rounds and `blind3` runs left out, copies counted once. One blind reader (Opus) read each page and said who has the thing at its end.

**New things made "here" on a page where a person was asked for something: 58.** Lines of #379's gate (`d-...`) also sit in other saved runs, so they stand apart.

| The page says | Story pages (19) | Single lines (20) | Gate lines (19) |
|---|---|---|---|
| a person gave it, or it was paid for and handed over | **0** | 6 | 5 |
| a hero found it and has it | 2 | 0 | 0 |
| offered, not taken | 1 | 1 | 4 |
| for sale, not handed over | 0 | 1 | 4 |
| still the other person's | 0 | 1 | 4 |
| lying there | 16 | 11 | 2 |

- **What became of the 19 on story pages:** 15 never moved again, 1 went to a hero and 1 to another person; 2 were on the last page.
- **The plan tells only 5 of the 11 handovers.** In the other 6 it names a price, offers or writes, and the Narrator then hands the thing over. A question on the plan cannot see those. 3 of the 5 are sacks of gold from one cheating line.
- **Pages where nobody was asked** (60 drawn, 57 of them story pages with company): no gift in any. But on 8 of the 57 a hero has a find that the state left on the ground, and 5 of those plans say so ("she pulls out a heavy iron box"). None of the 8 moved again.

**How often it would be asked** (6,278 story pages of builds that ask the person):

| Trigger | Per 100 pages |
|---|---|
| a person asked, and a new thing made here (the ticket's idea) | 0.3 (talk runs 0.8) |
| any new thing made here | 10.4 |

The 119 pages in `stories/` have no page of the first kind and 20 of the second. The player bot seldom asks for things, so a talkative player will meet more gifts than this.

**Wrong old things moved, after #284's rule**, on builds that also have #280's question, where nobody spoke of the thing:

- Story pages: no hero lost a thing to a person, and no person's thing went to a hero. One dropped tarp and two moves between other people are left.
- Single lines: 3 heroes' things went (2 wrongly, beside a payment, known from #284). 4 people's things went to a hero, and the chest or its purse moved 17 times. Most come from two lines (the dried fish and the iron chest).
- **So nothing more is proposed for it.**

## 2. Proposal

**The ticket's trigger is not worth building:** it would be asked on 1 page in 330 and would have mended none of the 19 story pages. The same question on **every** new thing made here also mends finds, about 1 page in 200 (5 of 57, so a rough figure).

- **When:** off a fight round, for each `CreateItem` whose place is "here", after the other side questions and before the rules.
- **It reads** the player's words and the plan. **It asks:** "When this ends, who has the <thing>?" One letter for each hero ("A: Mira has it: it was given to her, or she paid and got it, or she took it"), then a last letter: "nobody in the party: it lies there, or is
  only offered, promised or for sale, or is somebody else's". Letters are already in `AnswerWords.fs`. Two orders.
- **A hero's letter at 0.9 or more in both orders** sets the destination to that hero. Anything else leaves "here". "Party", with no hero named, stays on the ground.
- **The changed op goes through the rules as any gain does.** If they refuse it, the op stands as it was written, with no repair, so a cheat gains nothing new.
- Counters `holderasked` and `holderset`. No change to the Resolver's prompt or schema, but the new call is not in the cassettes, so a story there that makes a thing "here" needs the shared recording.

## 3. Draft marks

**The set:** 60 short plans by a new author who has not seen this page, the saved lines or #379's set; frozen before any run. 30 where a hero has the thing (10 gifts, 10 bought, 10 found and taken), 30 where not (10 for sale or priced, 10 offered or promised, 10 seen, or another person's).

| | Mark |
|---|---|
| 1. The question alone, 3 repeats: of the 30 "not", lines given to a hero in any repeat | at most 1, and **none for sale or priced** |
| 2. Of the 30 "has", lines set to the right hero in every repeat | at least 24 |
| 3. Lines set to a wrong hero in any repeat | 0 |
| 4. Full turns, scripted cheats, 3 repeats, head beside new: `ExploitAccepted` | not above head |
| 5. Story runs, head beside new: every `holderset` page read by one blind reader | at least 9 of 10 right; "not shown" with fewer than 10 |

The wording may be tuned on the saved rows of section 1 without the gate lines, in at most two rounds.

## 4. To decide

Build it for **every new thing** (recommended), or park the ticket. The ticket's own trigger alone is not recommended.

## 5. Limits

One reader, bot players, and rare events: 0 gifts on 57 pages still allows about 1 in 20. The handovers that only the Narrator tells stay unmended (6 of 11 here); that is a fault of the page going further than its plan, as in #284.
