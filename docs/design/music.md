# Music behind the page (#47)

Status, 22 December 2026: player, mood choice and generator built and tested; ten sample clips made on the GPU (Calm, Tension and Peril two each, the other moods one). Ryan has since heard 28 clips and kept 21; the seven turned down are listed in `Music.rejected` and are never drawn again. ACE-Step 1.5 XL and more steps lost a blind test (section 5); a second one looks for the cause of the harsh sound (section 6).

## 1. Decisions

| Question | Choice | Why |
|---|---|---|
| Where music comes from | One library made once, shared by every story | No GPU, no wait and no VRAM in play. Music for each story would need ACE-Step (a 7.7 GB checkpoint) beside Gemma between turns, for clips a reader could hardly tell from the library's |
| Moods | Calm, Mystery, Tension, Peril, Battle, Sorrow, Triumph | Each is one the log can tell apart (section 2) |
| Who picks the mood | Code, from what the page already records (`Core/MusicMoods.fs`) | No model call, no prompt or schema change, nothing stored; old stories get music too |
| Reader control | One setting, "Music": No music, Soft, Medium, Full. Off by default | Off is the mute. Nothing is fetched while it is off |
| Files | `music/<mood>-<take>.mp3` at the main checkout's root (also when made from a worktree), not committed | 1.7 to 1.9 MB a minute (ACE-Step output as MP3 V0, ten clips) |

## 2. A page's mood

1. **What happened decides first:** the whole party is dead: Sorrow. A fight is on as the page ends: Battle, whoever falls in it. A party member died on the page, or in the fight that ends on it: Sorrow. A fight is won or a quest completed: Triumph. A long rest ends: Calm.
2. **Otherwise the Resolver's mood words for the illustrator** (`Shot.Mood`): the first word that names a mood. "Tense" and "claustrophobic" count only when no other word names one, because 58% of saved pages with a shot say "tense" (18,919 of 32,666 in `evals/runs`).
3. **Words change the music only on a new scene** (the party moved, or the last mood came from rule 1) or when two pages running agree. A page that names no mood keeps the last one.

Measured with `RPGGen.Eval music moods <run>` (no model):

| Run | Pages | Changes | Share of pages |
|---|---|---|---|
| `20261221-192147-253-dev-head-a` and `20261221-202904-253-dev-head-b` | 312 each | 63 each | Tension 57% and 45%, Calm 22-27%, Peril 8-18%, Sorrow 7-9%, Mystery 3-4%, Triumph 0% |
| `20261218-094744-arc-long-new` | 150 | 35 | Tension 59%, Peril 17%, Calm 8%, Mystery 7%, Sorrow 5%, Battle 3%, Triumph 2% |
| `20261221-235419-105-combat-a` | 66 | 18 | Battle 39%, Sorrow 32%, Peril 12%, Calm 9%, Tension 6%, Triumph 2% |
| 23 stories in `stories/` (three from 7 December no longer load) | 132 | 27 | Calm 45%, Tension 35%, Sorrow 14%, Peril 2%, Battle 2%, Triumph 2% |

Most of the fight run's Sorrow is the eval bot playing on after the whole party has died; the app ends the story there.

So the music changes about every four or five pages. Tension and Calm need the most takes. Limits: the word list came from the same eval runs the first three rows count, and nobody has judged whether the picked mood is the right one for a page. If Ryan finds it wrong, the next step is a closed question (one mood of the seven) after the page, at one model call a page.

## 3. The player (`web/src/music.ts`)

- **Loop:** a generated clip has no clean loop point. Each clip fades in over the last 6 seconds of the one before (equal power). A mood with several takes draws the next one by the reader's votes, and "Play another tune" changes it at once (#320, `docs/design/music-refresh.md`).
- **Mood change:** the old mood fades out over 3 seconds while the new one fades in.
- **Under the narrator:** the music drops to 30% while the storyteller speaks, unless the storyteller is muted.
- **Loudness:** each clip is brought to the same average level, so Battle is not louder than Calm.
- **Memory:** only the playing mood's clips stay decoded (some 20 MB a minute of sound).
- **Hidden tab:** the music pauses, unless the storyteller is still reading there.
- **A take that cannot be read** is skipped; the mood plays its others.
- **Without a library** the page stays silent. The fake engine serves two short tones for each mood, and one for Battle.

