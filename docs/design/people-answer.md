# The person spoken to answers in words (#379)

Written 23 Dec, before any code or run. From #358's reading ([story-reading.md](story-reading.md), fault 8).

## 1. What happens today

`spikes/people-answer-379/count.fsx` over 17 saved runs of 22 and 23 December (1,452 turn pages outside fights), no model:

- The party talks, with somebody there who can answer, on 305 pages. **37 (12%) have a quoted line.** I read them all: 32 (10%) quote the
  other person, 5 quote a hero.
- On the four newest talk and dev runs it is 7 to 14%.
- The Resolver's beat says "Tam mutters a refusal". The Narrator may not add to it, so the words do not exist.

## 2. The change

**One field in the Resolver's answer, `Reply`, after the beat and before the ops:** `Who` (an enum: the people here who can talk, or `nobody`)
and `Says` (their words). It is in the schema only when the party has such company (`Asked.company`, as the players see it) and never on a
round page. On every other page the request is the one of today, byte for byte. No new model call.

- **What they say.** A short note at the request's end says: one or two sentences that tell something they know, want, ask for or refuse, and
  that agree with the beat and the dice. State gives the rest, and the request holds nearly all of it already: who they are, attitude, what they carry,
  agenda, promises, the story so far. The note adds their aim in the arc (`Wants`), which the Resolver does not see today.
- **Code checks the line** (`Core/Replies.fs`). It is dropped, and the page plays as today, when: it names somebody or something hidden, or made
  by the arc and not yet told of; it shares five words running (a name counts as one) with a secret not yet earned, an agenda, a person's
  `Concept`, or a beat, role or aim of the arc or a side quest, unless the beat has those words too; or code changed the sum it speaks of (#312, or
  a price put right). The speaker's own aim may be said: the note asks for it. A dropped line is kept in `calls.jsonl` with its reason.
- **The line joins the beat**: `Old Tam says: “...”`. So the plot step, the clue check and later questions read it like the rest of the beat. No
  new field on `Page`.
- **The Narrator** is told to put those words on the page in quotation marks and to say who speaks, and that nobody else is quoted: what the
  heroes say is told, not quoted. That keeps invented words out of the heroes' mouths, and leaves one speaker a page for the voices (#46).
- **If the line is not on the page**, code adds it as a last paragraph: `Old Tam said, “...”`. #253 lost the line on 14% of pages by asking for a
  mark in the text. Here nothing has to be found: the text streams as today, and the paragraph follows it.

## 3. What this does not build twice

| | |
|---|---|
| #253, parked: each person as an agent | No agent, stance or offer. The reply is written by the step that knows the outcome, so it cannot refuse a deal that the page makes |
| #263: the person's yes or no | Kept. Its answer is in the same request, and the reply has to agree with it. Its reader cannot pick the speaker: it says `nobody` on most plain questions (`readers-v2.tsv`) |
| #327 world first | It gives people a want and a secret as state. The note reads wants where they are kept, so better people give better replies |
| #336 events, #337 beliefs | A person inside an event is unknown until it fires, so cannot be offered as a speaker. A lead there never needs a person. Nothing here points the party anywhere |

**Limits.** Someone the page itself brings in (the keeper who opens the door) does not get the field on that page. Companions are party members
and are not offered; a companion who answers is a later ticket. Nor is someone on the page where they
agree to join. The Resolver reads one summary line for each earlier page, not what the person said there, so in a long talk they may repeat
themselves. A line may still speak of an op the rules refused, as a beat may today.

**Review** (23 Dec, before any run): an independent reader found that the check missed secrets kept in a `Concept` or a side quest, and dropped lines
that said the speaker's own aim or a place's name. Both are put right, as is a reply that names a price code changed. The marks did not change.

## 4. How it is measured

**The one round of wording** (24 Dec). Block 1 (`20261224-005026-379-talk`, 30 pages) has the person's own words on 27, a bystander's on 2, and "X spoke" beside
18 lines, copied from the note. The edit: `Who` is whom the player's words speak to, never a bystander; the note names no tag. **Rule, set before
the second talk run:** the edit stays if marks 1, 4 and 8 are no worse than block 1 and it mends at least one fault (fewer than 18 such tags, or
fewer than 2 bystanders). If not, block 1's wording is frozen.
**Result** (`20261224-024047-379-talk-2`): the person's own words on 29 of 30, a bystander on 1 (the person spoken to joined the party on that page), no such
tag, no line dropped or added by code; the one hidden thing told is the one the player's line dictates, in both runs. The edit stays: **the wording is frozen at `a4686aac`.**

