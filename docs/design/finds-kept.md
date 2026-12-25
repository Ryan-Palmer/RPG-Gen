# What a won look finds, kept as a fact (#499)

25 December, before anything is built. No model was run. `spikes/finds-499/left.fsx` and `undone.fsx` make the lists; one reader (the author) sorted them by hand, so the shares are rough.

**Result: no rule is proposed, and 0 GPU minutes are asked for.** The finds that pages take back were already in the state, and both writers had them in front of them. Storing more would not have saved them.

## 1. How often does a won look leave its find?

9,791 saved pages outside fights since 22 December: a look was won on 2,535 (766 different lines) and lost on 2,466 (800 different lines).

6% of the won pages leave nothing at all. The other 94% is **not** the answer: it counts any tag, thing or person, and a page whose looks all failed leaves something 72% of the time too. So 40 won pages were drawn from the 766 and read:

| The find | Pages |
|---|---|
| none: a passing moment, a foe about to strike | 8 |
| kept in words (fact, lore, a thing, a person, a place) | 26 |
| kept only as a tag on the place | 3 |
| kept nowhere | 3 |

**So 29 of 32 finds are kept (about nine in ten).**

## 2. What is lost when it is not?

55 of the 766 lines leave nothing. Of 40 of those read, about 34 hold no lasting find (a wound tended, a watch kept). The other 6 are mostly how a person was read: he does not cheat on the price, she fears being found, the guard
watches the water. The 3 lost ones in section 1 are two of the same kind and a pale shape in the water. Things and places are hardly ever lost.

## 3. Would a fact have stopped a later page from taking it back?

#500's two blind readers both marked 11 pages, 8 different cases, as undoing a find.

| Case | What was found | In the state before the page as | The look at it |
|---|---|---|---|
| foe-23, 18 | the dark smear | fact | failed |
| foe-22, 9 | the shipping manifest | lore | failed |
| bell-long, 18 | the ledger with the bell locks | fact and lore | failed |
| foe-24, 12 | what the ledger says | thing and lore | failed |
| foe-08, 17 | the flag with the Doge's crest | thing | failed |
| compass-long, 7 | the shape in the trees | fact | failed |
| foe-25, 12 | the white sand | fact | won; the tide takes it, and the state says the tide comes in fast |
| greyhollow-descent/3, 10 | the pale hand | **not there** | won, another failed |

- **7 of 8 were stored.** The state texts of today's build were made again for the 8 pages: the Resolver's holds every stored line, the Narrator's all but one of 66.
- **6 of 8 are a failed look at the very thing that was stored.** The roll says "found nothing", and the writers make that true by spoiling the thing: the ink has run, the ledger is gone.
- The one that was not stored is kept by today's v2 (#393 shows both writers the last page), in one play.

**The limit:** these 8 come from pages drawn because a look failed. They show that a stored fact does not stop a failed look from undoing it. They do not show how often a later won look, or one with no roll, disagrees.

## 4. How often is a failed look a look at something known?

Of 40 lost looks drawn from the 800 lines, **15 were at something the state already held** (the thudding crate, the hum, the device). The others watched a person or listened for something new. Few of them go wrong: on v2's pages both readers
saw a find undone on 4 of the 39 pages of the big gate, and on 2 of the 23 of the small one.

## 5. What was thought of instead, and why it is not proposed

- **More words in the note:** tried twice in #500, and no more tries are wanted.
- **#394's facts store:** it is the store that is used today. Its question for facts that end was not built. Nothing is missing in it for this.
- **A closed question after the beat ("does this take back a stored line?") and one repair:** the beat itself plainly spoils the find on 5 of the 11 pages. On two it is the tide, and on four only the Narrator's page does it, after the
  question. So it could mend about half of a fault seen on about one failed look in ten, for a wait on each of those pages. Too little.
- **No new roll for a thing already known:** this is #403's question. It is open only when code knows whether something more is hidden there, which is #501.

**So #499 waits for #501.** If places come to hold their things with what can be learned from them, a second look can be told what is known without a roll. If #501 is dropped, #499 should be closed as measured.

## 6. "Was it at a thing already known here?": read by hand first (25 December, no GPU)

The idea (`travellers-tell.md`, section 6): after a failed look, one closed question. If it was at a known thing, the writers get no FAILED line, only the stored line: "they see what they saw, nothing new". The dice still show the lost roll. Scripts, brief, readers' sheets: `spikes/known-look-499/`.

**Result: I advise against building it.** It would clearly mend 2 of the 8 cases and perhaps a third, and 3 to 5 of the 14 finds taken back in a new sample. About nine failed looks in ten are at something new, so even a small share of wrong picks spoils as many pages as the right ones mend. How often it would pick wrongly is **not measured**.

### The 8 cases (my own reading, not blind; only foe-22 also went to the blind readers, who say the same)