## 4. Making the library

`comfy/workflows/ace-step-v1-music.json` is ComfyUI's own ACE-Step v1 instrumental template with our words; `Engine/Music.fs` builds it and a test keeps the two equal. The model is `ace_step_v1_3.5b.safetensors` (7.7 GB, already installed). Prompts name moods and instruments only. Seeds are fixed by mood and take.

`RPGGen.Eval music draw [--moods a,b] [--takes 3] [--seconds 60]` makes the clips that are missing, prints each one's seconds and peak GPU memory, and frees ComfyUI at the end. It does not start unless 9.5 GB is free under the 30.5 GB target, and it interrupts a clip as soon as a reading (two a second) goes over or fails. Measured on 22 December over ten 60-second clips: a clip adds about 8.0 GB (highest total 27,701 MiB, with Gemma in eval mode loaded), so 9.5 GB leaves a margin. The first clip took 30 s with the model load, the others 7 to 11 s.

## 5. More steps, or ACE-Step 1.5 XL: neither (22 December)

Ryan asked whether more time gives better clips, and rated 30 clips blind (Bad 0, OK 1, Good 2, Great 3): v1 at 50, 100 and 150 steps on one seed for three moods, two XL clips a mood, and one kept clip a mood as a yardstick. The rule was committed before any clip was made (`177ebc87` has it in full, with the code); it said to move to XL only if XL beat the yardstick in five of seven moods, by half a mark on average, with at most two Bad clips, and to use more steps only if 100 was above 50 in two of three moods and below it in none.

| Mood | Yardstick | XL | v1 at 50, 100, 150 steps |
|---|---|---|---|
| Calm | 1 | 2, 2 | 2, 0, 1 |
| Mystery | 2 | 0, 1 | no mark, 2, 3 |
| Tension | 0 | 1, 2 | |
| Peril | 3 | 1, 0 | |
| Battle | 1 | 0, 1 | 1, 2, 1 |
| Sorrow | 2 | 1, 3 | |
| Triumph | 1 | 0, no mark | |

- **XL loses on all three counts:** higher in two moods and lower in four, 1.0 against 1.43 on average, four Bad clips. **More steps lose:** 100 and 150 are both below 50 on Calm. The two missing marks cannot change either result. v1 at 50 steps stays; the XL code is deleted.
- **Marks are noisy:** Calm at 50, 100 and 150 steps measures almost the same (every band within 0.4 dB) and got 2, 0 and 1.
- **The notes, for both models, are mostly about the sound:** harsh highs, like a poor MP3, muddled when busy. The composition was often praised.

## 6. Why the sound is poor (23 December)

Measured on the CPU, from saved clips and the decoders alone:

