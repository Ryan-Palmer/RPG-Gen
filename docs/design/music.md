# Music behind the page (#47)

Status, 22 December 2026: player, mood choice and generator built and tested; ten sample clips made on the GPU (Calm, Tension and Peril two each, the other moods one). Ryan has since heard 28 clips and kept 21; the seven turned down keep a record without a sound and are never drawn again. ACE-Step 1.5 XL and more steps lost a blind test (section 5); full precision without MP3 did not win a second one (section 6). The sampler was the last thing to try, and the new settings won (section 7).

## 1. Decisions

| Question | Choice | Why |
|---|---|---|
| Where music comes from | One library made once, shared by every story | No GPU, no wait and no VRAM in play (since #320 a press for another tune also makes one clip between turns). Music for each story would need ACE-Step (a 7.7 GB checkpoint) beside Gemma between turns, for clips a reader could hardly tell from the library's |
| Moods | Calm, Mystery, Tension, Peril, Battle, Sorrow, Triumph | Each is one the log can tell apart (section 2) |
| Who picks the mood | Code, from what the page already records (`Core/MusicMoods.fs`) | No model call, no prompt or schema change, nothing stored; old stories get music too |
| Reader control | One setting, "Music": a slider from no music (0, the default) to 100, heard as it is dragged. The gain is its square, so the lower half is all quiet (Ryan, 1 January: Soft was still too present). Soft was what 49 is now, Medium 71 | 0 is the mute. Nothing is fetched while it is off |
| Files | `music/<mood>-<take>.mp3` at the main checkout's root (also when made from a worktree), not committed | 1.7 to 1.9 MB a minute (ACE-Step output as MP3 V0, ten clips) |

## 2. A page's mood

1. **What happened decides first:** the whole party is dead: Sorrow. A fight is on as the page ends: Battle, whoever falls in it. A party member died on the page, or in the fight that ends on it: Sorrow. A fight is won or a quest completed: Triumph. Foes stop the party on the road: Tension, also after a night on the way. A long rest ends: Calm.
2. **Otherwise the Resolver's mood words for the illustrator** (`Shot.Mood`): the first word that names a mood. "Tense" and "claustrophobic" count only when no other word names one, because 58% of saved pages with a shot say "tense" (18,919 of 32,666 in `evals/runs`).
3. **Words change the music only on a new scene** (the party moved, or the last mood came from rule 1) or when two pages running agree. A page that names no mood keeps the last one. A journey's page names none, so the next page's words are heard at once.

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
- **Memory:** only the clip playing and the next one are decoded (some 20 MB a minute of sound).
- **Hidden tab:** the music pauses, unless the storyteller is still reading there.
- **A take that cannot be read** is skipped; the mood plays its others.
- **Without a library** the page stays silent. The fake engine serves two short tones for each mood, and one for Battle.

## 4. Making the library

`comfy/workflows/ace-step-v1-music.json` is ComfyUI's own ACE-Step v1 instrumental template with our words and, since 24 December, a sampler like ACE-Step's own (section 7); `Engine/Music.fs` builds it and a test keeps the two equal. The model is `ace_step_v1_3.5b.safetensors` (7.7 GB, already installed). Prompts name moods and instruments only. Seeds are fixed by mood and take.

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

### The sound test: full precision without MP3 does not win

Ryan rated 16 clips blind: four pieces, each decoded at both precisions from one saved latent. The rule was committed before the clips were made (`4e6f543e` has it in full, with the code). Lossless had to be above Today in three pieces of four, below it in none, and half a mark higher on average.

| Piece | Today (bf16, V0 MP3) | The same file again | Lossless (fp32, no MP3) | Twice (a second MP3 at 192 kbit/s) | Favourite |
|---|---|---|---|---|---|
| Calm | OK | OK | OK | OK | Lossless |
| Mystery | OK | OK | Good | OK | Lossless |
| Peril | Good | Good | Good | Good | Today's copy |
| Battle | Good | Good | Good | Good | Twice |

- **The marks count:** the two copies got the same mark in every piece.
- **Lossless does not win:** above Today in one piece, and 1.75 against 1.5 on average. The library stays as it is, at bf16 and V0.
- **Twice got Today's marks** and was a favourite once. So the errors measured above are real but are not what Ryan hears as poor: the sound is the model's own.

If fp32 is ever wanted: ComfyUI's `VAEComputeDtype` node cannot decode v1 at fp32 (it leaves the vocoder's weight-normalised layers in bf16 and stops with an error). Its `--fp32-vae` option can (tried on the CPU, about 40 seconds a clip).

## 7. The sampler: one last test (proposed 23 December, approved by Ryan 24 December)

**What differs.** ACE-Step's own defaults, read from its public code, against ComfyUI's template, which we used until this test:

