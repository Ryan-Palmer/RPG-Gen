# Another tune, and votes (#320)

Status, 23 December 2026: slice 1 is built. Slice 2 (sections 3 to 7) is a design only: nothing is built or measured.

## 1. Slice 1: the button and the votes

**The button** is under the Music setting: "Play another tune". It is hidden while no music plays. In a mood with one clip it is off and says "Only one tune for this mood".

**A press** fades to another clip of the same mood in 0.4 seconds. The mood's clips are decoded already, so nothing is fetched.

| What happens | Vote |
|---|---|
| The reader asks for another tune | One against the clip heard. In a crossfade that is the louder one. A clip that has not faded in yet gets no vote |
| A clip plays to its end | A quarter of a vote for it |
| The mood changes, or music is turned off | None |

**Liking** is the share of a clip's votes that are for it, starting from a half: (1 + e) / (2 + e + refreshed), where e is ended/4 and at most 2. The limit keeps a refresh felt after many plays, some of them to an empty room: it takes a clip at the limit from 0.75 to 0.60. With no votes it is 0.50, after one refresh 0.33, after four 0.17. It never reaches 0, so votes alone never silence or delete a clip.

**The next clip** is drawn at random by liking. The liking is squared, so that a few votes are felt. A clip never follows itself, and the others count for less, down to half, until the mood's other clips have played. The page keeps this order for one visit; it is not stored. A mood with two clips therefore always plays them in turn, whatever the votes.

**The record** is `music/<mood>-<take>.json` beside the sound: mood, words, seed, times ended, times refreshed. It is the reader's own data and is not committed. The name does not depend on the sound's file type, so votes survive a change to FLAC. `music draw` writes a fresh one with each clip it makes, over an old one of the same name; a clip with none gets one at its first vote, with today's words. The 33 clips in the library have theirs from the workflow inside each MP3, because nine of them are ACE-Step 1.5 XL's, with other words.

`Engine/Music.fs` has the record and the liking, `POST /api/music/<file>/ended` and `/refreshed` count a vote, and `web/src/music.ts` draws the next clip.

## 2. Not in slice 1

- **Undo:** a press by mistake is a vote. One vote moves the liking little.
- **A clip skipped after a second** counts the same as one heard for a minute.

## 3. Slice 2: a new clip in the background

A press also asks for one new clip of that mood. At most one clip is wanted at a time; more presses do not add to it. The server makes it when all of these are true:

1. No page is being written in any story, no other call to Gemma runs (Ask the DM, the quest brief, suggestions), and the last page is finished: picture, chronicle and plot step.
2. The storyteller is silent and parked. A park that fails stops here; a picture goes on without it (`Voice.quietWhile`), and a clip must not.
3. ComfyUI has been freed after the picture.
4. The card has room, read after the park: memory in use + what a clip needs is at most 30,500 MiB.

It takes the GPU lane first and then the picture lock, in the order pictures do, so no voice or picture can start beside it. `Music.make` already reads the memory twice a second and drops the clip over the limit. **A turn sent meanwhile stops the clip at once.** The page starts when ComfyUI has stopped. That is new code: today a cancel asks ComfyUI to stop and does not wait, and a cancel while the clip is being queued does not reach it. The clip stays wanted for the next quiet time. Afterwards ComfyUI is freed.

The new clip starts with no votes and joins the mood at the next draw.

**The page must change too.** It decodes every clip of a mood, some 20 MB each. Seven Calm clips are 140 MB now. A growing library needs the page to decode only the clip playing and the next one.

## 4. What to measure first

Expected from old figures: 20.6 GB idle (Gemma and the desktop, voice parked, S4) + 8.0 GB for a clip (`music.md` section 4) = 28.6 GB. With the voice not parked it would be about 33.9 GB, so the parking is not optional.

| # | Measure | Mark |
|---|---|---|
| 1 | Memory in play at rest: Gemma in play mode, voice parked, ComfyUI freed after a picture. Five pages | Gives the start rule |
| 2 | Highest memory while a clip is made from there, ten readings a second (two a second can miss the peak at the decode). Ten clips | No reading over 30,000 MiB, which leaves 500 to spare |
| 3 | A turn sent while a clip loads, samples and decodes, three times each: seconds until ComfyUI stops, and until its memory is back | The page is delayed by at most 1 second; no reading over 30,500 MiB |
| 4 | The first picture after a clip, against the same picture without one. Three each | At most 1 second slower |

If 1 or 2 fails, slice 2 is not built this way. If only 3 fails, a clip is made only after a long quiet time, measured again.

**It depends on #47.** If the lossless sound wins Ryan's test, `music listen` allows 11.5 GB for a clip. That is an estimate, not a measurement. 20.6 + 11.5 = 32.1 GB would be over the ceiling. The decode would then run on the CPU, as it did for the test's clips, and measures 2 and 3 must be taken with it. So these runs wait for that decision.

**If it fails:** `RPGGen.Eval music draw` makes the clips when nobody plays. The counts of refreshes show which moods need more. It has none of the risks above, but the reader waits for the next batch.

## 5. How the words vary

Today each mood has one line of words, and only the seed differs. In slice 2 a mood keeps its feeling words and its tempo range, and code picks the rest from short lists for that mood:

| Part | Example for Calm |
|---|---|
| Feeling (fixed) | calm, warm, peaceful |
| Lead, one of about five | wooden flute, soft lute, recorder, fiddle, harp |
| Under it, one of about five | gentle harp, hurdy-gurdy drone, soft strings, plucked cittern, low whistle |
| Tempo, one of three | 60, 70, 80 bpm |

That is about 60 to 75 mixes for each mood. Code takes a mix that no record of the mood has yet; lead and under never name the same instrument. The words go in the record when the clip is made.

**The measure:** does Ryan hear more variety, and is the mood still right? Two moods, three clips with today's words and three with varied words, blind. For each set of three: "How different are these?" (0 to 3), and for each clip: "Does it fit the mood?" (yes or no). Varied words win if they are at least one mark higher in both moods and no more than one of the six varied clips fails its mood. If they lose, the words stay as they are and slice 2 only adds seeds.

Weighing instruments by the votes of the clips that have them is left out: there are too few votes to learn from.

## 6. A rejected clip is never made again

- A clip is known by its words and its seed. The seed comes from the mood and the take number.
- A new clip gets the next number after the highest the mood has, counting records as well as sounds and the takes in `Music.rejected`.
- When Ryan turns a clip down for good, only the sound is deleted. Its record stays, so its number is never used again.
- A clip that was stopped half way leaves no record. Nobody heard it, so its number is used again.
- The seven takes in `Music.rejected` get records too. Then the list in the code can go, and `music draw` skips a take that has a record and no sound.

## 7. GPU plan (needs the coordinator's yes)

| Run | Services | Time |
|---|---|---|
| A. Measures 1 to 4 | Gemma in play mode, ComfyUI, voice. A script in `spikes/` that calls `Music.make`, the voice's park and the server | About 25 minutes |
| B. Clips for the listening test: 12 of 60 seconds | The same, or `music draw` rules | About 3 minutes |

A stops at the first reading over 30,500 MiB. B runs only if A passes. The times are estimates from the clips made on 22 December (7 to 11 seconds each, 30 with the model load).