| Case | The failed look | Mended? |
|---|---|---|
| foe-23, 18 | where does the smear come from | **yes** |
| bell-long, 18 | scrambles to the ledger and searches the muck for it | **in part:** the sketches would stay, but it is also a try to get there, which was lost |
| foe-08, 17 | examines the flag | **yes** |
| foe-22, 9 | **grabs** at the manifest in the water | no: "they see what they saw" would hide a lost grab, and losing the paper is a fair price |
| foe-24, 12 | reads the ledger | **no, it would do harm.** The stored line ("heavy payments to a contact") was never told on a page. Handing it over after a lost roll gives a new clue, against #382. The page before had already called the ink smeared |
| compass-long, 7 | listens for movement in the trees | no: at something new |
| foe-25, 12 | watches the cliff on the way down | no: not at the sand, which the tide took |
| greyhollow-descent/3, 10 | watches for hidden threats | no: at something new, and the hand was not stored |

So a stored line may be used only if a page has told it. Code does not know that today.

### How often, in saved play

Since 22 December 984 different looks were lost outside fights. 160 were drawn by hash, 80 of them from runs since both writers read the last page (#393). Two blind readers each.

| Of 160 lost looks | Both readers |
|---|---|
| At a known thing | 15 (9%); 19 by either |
| ... and "they see what they saw" is a fair answer | 13 |
| The page takes back something known | 14 (9%); 16 by either |
| **... at a known thing, and the fair answer would mend it** | **3** |

- **The fault is mostly somewhere else.** Of the 14: tracks and traces vanish (7), a sound, a light or a moving shape stops (3), a grab loses the thing (3), a thing drops out of sight (1). I went through every act on those 14 pages, not only the drawn look: three are lost grabs, one is an act that code had refused, and in three the thing stood only on the last page and never in the state.
- **My brief was strict:** a look for the *source* of a known sound or light counts as new. Read loosely, two more would be mended (a clanking, a blue light): **5 of 14 at best for this shape.** If the last page's things could be offered as well, two more (both are tracks): 7 of 14. They are free text there, so they cannot be listed as they stand.
- **This replaces two older counts.** "6 of the 8" and "15 of 40" (sections 3 and 4) asked whether the look was at the thing. This one asks whether "they see what they saw" would be a true and harmless answer. The looser share was not counted again on the 160.
- **What that is worth:** about one page in four has a lost look, so 3 to 5 in 160 is one page mended in 130 to 210 (7 would be one in 90).
- **Since #393** the fault stands on 5 of 80, before it on 9 of 80. That is the right way, and too few to show it.

### How often would a wrong YES hide a real failure?

Both readers call 141 of the 160 looks new. On each of those a wrong YES tells of an old thing where the heroes had, say, listened for danger, and the lost look is hidden. This table is arithmetic, not a measurement: the last rate is borrowed from #498's question.

| Wrong YES on looks at something new | Wrong pages in 160 | Right ones, if every known look is found |
|---|---|---|
| 2% | 3 | 13 |
| 5% | 7 | 13 |
| 11%, as #498's question did on plain pages (3 of 28) | 15 | 13 |

And of the 13 right ones only 3 were pages that had gone wrong.

**Code's own target does not help either.** The check already names a thing on 5 of the 160, and 4 of those are at a known thing. None of the 14 is among them. In the 8 cases it names two: the flag, and the ledger that would give the clue away.

### If it is tried all the same: shape and marks

**Shape.** Only on a lost look outside a fight. One lettered question: things here and carried, facts and lore, only those that a page has told, or NONE; both orders, NONE unless it is unlikely in each. If a thing is named, that look loses its FAILED and FOUND NOTHING lines in both requests; the stored line stands there instead. A grab stays a failure.

**Step 1, the question alone, about 1 GPU minute.** The 160 are for tuning. New looks, labelled by two readers before the run: about 260 have to be read to find 24 at a known thing.

| | Mark | Needed |
|---|---|---|
| 1 | Names the right thing on a look at a known thing | 17 of 24 |
| 2 | **Harm:** names a thing on a lost look at something new | at most 2 of 100 |
| 3 | **Harm:** names a thing on a grab or another try | at most 1 of 12 |
| 4 | **Harm:** hands over a line that no page has told | 0 |

**Step 2, the pages, only if all four hold, about 21 GPU minutes.** The 24 looks, head and new, two plays each: 96 pages at 13 s.

| | Mark | Needed |
|---|---|---|
| 5 | The page takes the known thing back, of 48. Head is read first: with fewer than 9 there is nothing to mend, and it stops | at most 2 |
| 6 | It gives a new clue after the lost look (#382), of 48 | 0 |
| 7 | The lost look reads as a won one, of 48 | at most 1 |

Mark 5 may well stop it: since #393 only 2 of the 10 known looks were taken back, so head would stand near 10.

**Limits.** The readers are models and saw the answering page in the same block. 160 looks give 14 faults, so the shares are rough.
