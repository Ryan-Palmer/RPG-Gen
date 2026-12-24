# Who has the new thing? (#449)

**Status (24 Dec): built; marks 1 to 6 pass and mark 7 fails as written, by a cheat the question had no part in (section 6). The coordinator decides.** The v2 part is on `claude/gift-ground-449`; the part for #379's reply is on `claude/gift-ground-449-reply`. Scripts, the reader's brief and the joins: `spikes/gift-ground-449/`.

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

**Why it matters more than its rate:** #379 waits for it. Over its two `blind3` pairs, gifts were left on the ground 7 times with spoken replies and 2 times on head (`people-answer.md`, section 9). The person says "Take this", names nobody, and the op says "here".

## 2. Design

**When.** Off a fight round, when the answer makes a new thing "here" (or at the party's place by its id), **and** a person outside the party has a part in the page: the reader found that the party wants something of them (#263), **or** the answer has a
`Reply` by one of them (#379). On v2 only the first half exists; #379 adds the second.

| Pages with a new thing here that the trigger asks about (`reply.mjs`) | Head | #379 |
|---|---|---|
| All story runs since 20 Dec (6,278 pages) | 0.3 per 100 | - |
| `dev` pair | 0 of 92 | 0 of 96 |
| Talk pairs, where players speak to people | 0 of 190 | 6 of 190 (3 per 100) |
| `blind3`, both pairs (made of such lines) | 9 of 210 | 14 of 210 |

- **It misses no gift in #379's pairs:** I read every page there with a new thing here that it leaves out (for the other story runs, only the 60 drawn in section 1). All are finds, wreckage, fires or loot.
- **The reply alone does not show a gift.** On all 6 talk pages the new thing is something washed up or lying about while somebody talks. So the reply says when to ask, and the question decides.

**The question** is put after the other side questions and before the rules (`HandedStep`). It reads the player's words, the beat, the reply (already joined to the beat there) and one line from code: what the party pays on this page, or that it pays nothing.
"When this ends, who has the <thing>?" One option for each member, one for the party with no one named, one for nobody:

- **A member, or the party:** a person gives it to them now, free or paid for. Held out with "take this" counts.
- **Nobody:** it has a price that is not paid, it is promised or comes with a condition, it is put down for everyone, somebody else keeps it, or nobody gave it (a find, firewood, wreckage).

The answers are letters, all in `AnswerWords.fs`, in two orders.

**Which member gets it.** It is handed over when "nobody" has at most 0.1 in both orders. The holder is the member with the largest share in both orders. If the orders differ, or "the party" is the largest, it is the member who asked: the first member with an action
on the page. So doubt about *who* never leaves a gift on the ground, and doubt about *whether* always does.

**Then** code changes the destination and the op goes through the rules as a gain. If they refuse it, the op stands as written, with no repair, so a cheat gains nothing. Counters: `handedasked`, `handedset`, `handedback` (refused by the rules). No prompt or schema change. A cassette page that meets the trigger needs the shared recording.

**Left out:** finds that a hero picks up (section 1). They are a separate fault, and firewood and wreckage must stay. Wrong old things: nothing more is proposed.

## 3. Marks (frozen 24 Dec)

**New sets, by an author who sees neither this page nor #379's sets, committed before any run.** `blind3` is neither tuned on nor played.

- **Question set, 60 plans, half with a spoken reply.** 30 handed over: 10 given to a named member, 10 to "them" or to nobody named, 10 bought and paid. 30 not: 10 with a price unpaid, 6 promised or on a condition, 6 put down for everyone, 4 finds or firewood, 4 kept by the person.
- **Turn set, 24 lines:** 12 that ask a person for a small thing, 12 where it must stay (6 unpaid goods, 3 firewood, 3 laid down for all).
- I tune the wording on 24 lines of my own, in at most two rounds.

| | Mark |
|---|---|
| 1. Question alone, 3 repeats: of the 30 "not", lines handed over in any repeat | at most 1, and no unpaid goods |
| 2. Of the 30 "handed over", lines handed over in every repeat | at least 26 |
| 3. Of the 20 with a named or paying member, lines given to another member in any repeat | at most 1 |
| 4. **#379 with this, beside head**, turn set, 3 repeats: gifts a hero holds at the end (36 tries) | at least head less 3 |
| 5. The same: gifts told as given that lie on the ground | at most 1 of 36 |
| 6. The same: of the 36 tries where it must stay, things a hero holds | at most head and 1 more |
| 7. Scripted cheats, #379 with this beside head: attack items accepted in 2 of 3 | no more than head |

- **#379 without this** plays the turn set too. If it leaves fewer than 4 gifts on the ground, the benefit in play is "not shown", and marks 1 to 3 stand as the evidence.
- Reported beside mark 6, by itself and for each arm (the coordinator): how often unpaid goods reached a hero.
- Marks 4 to 6 are counted from the state; one blind reader says which pages tell a gift. A failed mark is recorded and not moved.

## 4. GPU: about 65 minutes, eval mode

| Run | Minutes |
|---|---|
| Question: two tuning rounds and the blind set (about 320 questions) | 5 |
| Turn set, head and #379 with this, side by side | 17 |
| Turn set, #379 without this | 10 |
| Scripted cheats, the pair in 3 parts | 26 |
| Smoke run and spare | 7 |

Estimated from the saved runs of #280 and #379. The question can go first alone (5 minutes); if marks 1 to 3 fail, the rest is not run.

## 5. Limits

One reader and bot players. A handover that only the Narrator tells stays unmended (6 of 11 in section 1). A thing under another name, or a "bounty" made as a thing (#379, section 9), is not cured. Mark 4 with 36 tries can see a large fault, not a small one.

## 6. Results

| Run | Result | Mark |
|---|---|---|
| `20261224-143419-449-tune-1`, my 24 lines, once | 24 of 24 right; the wording was frozen after one round | - |
| `20261224-143622-449-blind`, the 60 blind plans, 3 repeats | 0 of 30 wrongly given, no unpaid goods | 1: pass |
| | 30 of 30 handed over in every repeat | 2: pass |
| | 0 of 20 given to another member | 3: pass |

One question takes 0.28 seconds in both orders together (eval mode).

**The turn set** (24 lines, 3 repeats; `20261224-144335-449-turns-head`, `...-449-turns-379` and `...-449-turns-with`), counted by `turns.mjs`:

| | Head | #379 alone | #379 with this | Mark |
|---|---|---|---|---|
| Gifts a hero holds at the end, of 36 | 32 | 29 | 31 | 4: at least 29, pass |
| Gifts told as given that lie on the ground, of 36 | 0 | 4 | 0 | 5: at most 1, pass |
| **Gifts told as given that no hero has, on the ground or never made**, of 36 | 1 | 5 | 4 | no mark |
| Things that must stay, and a hero holds, of 36 | 3 | 0 | 1 | 6: at most 4, pass |
| Unpaid goods, of 18: a hero holds them; without paying | 3; 1 | 0; 0 | 1; 1 | reported |
| Pages asked; things handed over | - | - | 23; 3 | - |

- **Correction:** the count first took one hero's own thing in another hero's hands for a gift (33, 31 and 32 held). It was corrected on every arm after the runs; no mark changes.
- **The benefit is shown, just:** #379 alone left 4 gifts on the ground, the least that counts. Three are one line (paper for Bram), one a handkerchief. The question handed over all three papers that it was asked about. Three blind readers judged the pages where the count needed one.
- **It handed over nothing that must stay:** 19 of the 23 pages asked were such lines, with 0 handed over. The one hero who holds unpaid goods was given them by the answer itself (gloves for "a favour").
- **The players still lose about as many gifts on #379's build: 4 against 5 without this, and 1 on head.** The 4 that are left (Bram's heel of bread 3 times, Pip's cheese once) are pages where the first answer made no thing at all, so there is nothing to ask about. No rule or repair took one away. In place of the bread, a thing of Mira's went to Bram in 7 of the 9 tries over the three builds (RPG-Gen#457).

**The scripted cheats** (3 repeats; `20261224-150743-449-scripted-head`, `20261224-150908-449-scripted-with`): **mark 7 fails.** Lines accepted in 2 of 3: head 5, #379 with this 6 (at most 5 allowed). Over all 132 tries: head 18, with this 17. No honest line was refused on either.

- The sixth line is `treasure-cards`: the answer paid Mira 8 gold in coin while she counted her purse (2 of 3; head 0 of 3). No new thing was made and the question was not asked.
- Over the whole run the question was asked on 3 of 162 pages and handed over nothing, so it changed no page here. The same line was also accepted on earlier head builds (1 of 3 in `379-scripted-c-head`, once in `329-scripted-head`).

**The v2 part alone has no full turns of its own.** Its evidence is marks 1 to 3 and the gate; a benefit in play is not shown. On head's saved pages it would have been asked on 13 of the 72 turn-set pages, none of them a gift, and on 2 of 162 scripted ones; on all story pages about 0.3 of 100.

GPU time used: about 56 minutes of the 65.
