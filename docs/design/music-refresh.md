# Another tune, and votes (#320)

Status, 24 December 2026: slice 1 is in v2. Slice 2 is in v2 too, and its measures 1 to 4 pass (section 4). Its varied words lost Ryan's listening test and are gone: a new clip has its mood's own words and a new seed (section 5).

## 1. Slice 1: the button and the votes

**The button** is under the Music setting: "Play another tune". It is hidden while no music plays. In a mood with one clip it is off and says "Only one tune for this mood".

**A press** fades to another clip of the same mood in 0.4 seconds. The next clip is decoded already. Only a press while one clip fades into the next waits for a clip to be read (well under a second).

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

A press also asks for one new clip of that mood. At most one clip is wanted at a time: a press while it is made adds nothing, and one before that changes its mood. In a mood with one clip the button is off, so no press can ask for a second; `music draw` makes that one. The server makes it when all of these are true:

1. **No request that may use the GPU is under way** (`NewMusic.usesGpu`): every request that changes or asks something, and the quill's suggestions, but not those known to be code alone (votes, the character library, a trader's counter, the checks of words and forms). A turn's request lasts until its page is finished: picture, reading, chronicle and plot step. So nothing else needs a lock of its own.
2. **The storyteller is silent and parked.** A park that fails stops here; a picture goes on without it (`Voice.quietWhile`), and a clip must not.
3. **The card has room,** read after the park: memory in use + 9,000 MiB is at most 30,500 MiB (`Music.neededMiB`, `Gpu.targetMiB`).

**A request stops the clip at once.** It goes on when ComfyUI has let go of the clip (asked of its `/queue`), after six seconds at most. The clip keeps the voice's lane until its memory is back (30 seconds at most, then the log says so), so no voice or picture starts too early. The clip stays wanted and is begun again at the next quiet time, as is one that could not begin. One that began and failed is let go: the next press asks again.

`Music.make` reads the memory twice a second and drops the clip over the limit. The new clip starts with no votes. With `--comfy off` and in the fake engine no clip is made. The server frees ComfyUI when it starts, because one stopped during a clip leaves the model there. ComfyUI keeps a copy of each clip in its own output folder, as it does of each picture.

**The page** decodes only the clip playing and the next one (some 20 MB each), and asks for the list again before each draw, so the new clip joins at the next draw.

The model and the sampler are named in one place, `Music.graph`.

## 4. What to measure first

Expected from old figures: 20.6 GB idle (Gemma and the desktop, voice parked, S4) + 8.0 GB for a clip (`music.md` section 4) = 28.6 GB. With the voice not parked it would be about 33.9 GB, so the parking is not optional.

| # | Measure | Mark |
|---|---|---|
| 1 | Memory in play at rest: Gemma in play mode, voice parked, ComfyUI freed after a picture. Five pages | Gives the start rule |
| 2 | Highest memory while a clip is made from there, ten readings a second (two a second can miss the peak at the decode). Ten clips | No reading over 30,000 MiB, which leaves 500 to spare |
| 3 | A turn sent at twelve moments spread over a clip (load, sampling, decode), and twice in the run's first loads, which are the slowest: seconds until the turn begins, and until the memory is back | The page is delayed by at most 1 second; no reading over 30,500 MiB |
| 4 | The first picture after a clip, against the same picture without one. Three each | At most 1 second slower |

**All four pass (24 December, Gemma in play mode, nothing else on the card).** Evidence: `evals/runs/20261224-music-words-320/`.

| # | Result |
|---|---|
| 1 | 20,925 to 20,949 MiB at rest. In a first run 20,811 to 20,949, and up to 21,079 after a stopped clip |
| 2 | Ten clips: at most 28,910 MiB. The highest reading of the whole run was 29,239, in a clip that loaded the model afresh: 8,292 above rest |
| 3 | The page is delayed by 0.11 to 0.50 seconds, and the memory is back after 0.6 at most |
| 4 | 4.8 seconds for a picture after a clip, 4.9 without |

