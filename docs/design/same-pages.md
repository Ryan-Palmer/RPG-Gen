# Why every page sounds the same (#381, with #387, #388 and #393)

23 December 2026. The cause, a proposal and its marks, all written before any run. Counts are over the 65 stories of #358 (1,091 turn
pages), by `spikes/same-images-381/trace.fsx` and `shape.fsx`. No model was used.

## 1. In short

- **The words are the model's own voice, not an echo.** Any descriptive prose this model writes has "heavy" about once in 100
  words, whichever step asks for it. The words we wrote ourselves have it a fifth as often, and "rhythmic" never.
- **Nothing builds up.** "Heavy" is on 95% of opening pages, 94% of pages 1 to 3 and 92% of pages after 25. So the feedback of
  recent pages is not the cause, and changing what is fed back cannot be the cure.
- **We ask for about 80 words of it on every page.** The Narrator is told to "add sight, sound, smell and feeling" and to write 90 to
  160 words. The beat has 63 words, the page 144, and the difference is the same whether nothing happened or four things did.
- **So #381, #387 and #388 are mostly one fault:** a fixed amount of scenery on top of each beat, in the only voice the model has.
- **Proposal:** two changes of wording at the source, and the length set by code (section 4).

## 2. The counts

**The same density in every step's prose** (uses in 1,000 words):

| Text | Words each | heavy | rhythm | weather, air, smell |
|---|---|---|---|---|
| Players' lines | 19 | 1.5 | 1.2 | 3.8 |
| The worlds we wrote | 91 | 2.0 | 0.0 | 11.6 |
| Plan (the notebook) | 238 | 5.2 | 4.6 | 12.6 |
| Summary, one plain sentence | 18 | 2.7 | 3.0 | 14.3 |
| Shot, one line for the picture | 29 | 1.5 | 0.2 | 17.7 |
| **Beat** | 63 | **9.5** | **6.3** | **30.7** |
| **Opening page** | 151 | **10.1** | **4.9** | **31.2** |
| **Turn page** | 144 | **10.9** | **5.9** | **31.4** |
| **Round page in a fight** (no plan is shown) | 150 | **11.2** | **3.5** | **35.8** |

The same model writes "heavy" a quarter as often when it is asked for one plain sentence of what happened. The way of asking matters.

**What each source carries to the page.** "Nothing" means that the word is in no part of the Narrator's request.

| Word | On the page | If the beat has it | If only the state has it | If only the story so far has it | If nothing has it |
|---|---|---|---|---|---|
| heavy | 93% | 98% of 571 | 90% of 325 | 87% of 202 | **85% of 137** |
| rhythmic | 75% | 94% of 420 | 69% of 289 | 67% of 224 | **61% of 302** |
| shadow | 51% | 81% of 310 | 44% of 240 | 50% of 181 | 35% of 437 |
| thud, scrape | 61% | 94% of 409 | 54% of 331 | 53% of 267 | 30% of 275 |
| salt, brine | 53% | 91% of 182 | 67% of 440 | 60% of 156 | 22% of 395 |

("Only" means not in the beat; it may be in another source too.) These are counts of saved pages, so they show what goes together; the
run in section 5 changes one thing at a time.

- **"Heavy" and "rhythmic" need no source.** The beat adds 13 and 33 points to what the Narrator writes by itself.
- **"Salt", "thud" and "shadow" do come in from the beat and the state.** Salt is the coast's own word: it is on 57% of pages at first
  and falls as the party leaves the sea. That is setting, not the fault.
- **The beat is made the same way.** It has "heavy" on 42% of pages when neither the state nor the DM note has it, 51% when only the
  state does and 61% when the note does. For "rhythmic": 24%, 43% and 54%. So #358's 76% in the plan is a real but smaller source.
- **The worn-phrase note does not stir the words up.** Pages whose note holds "rhythmic" have it less (53% against 61% with nothing).
  Much of the note is wasted on names ("beside her bram").