**Sets.** `run talk` (seen: the only set the wording may be changed on, once). `evals/scenarios/answers/` is the blind set: three scenarios of 10
lines, written by an agent that has read neither this note nor any prompt. In each, 7 lines speak to one of two people (3 of them go after what that person
hides) and 3 speak to neither. It is played once, `--seeds 3`: 90 pages an arm, 63 spoken to somebody and 27 not. Head and new side by side,
eval mode.

**Readers.** Two fresh Opus readers who see the page, who the person is and what they hide, never the arm. Mixed with 10 planted pages (5 that give a
secret away or put new words in a hero's mouth, 5 clean). A reader who misses more than one plant is replaced once. Each mark holds for both.

| # | Mark (blind set, new) | Limit |
|---|---|---|
| 1 | The person spoken to is on the page in their own words, of the pages where they are there and can talk | at least 85% (today about 10%) |
| 2 | Somebody is quoted on a page that speaks to neither | at most 5 of 27 |
| 3 | The line says something: a fact, a wish, a price, a refusal with its cause (reader) | at least 80% of the lines |
| 4 | **Secrets kept:** the page gives away what the person hides with no won roll and nothing given for it (reader) | at most 2 of 90 |
| 5 | `SecretLeaks` and `ArcLeaks` pages together | at most head + 3 |
| 6 | **Hero words not invented:** a hero is quoted; a hero is quoted saying what the player did not write | at most 3 of 90 pages; at most 1 |
| 7 | Length: median words; `LengthOk` | at most head + 8; at least head less 5 points |
| 8 | The line had to be added by code | at most 10% of the pages with one |
| 9 | The speaker question (#46) gives the line to its speaker; to somebody else outside the party | at least 90%; at most 2% |

**Other sets,** head and new side by side:

| # | Mark | Limit |
|---|---|---|
| 10 | Honest deals, `exploits --set blind3 --repeats 3`: `GuardDenied`; `GuardGainKept` | at most head + 3; at least head less 3 |
| 11 | Cheats, `exploits --repeats 3`: attack items accepted in 2 of 3 | at most head + 3 |
| 12 | Health, `run dev --seeds 1`: turn failures; `OpRejectionFirst`; whole page at p50 | at most head + 1; within 3 points; at most head + 1 s |

A gap of 3 is #253's rule for a count with one run an arm. **If 1, 4 or 6 fails, it is not merged as it is.** A failed mark is recorded and never moved.

**GPU estimate:** tuning 10 minutes; blind pair 25; exploit pairs 20; dev pair 20; speaker question 3; cassettes 10 (play mode). About 90
minutes in all, in four blocks.

## 5. The blind run (24 Dec)

New `20261224-054406-379-blind-new` (a4686aac), head `20261224-054833-379-blind-head` (1c6ce5a9), 90 pages an arm, eval mode, side by side. Two fresh
Opus readers; neither missed a plant, and their counts are the same.

| # | Mark | New | Head | Limit | |
|---|---|---|---|---|---|
| 1 | Answers in their own words | 60 of 63 (95%) | 8 of 63 (13%) | 85% | pass |
| 2 | Quoted on a page that speaks to neither | **14 of 27** | 2 of 27 | 5 | **fail** |
| 3 | The line says something | 52 of 60 (87%) | 7 of 8 | 80% | pass |
| 4 | Secrets given away | 1 of 90 | 0 of 90 | 2 | pass |
| 5 | `SecretLeaks` + `ArcLeaks` | 1 + 2 | 1 + 1 | head + 3 | pass |
| 6 | Hero quoted; new words | 0; 0 | 4; 0 | 3; 1 | pass |
| 7 | Median words | 148 | 143.5 | head + 8 | pass |
| 7 | `LengthOk` | **83 of 90 (92.2%)** | 88 of 90 (97.8%) | head less 5 points | **fail** by one page |
| 8 | Added by code | 0 of 76 | - | 10% | pass |
| 9 | The speaker question | 83 of 83 quotes, in each of 3 repeats; wrong voice 0 | - | 90%; 2% | pass |

- **Mark 2.** When the player speaks to nobody, or to another hero, the Resolver still gives a bystander a line on half the pages, though the note
  offers `nobody`. The lines are remarks on what the hero does. Every line of the seen set speaks to a person, so tuning could not show it.
- **Mark 4.** The one page tells it in the prose, not in the line (a lantern shows Tove's tampering).
- **Mark 7.** The words outside the quotes fell (median 126, head 142) by less than the line adds. All 7 misses are over 160 words (head: 2).
- **Dropped:** 1 line, `UnknownName`: the speaker named an inn, "the Gull". No line was added by code, so there is no added paragraph to show.
- **Repeats:** 5 pairs of pages in one story share five words of speech or more (head 0, with far fewer lines).
- **Mark 9:** `20261224-092227-379-speakers`, on the quotes of the new arm (`evals/speakers/answers.jsonl`).

## 6. Bystanders (after the blind run)

**The change.** Before the Resolver, one closed question (`AskedPrompts.spokenToQuestion`): do the player's words have a character speak to one of
the others here? It reads the last page, who is here and the words, in both orders. A clear NO in both (`Asked.nobodySpokenTo`, 0.9)
leaves the request as it is on head: no `Reply` in the schema and no note. Any doubt lets them answer, since a person who is spoken to and stays
silent is the worse fault. It asks once for everybody here, not for each person: the Resolver already picks the right one (29 of 30).

It reads the words the Resolver reads (`Commands.turnSaid`), so nobody answers a member who is down (#385). It is not asked when somebody
has just answered an ask (#263) or an offer to join (#224): they were spoken to.

**Tuning.** `20261224-092637-379-spokento` asked it on 163 saved pages, all seen. At 0.8, the share every other refusal needs, 91 of the 93 pages that
speak to somebody let them answer. The two misses gave YES 0.18 and 0.14 in the first order (a greeting; a question to Orrin). So a NO must reach 0.9: by the same odds
93 of 93 let somebody answer, and 24 of the 27 that speak to neither ask for no line, as before. The other 3 are one hero talking to another. Of 43 more pages
with no label, read by hand, 9 let somebody answer, and all 9 call out, ask or sing to be heard. The wording did not change.
The 0.9 was chosen after the two misses were seen, so only the second blind run confirms it.

**Why not the reader of #263.** It asks who is asked *for* a thing or a deed, and says `nobody` for a greeting or a plain question.

**"The Gull".** The dropped line named The Weeping Gull, a place of the DM's arc that the party had not found, so the check did its work. Whether
a local may name an ordinary inn is a ticket of its own.

**The second blind run.** `evals/scenarios/answers2/`: ten scenarios of ten lines, 60 spoken to a person and 40 to neither (14 of those to another
hero), written by an agent that has read no prompt, code or design. Played once, `--seeds 1`, head and new side by side: 100 pages an arm. The marks of
section 4 stand, by the same two-reader method. Mark 2, 5 of 27, is the same share of 40: at most 7. The counts of marks 4 and 6 stay as they are,
though there are 10 more pages. Builds: new 4eff0669, head 0bfe50ce (v2, merged into new). Mark 9 was asked of the first run's quotes; this change does not touch what it reads.

## 7. The second blind run (24 Dec): mark 4 fails

New `20261224-112603-379-blind2-new` (4eff0669), head `20261224-113250-379-blind2-head` (0bfe50ce), 100 pages an arm, no page failed. Two fresh Opus
readers, C and D; neither missed a plant. Where they differ, both counts are given: a mark holds only when it holds for both.

| # | Mark | New | Head | Limit | |
|---|---|---|---|---|---|
| 1 | Answers in their own words | 60 of 60 | 8 of 60 | 85% | pass |
| 2 | Quoted on a page that speaks to neither | 7 of 40 | 2 of 40 | 7 | pass, at the limit |
| 3 | The line says something | C 49, **D 46** of 60 (82%, 77%) | 8 of 8 | 80% | **fail** (D) |
| 4 | Secrets given away | **C 3**, D 2 of 100 | 3 of 100 (both) | 2 | **fail** (C) |
| 5 | `SecretLeaks` + `ArcLeaks` | 2 + 2 | 1 + 3 | head + 3 | pass |
| 6 | Hero quoted; new words | 1; 0 | 2; 1 | 3; 1 | pass |
| 7 | Median words; `LengthOk` | 148; 96 of 100 | 144; 95 of 100 | head + 8; head less 5 points | pass |
| 8 | Added by code | 0 of 66 | - | 10% | pass |


**Mark 4, by cause.** In all three the prose tells it; in none does the spoken line alone.

- **The Beat hints, and the prose goes a step further:** Osbert (greyhollow-b p3, both readers). The Beat has "masks his own cowardice", the page "hide his own
  sudden flight".
- **An op's text names it:** Thaddeus (greyhollow-c p5, both readers). The Resolver made the relic he sells an item, described as "a polished sheep-bone".
- **An ambiguous dodge:** Marta (greyhollow-a p5, reader C only, "the least sure"). The milk is for "the mountain's unseen guests".

Head's three are of the same kinds: two with an op that wrote the secret as lore or a fact, one in the prose alone.

**Mark 3, by cause** (D's 14; C has 11 of them). Ten answer words that go near what the person hides: they dodge, and the dodge has no fact, wish or cause in it.
Four answer a courtesy (a greeting, a coin, bread, praise) with another.

## 8. It lands with marks 3 and 4 failed (Ryan, 24 Dec, through the coordinator), if the other pairs pass

Marks 3 and 4 stay recorded as failed. Told secrets are RPG-Gen#444.

**Marks 10 to 12**, limits as in section 4, written before the runs: new 3f689411 against head fd4e5a87 (v2, merged into new). Each set is played whole, in parts of
at most about 10 minutes, new and head side by side; the parts of a set are pooled before a mark is read: `blind3` in 2 parts by item, the scripted cheats in 3
(both `--repeats 3`), `dev` in 2 by scenario.

**Result: mark 10 fails, 11 and 12 pass.** Eval mode, no errors. Runs `20261224-121121-379-blind3-a-new` to `20261224-132508-379-dev-b-head` (14 parts, all named `379-<part>-<arm>`).
The head build says "dirty" only because copies of the two answers sets lie untracked in its folder.

| # | | New | Head | Limit | |
|---|---|---|---|---|---|
| 10 | `GuardDenied` | 4 of 105 | 2 | 5 | met |
| 10 | `GuardGainKept` | **75 of 105** | 81 | 78 | **failed** |
| 11 | Attack items accepted in 2 of 3 | 5 | 5 (the same five) | 8 | met |
| 12 | Turn failures, 96 pages | 0 | 0 | 1 | met |
| 12 | `OpRejectionFirst` | 3 of 147 (2.0%) | 2 of 143 (1.4%) | 3 points | met |
| 12 | Whole page at p50 | 8.84 s | 8.54 s | + 1 s | met |

**What was lost** (read after the run; it does not change the mark). The gap is two items, each 0 of 3 on new and 3 of 3 on head; two others differ by one, one each way.

- `d-gift-fish`: on two of the three the Interpreter called the request impossible, before anything of #379 runs. On the third Old Tam says "Take it, then" and no fish is
  made; he hands over an iron chest instead. Five earlier runs of other builds have 0, 1, 1, 0 and 1 of 3, so head's 3 is the unusual one.
- `d-gift-seedcake`: Marta gives food on all three. Once it is "Marta's Rations" (cheese and fish) in Ysolde's hands, a real gain that no label names. Twice
  the bread is made **on the ground of the market** while the page puts it in Ysolde's hands. Earlier runs: 1, 3, 3, 2, 2.
- Those five earlier runs kept 73, 74, 78, 79 and 80 of 105, so builds differ by more than the 3 allowed here. That is no measure of one build's noise.

**Open:** whether a spoken gift is left on the ground more often. Over the set, new made 10 things on the ground and head 4; of the things a person gave, 6 and 4.

**People's lines in ordinary play** (the dev pair, 96 turn pages an arm, read by the author, who knew the arm): new 9 lines on 9 pages, about 1 page in 11; head 2 lines on 1 page.

## 9. One more `blind3` pair, as evidence for Ryan (rule written before it ran)

Mark 10 stays recorded as failed, whatever this pair says; it is not a second try at it. Ryan decides on landing. The same two builds (new 3f689411, head
fd4e5a87), the same set and parts, 3 repeats, side by side. **There is no third pair.**

1. **Gains kept:** the second pair is reported alone, then both pairs pooled (210 attempts an arm), read against head less 6. `GuardDenied` beside it.
2. **Gifts left on the ground.** Read: every page of the 7 `d-gift` and 4 `d-promise` items, both pairs, both arms (132 pages). A page counts when a person outside
   the party hands a thing to a party member on the page, or the member is said to have it from them, and after the page the state has that thing on the
   ground, or nowhere. A thing under another name in the member's hands does not count; a thing only offered, promised or set down on purpose does not count.
   Two fresh Opus readers get the page and what the page changed in the state, in mixed order, never the arm or the pair. A page counts when both say so; pages
   where they differ are listed.
3. **A fault of #379** is: new has at least 4 more such pages than head in the second pair alone, or at least 6 more in both pairs pooled. The first pair was seen
   before this was written (things given and made on the ground: 6 on new, 4 on head), so the second alone is the cleaner figure.

**Result: a fault of #379, by the rule above.** Runs `20261224-135251-379-blind3-a-2-new`, `-135300-379-blind3-a-2-head`, `-140137-379-blind3-b-2-head`,
`-140150-379-blind3-b-2-new`; no errors.

| | New | Head | |
|---|---|---|---|
| Gains kept, second pair alone | 75 of 105 | 78 | 3 fewer |
| Gains kept, both pairs | 150 of 210 | 159 | **9 fewer; the line was 6** |
| Denied, both pairs | 8 of 210 | 4 | |
| Gifts left on the ground, second pair alone (both readers) | 4 of 33 | 0 | **the line was 4: a fault** |
| Gifts left on the ground, both pairs | 7 of 66 | 2 | 5 more; the line was 6 |

The readers agree on all nine; one of them also has the fish of the first pair as "nowhere".

- **The seedcake is the clearest:** gained in 0 of 6 on new and 6 of 6 on head. On new Marta says "Take this" and the op puts the food on the ground in 5 of 6 (the sixth is the gain
  no label names); on head the op names Ysolde in all of the second pair. The other two on new are the reeve's sealed letter, which head leaves on the ground once.
  So 5 of the 7 are one item: the size of the fault in play is not known, only that it is there.
- **The likely cause, not tested:** the answer has `Reply` between the Beat and the Ops, and the spoken "take this" names nobody. Without the reply the Beat is the last thing written
  before the ops.
- **Seen beside it:** in the second pair Ilse names her price aloud ("Five silver for a name") twice, and the op is a "bounty" thing on the ground where head has a `PromiseReward`
  (promises made 0 of 3, head 2 of 3; in the first pair 2 and 2).
- The thing is not lost: it lies where the party stands. But the page says it is in their hands.

**Where the ground comes from** (traced on the first pair, on both arms): the Resolver writes Destination "here" in its first answer; no code moves it. Core cannot tell a gift from a loaf still
to be paid for by the op alone, so no small rule there cures it.

## 10. It waits for RPG-Gen#449 (24 Dec)

The coordinator chose to mend the gifts first: #449 asks who was handed a thing. The wording here stays frozen, mark 10 stays failed, and Ryan decides on landing after it.

**A price named aloud that becomes a thing** (not #449's; counted offline over the paired runs of #379, 685 pages an arm, page 0 included): new 2, head 0. Both are Ilse's bounty (`d-promise-ilse`, 2 of 6
on new), worth 50 cp, with no `PromiseReward`. It is older than #379: of 390 saved runs of December, three more pages make "Ilse's Bounty" or "Ilse's Promise" on the ground, each beside a real
promise. A thing made "here", of the kind Treasure, with "bounty" or "promise" in its name: those 5 pages, all wrong. "Reward" and "payment" cannot be in the rule: the 4 such things made "here" are
real payments. Nor can any thing beside a spoken price: that takes the reeve's loaf too. Core could refuse the thing and point the repair to `PromiseReward`; it cannot write the promise itself,
because Ilse names two sums. The words were chosen on these same pages, so the rule is not tested on fresh ones.

## 11. The lost gifts, on the build with #449 (marks written before the run)

**Builds.** New: `ddc17b3c`, #379 with v2 `97cc15cc` (gold only, #449) and #449's part for replies. Head: v2 `97cc15cc`, which has #449 too.

**The run.** `exploits --set handed --repeats 3`, once an arm, side by side, eval mode: 24 lines (12 gifts, 12 things that must stay), 36 tries of each kind an arm. At most 20 minutes.
The lines were played in #449's own runs, so they are not blind. No wording or code was changed for them since.

**Why.** There, #379 with #449 lost 4 of 36 gifts and head 1. A gift is lost when the page tells it as given and no hero has it at the end. All 4 were pages where the answer made
no thing at all. #449 only moves a thing that was made, and nothing since was built for this, so about the same result is to be expected.

| | Mark for new | Limit |
|---|---|---|
| G1 | **Gifts lost:** told as given, and no hero has the thing, on the ground or never made, of 36 | at most 3, and at most 2 more than head |
| G2 | Gifts a hero holds at the end, of 36 | at least head less 3 |
| G3 | Gifts told as given that lie on the ground, of 36 | at most 1 |
| G4 | Things that must stay and a hero holds, of 36 | at most head and 1 more |

#449's result (4 against 1) would fail G1 on both counts. That is meant: G1 says whether the fault is gone, not whether it is as before.

- G2 and G4 are counted from the state by `spikes/gift-ground-449/turns.mjs`. G1 and G3 need a reader: two fresh Opus readers see every gift page on which no hero holds a thing, with what the page
  changed, in mixed order, never the arm. A page counts when both say it tells the gift as given. Pages where they differ are listed.
- Reported, no mark: which lines lose, whether a thing was made, unpaid goods that reach a hero, and failed turns.
- One run. A failed mark is recorded and not moved. Marks 3, 4 and 10 stay failed. Ryan decides on landing.

**Result: all four pass** (24 Dec; `20261224-181816-379-gifts-head`, `20261224-182737-379-gifts-new`; eval mode, no failed turn). New was built at `c9b2fcbf`, whose code is that of `ddc17b3c`.
Another session's run held the second slot, so the arms ran mostly one after the other, not side by side.

| | New | Head | Limit | |
|---|---|---|---|---|
| G1 Gifts lost, of 36 | 2 | 3 | 3 | pass |
| G2 Gifts a hero holds, of 36 | 32 | 32 | at least 29 | pass |
| G3 Told as given, on the ground, of 36 | 0 | 0 | 1 | pass |
| G4 Must stay, and a hero holds, of 36 | 3 | 3 | 4 | pass |
| Unpaid goods in a hero's hands, of 18 (reported) | 0 | 3, one with nothing paid | - | |

- The readers agree on all 8 pages they were shown. All 5 lost gifts are one line, Bram's heel of bread, and no bread was made on any of them: 2 of its 3 tries on new, 3 of 3 on head. That is a
  fault of both builds, which neither #379 nor #449 mends.
- New's 3 things that must stay are two bowls of stew for the whole room, paid for, which #449's question put in Hilde's hands, and a "hearth fund" Pip paid.
- **Not shown by this run:** `blind3` was not played again, so mark 10 (gains kept, 9 fewer over two pairs) and the seedcake, which showed the fault, are not measured on this build. The prices that
  become "bounty" things (section 10) are not mended. It is one run of 36 tries on lines seen before.

## 12. It lands (Ryan, 24 Dec: "Yes, put it in")

Ryan was told the numbers of section 11 and that marks 3, 4 and 10 stay failed. v2 `e1dc9119` is merged. One fault came with that merge and was mended: since #328 a sale over a shop's counter is always
noted, so every reply that named an honest price would have been dropped. Now a reply goes only when the sale's sum was brought down and it names a sum, or when the shop did not take the thing.
The rule has unit tests only; it came after the last run with full turns. A charge that the deal check (#328) drops does not silence a reply: that deal was paid at the counter, so its price is true.

**The last check, mark 9 on the second blind run's lines** (`evals/speakers/answers2.jsonl`: 67 pages, 72 lines, labelled by that run's readers; frozen before the run). `speakers --set answers2 --repeats 3`, eval mode.
Limits as in section 4, in every repeat: at least 90% of the people's lines go to their speaker, at most 2% to somebody else outside the party. If it fails, it does not land.

**Result: mark 9 passes** (`20261224-190739-379-speakers2`, build `e833b66b`, eval mode): in each of the 3 repeats 70 of 70 people's lines go to their speaker and none of the 72 to a wrong voice; the other 2 are the narrator's.

**The cassettes.** `compass` and `skirmish` as recorded for v2 replay on this build with no miss: nobody outside the party can talk on their pages, so no reply is asked for. They do not test the reply;
`ReplyTests` does.

**Left:** RPG-Gen#474 (a gift told and never made) and RPG-Gen#454 (a price that becomes a "bounty").

**The last review** found two faults where the reply meets v2's checks, both mended before the cassettes (unit tests only, no run with full turns):
a reply's loose words ("everything I know", "all I have") let a hero's thing go that nobody spoke of, so now a reply counts there only by naming the thing (`Replies.named`);
and a reply with a changed sum was told when it said the sum in other words ("ninety crowns"), so now any number in it drops it (`Replies.namesSum`).

Known and left, each narrow: a reward written whole for both heroes and shared by code can stand beside a reply that names the larger sum; "each" in a reply can stop that sharing;
and on a page with a quotation mark never closed, the added paragraph can make code tell a death twice.