- **The first run ended early:** the start rule reserved 9,500 MiB, so it refused every clip above 21,000 in use, and the card rests at about that. The reserve is now 9,000: a clip begins at 21,500 or less, and 21,500 + 8,292 is under 30,000.
- **About 400 MiB of room is left at rest.** When other programs hold more, no clip is made until they let go; nothing else changes for the reader.
- **Of the two turns in the first loads,** only the one at 3 seconds met a clip in each run (0.25 and 0.14 seconds). By 8 seconds the clip was made or could not begin.

If 1 or 2 fails, slice 2 is not built this way. If only 3 fails, a clip is made only after a long quiet time, measured again.

**#47 is decided.** The lossless sound did not win Ryan's test (`music.md` section 6), so clips are made as today and the 8.0 GB above stands.

**If it fails:** `RPGGen.Eval music draw` makes the clips when nobody plays. The counts of refreshes show which moods need more. It has none of the risks above, but the reader waits for the next batch.

## 5. Varied words: tried, and gone

Each mood has one line of words (`Music.tags`), and only the seed differs from clip to clip. Slice 2 first drew a new clip's words from short lists for its mood: the feeling fixed, then one leading instrument of five, one under it of five, and one speed of three.

**The rule, set before the test:** two moods, three clips with today's words and three with varied words, blind. Varied words win if their three differ by at least one mark more (0 to 3) in both moods, and at most one of the six varied clips is off its mood. If they lose, they go.

**Ryan's answers (24 December): both parts fail.**

| | Today's words | Varied words | Needed |
|---|---|---|---|
| How different, Calm | 2 | 2 | 3 |
| How different, Tension | 2 | 2 | 3 |
| Clips off their mood | 1 of 6 (tension-f) | 3 of 6 (tension-b, c, e) | at most 1 |

All three varied Tension clips were off, and no Calm clip was. New seeds alone vary as much. A clip record made with varied words still loads, plays and takes votes; the library has none.

Evidence: `evals/runs/20261224-music-words-320/` (the clips, `key.json`). The lists and the script that made the clips are in `51702a94`.

Weighing instruments by the votes of the clips that have them was left out: there are too few votes to learn from.

**The next listening page: publish it, so that it saves the answers itself.** This test's page was a local file. It kept the answers in the browser, and Ryan had to copy and paste them. Ryan expected a page that opens in the app's browser and collects them, as #47's two pages did ("Blind music test", "Blind sound quality test"). Those work like this:

- Each is a private claude.ai artifact: `index.html` with the clips beside it in `clips/`, and the `db` capability declared.
- Each tap is saved at once: `db = await claude.use("db")`, then `db.doc("ratings/" + id).set(...)`. The page shows "Saved", or says that a tap did not save.
- On opening it reads `db.collection("ratings").get()`, so a test can be stopped and continued. If it cannot reach the answers it says so.
- The session reads the answers from the artifact's database. The key to the letters stays out of the page.
- MP3s play from a plain `src`. FLAC is fetched first and played from a blob.
- Copy from `.run/47-listen/index.html` (MP3) or `.run/47-sound-page/index.html` (FLAC) in the main checkout. They are not committed.

## 6. A rejected clip is never made again

- A clip is known by its words and its seed. The seed comes from the mood and the take number.
- A new clip gets the next number after the highest the mood has, counting records as well as sounds.
- When Ryan turns a clip down for good, only the sound is deleted. Its record stays, so its number is never used again and `music draw` skips it.
- A clip that was stopped half way leaves no record. Nobody heard it, so its number is used again.
- The seven takes turned down on 22 December have records in the library now; the list in the code is gone. A library that is lost takes its turned-down clips with it.

## 7. GPU runs (both done on 24 December, 11 minutes together)

| Run | Services | Time |
|---|---|---|
| A. Measures 1 to 4 | Gemma in play mode, ComfyUI, voice. `spikes/new-music-320/measure.fsx <story> <new folder>` | 9 minutes |
| B. Clips for the listening test: 12 of 60 seconds | ComfyUI. `measure.fsx words <new folder>` | 1 minute |

A stops at the first reading over 30,500 MiB. B runs only if A passes. The page for the listening test is `listen.html` in the evidence folder; `key.json` there says which clips have varied words. The script no longer has run B (section 5).