**Endings (#387).** 56% of pages end dark. If the beat ends dark the page does 66% of the time, and if it does not, still 48%. 69% of last
sentences are the Narrator's own, with little of the beat in them. A pushed complication makes no difference (45% and 45%). So the line "end on a
moment that invites the next deed" does most of it, and the beat a part.

**Length (#388).** Pages with no event that moves the story on: 62 words of beat, 145 of page. With four or more: 64 and 145. Nine
pages in ten have between 135 and 154 words. Nothing tells the Narrator how much happened.

## 3. The measure

`RPGGen.Eval sameness <run>` ([evals.md](../evals.md), "Sameness"), committed before any change. Today, on the dev set: `HouseShare` 50 to 52%,
`HouseRate` 49 to 51 in 1,000 words, `DarkEndings` 49 to 63%, pages of 145 words when quiet and when busy, `BeatKept` 54 to 55%.

The ten house words are chosen from the run itself, so a new favourite counts against the change.

## 4. The proposal

1. **The Narrator** (one prompt, and one line that code writes):
   - follow the people (what they do, say, want and feel), with one detail of the place at most, in place of "add sight, sound, smell and
     feeling";
   - end when the beat is told, on what a person did, said or learned, in place of "invites the next deed";
   - a length from code: 50 to 80 words when nothing moved the story on, 80 to 110 for one such event, 110 to 150 for more.
     Openings and fights keep today's length.
2. **The Resolver's beat** (one line): who does what, who answers and how it turns out, with no scenery. Only if change 1 passes, and
   measured by itself.

No words are listed or forbidden, and no call is added. A shorter page is also sooner written and read aloud.

## 5. The runs and their marks

**Run 1, which cause carries it** (`spikes/same-images-381/narrate.fsx play tune`). 72 saved turns told again by the Narrator alone, with the same
beat and facts; one thing changes in each arm: head twice (noise), the sense line taken out, no worn note, a small slice, 50 to 80 words,
temperature 1.3, the new "people" line, and change 1 whole. No pass mark: it picks the wording. At most two more rounds of tuning.
About 650 short calls, 15 to 20 minutes.

**Run 2, the gate for change 1**, wording frozen, once: 120 other turns from 35 other stories, head twice and new. All must hold,
against the mean of the two heads:

| Mark | Passes when |
|---|---|
| G1 `HouseShare` | falls by a third or more |
| G2 `HouseRate` | falls by a fifth or more (so it is not only shorter) |
| G3 no new favourite | no word's `Share` is over 70% (heavy is about 90%) |
| G4 `DarkEndings` | falls by a third or more |
| G5 length | busy pages at least 30 words longer than quiet ones; 80% of pages within 10 words of what was asked |
| G6 the beat is told | `BeatKept` at most 6 points lower; game words on at most 5% of pages |
| G7 faithful | two blind Opus readers, 60 pairs (head or new, sides shuffled, beat and facts shown): pages that leave out something that matters, and pages that add an event, each at most 5 points more than head |
| G8 better | the same readers would rather read the new page in 55% or more of the pairs where they choose |
| G9 the place | asked of each page "could you picture the place?", the readers say yes for new at least as often as for head |

G9 was added on 23 December, before any run (the coordinator): Ryan wants rich worlds, so a page that is only shorter and plainer is no
win. Length is counted without the words in quotation marks, so a line that #379 has somebody say counts against neither change. Whichever of #379 and
this lands second runs its gate again on top of the first.

**Run 3, in play:** the dev set, 3 seeds, head and new. G1 to G6 hold on it, no turn fails, and first op rejections stay within
the spread of the saved dev runs. `LengthOk` (90 to 160 words) cannot be read for the new build: its mark becomes "within 10 words of
what was asked, 80%".

**Change 2** has its own run 3, and the `resolver-labelled` sets against head. With both changes, #381's own mark applies: `HouseShare`
falls by half. If change 1 fails its gate, this note says so and nothing is built.

## 6. Beside #379 (people answer in words)

#379 changes none of the prompt lines above. It adds the spoken words to the end of the beat, and a note after "Tell it." that ends "The page is
no longer for it." Whoever lands second drops that sentence, so the length line rules. Change 2 keeps the words "the Beat", which #379's
Resolver note refers to. #379's own length mark counts all words, and it reports the words outside quotation marks beside it.

## 7. The last page's words (#393)

Written 23 December, before any run. #393 asks to show the storyteller the last page, because details drift. That could make the voice copy itself, so
it is one question with #381 and is measured in the same runs. The rows are the 28 of #368 (`long-story-reading.md`) where the last page held the
answer. I sorted them by hand, one reader.

**What the 28 rows say**

| Where the wrong statement starts | Rows | The last page's *beat* already held the answer |
|---|---|---|
| Resolver's beat | 15 | 10 |
| Storyteller's own words | 8 | 6 |
| Player's words, told as true | 4 | 2 |
| Code's refusal | 1 | 1 |
| **All** | **28** | **19** |

- **Showing it to the storyteller alone can reach 8 of the 28 at the most.** 15 start in the Resolver, which does not see the last page either.
- **The last beat is enough for 19 of 28.** Both steps are shown one summary line of the last page, and the beat behind it is dropped: Bram is in the
  cave and Mira at the crate; the shield clattered to the floor; the Sentinels marched past.
- **Of the other nine**, three are the opening page, which has no beat (#386 now tells the Resolver the opening's event). One has a wrong beat and a right page.
  Five are details of the telling: a wooden bucket that turns iron, heavy boots that turn thin, oars and then an engine, a
  climb that turns into a descent, a fall that goes too far.
- **Scenery feeds the drift.** Three of those five are scenery that nobody recorded. Less of it (change 1) leaves less to contradict. This is a guess that the
  run can test.

**What it costs and what it may do to the voice** (1,035 pages; `last-page.fsx`):

| Text of the last page | Tokens | Phrases of four words that a page shares with it today |
|---|---|---|
| summary (shown today) | 28 | 0.0% |
| beat | 92 | 0.2% |
| last paragraph | 134 | 0.5% |
| whole page | 212 | 0.7% |

A page shares 2.6% with its own beat, which it is shown. So today there is almost no copying from the last page, and any rise will be easy to see.
The beat has the stock words as often as the page (section 2), so it is a risk too, but there is less of it, and change 2 makes it plain.

**Proposal: change 3.** In the Resolver's and the storyteller's request, the last page's beat stands after the story so far, as what happened just before this
page. Nothing new is written or stored. The paragraph and the whole page are tried beside it, and **the smallest text that passes is taken**.
"Only the facts that code can take" is what the state holds already. The drift is in what no op recorded, so code has nothing more to give.

**The runs**

- **Run 1b, tuning** (its own GPU request): the 28 rows' pages, 3 times each. The Resolver and then the storyteller write the page again. Arms: head twice,
  last beat, last paragraph, last page. The storyteller has the wording of run 1.
- **The gate pages:** fresh rows from the stories of #358 that #368 did not read. There are 52 such stories; both readers marked the same page for a
  contradiction 104 times. Two readers keep those that go against the last page, by #368's rule, before any run (no GPU). At least 20 are needed. If there are
  fewer, the gate is run with more repeats, and this note says so.
- **Run 2 gets one more arm** on its 120 pages: change 1 with the text chosen in run 1b.

Random pages cannot measure this: #368 found 28 such rows on 1,214 pages, about 3 in 120. The rows were chosen because they went wrong, so some
will come right by chance. That is why head plays them again, twice.

| Mark | Passes when |
|---|---|
| D1 fewer contradictions | on the fresh rows, two blind readers (last page and new page shown, the arm hidden) find at most half as many pages against the last page as with head |
| D2 none made | on the 120 random pages, at most 3 more pages against the last page than with head |
| D3 the voice | `HouseShare` and `HouseRate` at most 2.5 above change 1 alone, and G1 and G2 still hold |
| D4 no copying | phrases of four words shared with the last page: at most 2 points above head |
| D5 no loop | in play (run 3), `HouseShare` of pages 9 and later at most 5 points above pages 1 to 8. Only play can show this, because the words come round again |

If D1 passes and D3 or D4 fails, the next smaller text is tried. If the beat itself fails, #393 waits for change 2. Changes 1 and 3 land apart, so each can be taken back.

**Neighbours that change what the Narrator is sent:** #379 (spoken words), #385 and #386 (who cannot act; the opening's event), #392 (false claims) and #400 (round
pages). Changes 1 and 3 leave round pages alone, so #400 is untouched. #392 owns the four rows that begin with the player's words. Whoever lands
second runs its gate again.