| Setting | Ours | ACE-Step's own | In ComfyUI, with nothing new installed |
|---|---|---|---|
| Steps, shift | 50, 5 | 60, 3 | Yes |
| Guidance | 5 with a tonemap, every step | 15 over the middle half, none outside it | Yes (`CFGOverride`) |
| Kind of guidance | Plain | APG: momentum -0.75, limit 2.5, nothing along the prediction | Nearly: the `APG` node works on the clean estimate and all channels together, ACE-Step on the velocity and each channel |
| Extra weakening of words and attention (ERG), omega 10 | None | On | No |

So this tests settings **like** ACE-Step's own. A loss would not prove that its own program sounds no better; that needs a new install.

**The test.** Any change of sampler makes other music, so one clip against one clip is mostly luck. Ryan therefore hears pairs, and picks the one they would rather have behind a page.

- 10 pairs: Calm, Tension, Peril, Battle and Triumph, two new seeds each, never heard and outside the library. Each pair has the same words and seed; order and sides are shuffled.
- 12 seconds of each clip, at one loudness, encoded as the library is.
- **Ryan's time:** 4 minutes of sound, about 9 minutes in all. The sound test had 5 minutes 20 of sound and took about 12.
- **GPU:** 20 clips at about 6 seconds, so about 2 minutes; book 5. Gemma unloaded, about 8 GB. The first clip shows whether ComfyUI takes the workflow. If it fails twice, the test stops.

**The rule.** One pick a pair, always one of the two.

1. The new settings **win** with 8 picks of 10 or more. By luck alone that happens 1 time in 18.
2. If they win, `music draw` uses them for new clips. The library's clips stay, and the votes (#320) sort old from new.
3. If they do not, ComfyUI's template stays and the search for a better sound ends. More seeds and the votes are then the way to a better library.

Ten pairs find a large difference only: settings that Ryan truly prefers 8 times in 10 would pass about 2 times in 3. The settings are fixed by the table before any clip is heard, with the `APG` node's limit at 7 (2.5 for each of 8 channels taken together), and are not tuned on these clips.

**Frozen before any clip was made (24 December):** `spikes/sampler-47/pairs.fsx` (deleted after the test; in git at f4a77279) holds the words, the ten seeds (980001 to 980042, far from the library's), the shuffle (each setting is heard first in five pairs) and both workflows. `check` prints them, `make` makes the clips, `pack` makes the page's files.

- **Guided steps:** 15 to 44 of 60, the same as ACE-Step's. ComfyUI counts a step that lies on a bound as inside, so the bounds are set half a step early (0.242 and 0.742).
- **One more difference:** ACE-Step adds its correction 14 times (15 less 1); ComfyUI's node adds it 15 times.
- **Heard:** seconds 10 to 22 of a clip of a minute, at one loudness. ComfyUI saves without loss, so the page's V0 MP3 is the only one, as in the library.
- **Tried on the CPU first** (a ComfyUI of its own, 5 seconds of sound, a seed that is not in the test): it takes both workflows, guides the middle steps only, and gives sound without faults. Nobody listened to it.

**Result (24 December): the new settings win, 8 picks of 10.** That is exactly the mark. All ten picks were made on a blind page; `pairs.fsx` is the key.

| Mood | New settings | Template |
|---|---|---|
| Calm | 2 | 0 |
| Tension | 2 | 0 |
| Battle | 2 | 0 |
| Peril | 1 | 1 |
| Triumph | 1 | 1 |

- **How sure:** luck alone gives 8 or more 1 time in 18. Two pairs a mood say nothing sure about one mood. Mystery and Sorrow were not tested.
- **Sides:** the second clip was picked in 7 pairs of 10. Each setting was second in five pairs, so this favours neither.
- **Time and memory (20 clips in 127 s):** 6.4 s a clip against 5.5 s for the template, the first clip left out (11.4 s with the model's loading). The memory rose by 8,741 MiB at most, under the 9,000 that `Music.neededMiB` allows.
- **Next, by rule 2:** `Music.graph` takes the new settings, for new clips only. This also holds for the clip that "Play another tune" asks for (#320), which came after the rule was written. **Built 24 December:** the workflow is the one Ryan heard, but for the seed, the words and the MP3. A library clip whose sound file is lost would now come back as another tune.

## 8. Licence

The model card and the repository both give ACE-Step v1 as Apache 2.0. Neither says who owns the output or mentions commercial use. Both ask users to disclose AI involvement and to check that a piece is original. If clips are ever published, say they are AI-made. Some clips in the local library are ACE-Step 1.5 XL's: its model card says MIT, the Comfy-Org repackage we downloaded says Apache 2.0.

## 9. Left out

- **Ambience** (rain, a tavern, fog on the canals). ACE-Step is a music model; ambience by place would be a second layer with its own sounds.
- **Music in the bound book** (#48's export).
