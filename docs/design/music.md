# Music behind the page (#47)

Status, 22 December 2026: player, mood choice and generator built and tested; ten sample clips made on the GPU (Calm, Tension and Peril two each, the other moods one). Ryan has since heard 28 clips and kept 21; the seven turned down are listed in `Music.rejected` and are never drawn again. A listening test against ACE-Step 1.5 XL is ready to run (section 5).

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

- **Loop:** a generated clip has no clean loop point. Each clip fades in over the last 6 seconds of the one before (equal power). A mood with several takes plays them in turn, and goes on from there when it comes back.
- **Mood change:** the old mood fades out over 3 seconds while the new one fades in.
- **Under the narrator:** the music drops to 30% while the storyteller speaks, unless the storyteller is muted.
- **Loudness:** each clip is brought to the same average level, so Battle is not louder than Calm.
- **Memory:** only the playing mood's clips stay decoded (some 20 MB a minute of sound).
- **Hidden tab:** the music pauses, unless the storyteller is still reading there.
- **A take that cannot be read** is skipped; the mood plays its others.
- **Without a library** the page stays silent. The fake engine serves a short tone for each mood.

## 4. Making the library

`comfy/workflows/ace-step-v1-music.json` is ComfyUI's own ACE-Step v1 instrumental template with our words; `Engine/Music.fs` builds it and a test keeps the two equal. The model is `ace_step_v1_3.5b.safetensors` (7.7 GB, already installed). Prompts name moods and instruments only. Seeds are fixed by mood and take.

`RPGGen.Eval music draw [--moods a,b] [--takes 3] [--seconds 60]` makes the clips that are missing, prints each one's seconds and peak GPU memory, and frees ComfyUI at the end. It does not start unless 9.5 GB is free under the 30.5 GB target, and it interrupts a clip as soon as a reading (two a second) goes over or fails. Measured on 22 December over ten 60-second clips: a clip adds about 8.0 GB (highest total 27,701 MiB, with Gemma in eval mode loaded), so 9.5 GB leaves a margin. The first clip took 30 s with the model load, the others 7 to 11 s.

## 5. Listening test: more steps, or ACE-Step 1.5 XL (22 December)

Ryan asked whether more time gives better clips, and rates each clip Bad, OK, Good or Great on a page that does not say what made it. `RPGGen.Eval music compare` makes the clips (60 seconds each) and packs 30 of them in the main checkout's `.run/47-compare/`:

| Arm | Clips |
|---|---|
| v1 (9) | 50, 100 and 150 steps for Calm, Mystery and Battle, same words and seed |
| 1.5 XL sft (14; `Engine/MusicXl.fs`) | Two takes of each mood, with different instruments, tempo and key |
| Yardstick (7) | The first take of each mood that Ryan kept |

`clips/<mood>-<letter>.mp3` has shuffled letters. Every clip, yardsticks too, goes through the same ffmpeg step: brought to the loudness of the quietest (LUFS, less 1 dB; baked in, because a phone ignores a page's volume), cut to its first 50 seconds with a 3-second fade, 44.1 kHz, 192 kbit/s, no tags (ComfyUI writes the workflow into them). ffmpeg is the one in Ryan's Shutter Encoder. ComfyUI's own files stay in `made/`. `clips.json` is the page's list. `key.json` says what made each clip: it is never published, and Ryan does not open it before rating.

- v1 uses take 5, which nobody has heard. Takes 1 to 4 are already sorted by ear at 50 steps, which would favour 50.
- XL follows ComfyUI's template `audio_ace_step1_5_xl_sft` (50 steps, guidance 7, shift 3). One difference: the 1.7B model writes the audio codes, where the template has the 4B one (8.4 GB, not approved).
- The arms differ in words as well as model: XL's are sentences, with tempo and key in their own inputs. The test says which set-up sounds better, not why.
- It is not fully blind: Ryan has heard the yardsticks and knows v1's instruments.
- **Made on 22 December, 18:55 to 19:00:** all 23 clips, no failure. v1 took 5 to 6 seconds at 50 steps, 9 to 14 at 100 and 13 to 16 at 150; XL took 10 to 14 (25 with the load). The highest total was 25,077 MiB, with 6,680 in use before XL (Gemma unloaded): XL adds up to 18.4 GB.
- **XL stops early:** 12 of its 14 clips end in 3 to 8 seconds of silence (below -50 dB); no v1 clip does. The cut to 50 seconds, chosen from this measurement and before any rating, hides this from Ryan. If XL wins, the library must ask for longer clips and cut the silent end.
- XL starts only with 11,000 MiB or less in use, so Gemma must be unloaded. ComfyUI is freed between the arms. If XL has no room, the v1 clips stay and a second run makes the rest. After a change to words or settings, clear the folder first.

### How the ratings decide (written before Ryan rates)

Bad 0, OK 1, Good 2, Great 3.

1. **Are the ratings steady?** Ryan already kept the seven yardsticks. If two or more are now Bad, nothing is decided; Ryan rates again on another day.
2. **Move to XL** if all three hold. A mood's XL score is the mean of its two takes, set against its yardstick.
   - XL is higher in at least five of the seven moods and lower in at most one.
   - XL is at least half a mark higher on average over the seven.
   - At most two of the 14 XL clips are Bad. (Ryan turned down 7 of 28 v1 clips, a rate that would give 3 or 4.)
3. **Move to more steps** (only if XL does not win) if 100 steps is rated above 50 in at least two of the three moods and below it in none. Take 150 only if it beats 100 in the same way, or if it beats 50 so and 100 does not.
4. **Anything else: stay with v1 at 50 steps.** If XL is higher on average but misses the rule, the next thing to try is the 4B model, with Ryan's yes to the download.

The yardsticks are picked clips and XL's are not, so rule 2 leans towards v1. Three moods is little evidence for steps: a pass there is a reason to use more steps, not proof. Favourites and notes help choose clips and words, and do not decide. Whatever wins, any new clip rated OK or better may join the library.

If XL loses, delete `MusicXl.fs`, `music compare` and the four files. If it wins, it replaces v1 in `Music.graph`, and the rejected takes (v1's seeds) go.

## 6. Licence

The model card and the repository both give ACE-Step v1 as Apache 2.0. Neither says who owns the output or mentions commercial use. Both ask users to disclose AI involvement and to check that a piece is original. If clips are ever published, say they are AI-made. ACE-Step 1.5 XL's model card says MIT; the Comfy-Org repackage we download says Apache 2.0.

## 7. Left out

- **Ambience** (rain, a tavern, fog on the canals). ACE-Step is a music model; ambience by place would be a second layer with its own sounds.
- **Music in the bound book** (#48's export).
