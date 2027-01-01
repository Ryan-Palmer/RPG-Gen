# A writing that a hero reads says something (31 December 2026)

From evening 8, fault 3: a hero broke the seal of a scroll and read it. The page told of a light in the floor, the DM said "you do not know the contents yet", and reading it word for word asked for a Religion roll, which was lost.

## 1. Why

- **Nobody was asked what it says.** The Resolver read "reads the contents, no roll", wrote a line of lore about the light, and no word about the scroll. The Narrator tells what the Resolver gives.
- **The log had no text.** The thing's look was "a heavy scroll sealed with dark red wax", and nothing else.
- **No clue was held back.** No rule stopped one; none of the page's events gives one either.
- **The DM is not sent the facts of the log.** So a text kept there would not have reached them.

## 2. How often

Our own eval runs, no model (`spikes/paper-read/saved.fsx`; blind sets and the mechanics sheet not opened): some 85,700 turns. A first count by words, which I read page by page, found **about 50 different pages where a hero reads a paper: under one turn in a thousand**. The player-bots seldom read. But of those about 50, some 22 told nothing: nearly all after a lost roll, on paper that the story had called wet or torn. On those the page did say that the ink had run. Plain paper that says nothing was seen twice or three times, and in evening 8.

So it is rare by the page and frequent by the reading.

## 3. What code does now

`Core/Writings.fs`, `WritingStep`, `WritingPrompts`:

1. The player's words, or the act, have a hero read a letter, a note, a book and so on. Not a map, a face, a spell, nor one whom they ask to read.
2. **Plain writing needs no roll.** A script or cipher that they do not know, and paper that is soaked, torn or smudged, may keep it: by the player's words, the thing's look, or the last two pages.
3. The first time it is read, one short call asks what it says, before the page is written. It is sent what the players have read, the jobs, and the clues on offer here; never a truth of the notebook.
4. The answer is a fact of the log (`what-it-says-<thing>`), told to both writers. Read again, it says the same, with no call.
5. A lost roll: both writers are told why it cannot be read, and that it is still there.
6. The DM's request has "WHAT THE PARTY HAS READ".

Not in a fight. A page on which nobody reads is asked for as before, so no cassette changes.

## 4. Two runs

Twelve made-up writings, twice each, in two of our evening stories, whole turns with the model, then the DM asked a page later. Marks written before (`spikes/paper-read/marks.md`); pages in `run1.txt` and `run2.txt`. Read by one reader, who wrote the step.

| | Mark | Run 1 | Run 2 (new writings, wording changed once) |
|---|---|---|---|
| Plain: no roll, in the log | 18 | 18 | 18 |
| The page tells something definite | 16 | **15** | 17 |
| The DM says it a page later | 16 | not printed (script's fault) | 17 |
| Not made out: the page says why | all | 2 of 2 | 4 of 4 |
| A hidden truth stated | 0 | 0 | 0 (one near: "the anchor-stone must be held", whose stone an earlier page had told of) |
| Against the story so far | at most 1 | 0 | 1 in doubt (a sale of true saffron) |

The one miss in run 2 is the evening's own scroll: once the answer described the scroll and not its words, and the DM then said that they had read only a part.

## 5. What this does not do

- No arm without the change was run on these lines; the count in section 2 and evening 8 stand for it.
- A book says one thing: "reads on" gives the same again.
- What somebody else reads aloud at the heroes' wish is told as before, and not kept.
- What it says may be small, or repeat what the party knows.
- A known writing that a failed *look* spoils (#499) is mended only for reading: a text once read needs no roll and stays in the log.

## 6. Fault 6: the DM forgot who cut the rope

Asked after page 34. **The DM had it before them.** The story's summary in the request, written on page 31, holds both "a woman confessed her people sliced the rope" and "the severed ropes were cut to facilitate smuggling". The answer was wrong all the same. Two causes told for one deed may be why; that is a guess. There is nothing to store that is not stored, and more words in this prompt were tried before without gain (`ask-knows.md` section 1). Not mended.