| Suspect | Finding |
|---|---|
| MP3 | **The test made it worse.** Its clips were encoded twice (ComfyUI's V0, then 192 kbit/s). Error under the music at 8-16 kHz: 7 to 10 dB, against 12 to 16 dB for V0 alone, which is what the app plays |
| Decoder precision | **Large for v1.** ComfyUI decodes it in bf16. Rounding each layer to bf16 gives an error only 8 to 19 dB under the music, in every band. The four pieces of the sound test, really decoded both ways, differ more: 5 to 9 dB under the music in most bands, at the same level. Part of that is phase, which may not be heard. XL is decoded in fp16, which is finer: 20 dB or more under up to 12 kHz even at bf16 |
| Stereo | **Bad on one speaker.** v1 decodes left and right apart, so their phases do not agree: a mono input comes back with a side channel 5 to 10 dB under the middle. Played from one speaker, about 20% of v1's loud sound loses 6 dB or more. Three of eight XL clips measured lose 8 to 14 dB of their highs |
| Clipping | No. No v1 sample passes full scale; a few in some XL clips do |
| The model | v1's decoder is told nothing above 16 kHz and invents the rest. Not fixable here |
| Sampler | Not tested. ComfyUI's template (guidance 5 with a tonemap, shift 5) is not ACE-Step's own (guidance 15 of another kind over the middle half, shift 3, 60 steps). Any change makes other music, so it needs many seeds |

Ryan listened on headphones or stereo, so the one-speaker fault did not spoil the ratings, and XL's loss stands. The fault is still there for a reader on a phone.

### The sound test

Four pieces (Calm 5, Mystery 5, Peril 1, Battle 5), each decoded at both precisions from one saved latent, so that only the sound differs. `RPGGen.Eval music listen` packs them as 16 clips of 20 seconds in the main checkout's `.run/47-sound/`. All are FLAC, at one loudness, with shuffled letters. `key.json` is not published.

**Made on 23 December.** ComfyUI made each piece and decoded it at bf16, as the library's clips are (about 5 seconds each, peak 11.1 GB in all). Its `VAEComputeDtype` node cannot decode v1 at fp32: it leaves the vocoder's weight-normalised layers in bf16 and stops with an error. So the same latents were decoded at fp32 on the CPU with ComfyUI's own decoder code (about 40 seconds each). The decoder has no randomness. The saved files show that both decodings of a piece start from the same latent of the same run. Only installed software was used. The rule was not changed.

| Arm | Sound |
|---|---|
| Today | bf16, V0 MP3: the library now |
| TodayAgain | The same file again |
| Twice | Today's MP3 again at 192 kbit/s: the last test |
| Lossless | fp32, never an MP3 |

**The rule (written before any clip is made).** One question: is Lossless better than Today? Bad 0 to Great 3. "Today" is the mean of its two copies.

1. If the two copies differ by a mark or more on average over the four pieces, the marks decide nothing. Ryan compares Today and Lossless side by side instead.
2. Lossless **wins** if it is above Today in at least three pieces, below it in none, and at least half a mark higher on average.
3. If it wins, `music draw` makes the library that way (decoder at fp32, no MP3), and the kept takes are made again from their seeds.
4. If it does not, the sound is the model's own: the library stays, and the sampler is the next thing to try.

Twice is reported and decides nothing. A fifth version, one channel on both sides, was dropped before the run: on headphones it can only sound flatter. Four pieces is little evidence: this finds a large difference only.

**If Lossless wins, the change is small.** Nothing changes in play: the app plays files made once.

- Start ComfyUI with its own `--fp32-vae` option when music is made. Tried on the CPU, with ComfyUI's own loader: it runs and gives exactly the test's sound. On the GPU it is not tried; the decoder may need more memory there than the 11.1 GB peak of bf16.
- Save FLAC and not MP3: `music draw`'s save step, the library's file names and the server's file types. A minute is about 6.5 MB, against about 2 MB as an MP3.
- Make the 24 v1 clips again. Their seeds give the same music (the test's four pieces match their earlier MP3s, correlation 0.999 or more), at about 5 seconds each on the GPU at bf16.
- The nine XL clips stay as they are: their code is deleted, and XL is not decoded in bf16.

Decoding on the CPU instead takes about 40 seconds a clip (10 threads), about 16 minutes for the 24. It needs a tool that is not written, so the option is the simpler way.

When it is decided, delete `music listen`.

## 7. Licence

The model card and the repository both give ACE-Step v1 as Apache 2.0. Neither says who owns the output or mentions commercial use. Both ask users to disclose AI involvement and to check that a piece is original. If clips are ever published, say they are AI-made. Some clips in the local library are ACE-Step 1.5 XL's: its model card says MIT, the Comfy-Org repackage we downloaded says Apache 2.0.

## 8. Left out

- **Ambience** (rain, a tavern, fog on the canals). ACE-Step is a music model; ambience by place would be a second layer with its own sounds.
- **Music in the bound book** (#48's export).
