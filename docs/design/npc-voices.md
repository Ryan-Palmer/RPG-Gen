# The DM's voices (#46)

Written 22 Dec. Sections 1 and 3 (the set and its marks) were committed (d57ebd14) before the set was scored; section 2 has
the result, and the rest describes what was built after it. Branch `claude/npc-voices-46-0c8565`, from v2 dd12563a. Advisor consulted before any of it was built.

A person outside the party speaks their quoted lines in a voice of their own. The narrator reads everything else.

## 1. How often anyone is quoted

The Narrator mostly reports speech ("he muttered that the sea brings nothing but trouble") and rarely quotes it.
Counted over every saved story run (`spikes/npc-voices-46/count.fsx`):

| Runs | Pages | With a quote |
|---|---|---|
| dev, 253-dev-head-a / -b | 312 / 312 | 1 / 3 (about 1%) |
| talk, 253-talk-head-a / -b | 99 / 99 | 17 / 15 (16%) |

Of the 113 quotes in the frozen set (§3), 30 are an NPC's. **So this feature, built as specified, will seldom be
heard.** The Narrator's prompt says only "Dialogue is welcome if the beat implies it". Asking it to quote an NPC's
answer is a prompt change with its own A/B and cassettes; it is not in this ticket (follow-up, §10).

## 2. Who speaks: a closed question after the page

Two ways were compared. Neither needs the Narrator to mark its prose (#253: it leaves marks out 14 to 26% of the time).

| | Plain rules on the text | A closed question for each quote |
|---|---|---|
| Cost | none | two short Gemma calls a quote, before the reading |
| Unsure | the narrator | the narrator |

**The rules failed.** They name the subject of the verb of speaking (`the Warden grunted`), then a word of one
person's look, then the last person to open a clause (`spikes/npc-voices-46/Rules.fs`). They were written on 68 pages
(the two 253 talk-head runs and every fifth other quoting page), where they gave no line to the wrong person. On the
frozen set (§3), scored once:

| | Mark | Rules |
|---|---|---|
| 1. WrongVoice | at most 2% | 2 of 110 (1.8%): met |
| 2. RightVoice | at least 80% | 15 of 30 (50%): **not met** |

The rules were not changed after that. This note said that the question is built if the rules fail, so it is, and play
uses it alone. The rules stay in `spikes/` as a comparison.

**The question** (`SideQuestions.askSpeakers`): for each quote, the page, the line, and a number for each person who
could speak it (with their look), then 0 for anyone else. Numbers, because odds are read from the first token (#181).

- It is asked in both orders of the options. A person needs 0.7 in both (`Rulings.answerThreshold`); else the narrator.
- Party members are options, so the model can say that a line is theirs. The narrator reads those lines.
- People are those the players could see before or after the page (one can come or go on it), less the creatures that
  cannot talk (wolf, brown bear, giant rat, zombie, skeleton).
- Speech ends in a stop, comma or dash, so "criminal", quoted for its own sake, is not asked about. A paragraph with an
  unpaired quotation mark is all the narrator's.
- Nothing is asked when only the party is there, or with more than nine people (one digit holds no more).
- No new field on `Page`: the answer is used once, for the reading.

**It has not been run on the model.** Its marks are §3's.

## 3. The frozen set and the marks (committed before any scoring)

`evals/speakers/dev.jsonl`: 89 pages of head story runs that quote someone, one a scenario and page number (the newest),
none of them a page the rules were written on. Each quote is labelled with its speaker's id, `narrator` or `either`.
Labelled by hand from a sheet that does not show what the rules say. The rules were not changed after the labels.

| Mark | |
|---|---|
| 1. WrongVoice: quotes given a person's voice that is not theirs (a party member's, a stranger's, another person's) | at most 2% of judged quotes (2 of 110) |
| 2. RightVoice: a person's quotes given their own voice | at least 80%, 24 of 30 (always the narrator: 0%) |

(Corrected after the commit: it said 114 quotes and 31 of them an NPC's. There are 113, of which 3 are `either`, so 110
are judged and 30 are an NPC's. The percentages did not change.)

**Only 47 of the 110 judged quotes are ever asked about**: the rest are on pages with nobody but the party to ask about, or
are no speech, and are the narrator's by rule. So 2 wrong is about 4% of the lines where a mistake is possible. The mark is
not moved. (Corrected in review: it said 52, counted before the narrowing below and with the `either` quotes in it. The
question is asked about 50 quotes, 3 of them `either`.)

**One fix before any run:** the set keeps everyone the players could see, creatures that cannot talk and people of one
name included (4 of its 89 pages, all labelled `narrator`). The command now narrows them as play does (`Speakers.talkers`).
The set file did not change.

A line wrongly left to the narrator is only plain. A line in the wrong person's voice is a fault, so mark 1 is the gate.

**Limit.** The dev pages hold few conversations. A fresh head `run talk` is the confirmation: #263 plays one
(`263-talk-head`), to be labelled before the question sees it, same marks.

## 4. Whose voice, and when it is made

- **One clip a person, frozen.** The first time someone is given a line, the sidecar designs a clip of about 8 seconds
  from their look, before the page is read. Later pages clone it, as the narrator's is cloned.
- (Since #311 the "A man" or "A woman" comes from the person's own pronouns, and "they" has words of its own; the page is read for it only in an older story; `docs/design/pronouns.md`.)
- (Since #345 a child is "A boy", "A girl" or "A child ...", by `Portraits.personNoun`, the one place that says who someone is for pictures too. An old
  person's age is in their look, and so is a dwarf's or a giant's kind; an animal that talks is "it", and its look alone says what it is.)
- **From the look only** (`Visual`), with who speaks in front (the two points above). In a story from before #311 the words straight after the quote say which
  (`Speakers.sounds`: `he`, `his voice`, `the man`). Nothing later in the sentence counts: in `"Sit," Maren says to Bram,
  and he sits` that is the listener, and a voice is made once. Nor does a new sentence (`"Who goes there?" She drew her blade.`). Otherwise the look alone decides. Never the name (no voice
  is to sound like a real person), and never the concept's words (for arc-made people it is their secret role); it only says
  child or grown-up when the look does not.
- **One bounded try**, three for a child (section 12). The sidecar designs a clip piece by piece and refuses it (422) if it runs past 20 s, is silent or is
  too short for its words, because a bad clip would be kept. When the server gives up, the design stops, so the
  narrator's next sentence or a park does not wait for it.
- **Not yet** while an arc-made person still wears the plain look (#243): the narrator speaks for them until the plot
  step has written their look, or the frozen voice would fit nobody.
- **Crowds:** people of one name **and the same pronouns** share a voice (`Names.nameKey`: "Gondolier", "Gondolier 2"; the pronouns
  since #345). What tells two Guards apart on a page is "he says" or "she says", so a he and a she are two people to
  the speaker question and have a voice each. Two of the same pronouns stay one: nothing on the page tells them apart, the question's odds would split
  between them, and the narrator would read both. A child and a grown-up of one name and pronouns also share: in 3,012 saved
  eval stories that happened once, and it was one person made twice. People of one name but different sex were in 9 of them
  (by their looks; no saved story has two recorded pronouns under one name yet).
  "It" and "they" count as different too, though a page seldom tells those apart by a word; then the narrator reads both.
  The speaker question's words did not change (they give each one's look, not their pronouns), and no frozen set holds
  such a pair, so how often it tells them apart is **not measured**; unsure is the narrator, as always.
- **Party members** have none, unless their card in the character library says how they sound (#654, Ryan, 1 January): then
  they have a voice made from those words, kept beside the card for every story.
- **A quote of one word** stays with the narrator: VoxCPM2 mumbles a word said alone (`Speech.chunker`).
  A word left alone at the end of a longer line goes with the sentence before it (section 13).

## 5. Where clips live

`clips/<name key>-<he, she, they or it>.wav` in the story folder (the name key alone for someone with no pronouns, so
everyone in a story from before #311 keeps their file and their voice). Clips of people with pronouns had the name alone for one day (22 to 23 Dec) and are
not looked for: the 26 saved stories held no clip at all on 23 Dec, and a fallback would have left a new she-Guard in
an older story with the first Guard's voice. The rest of this section holds for both kinds of name: the voice is part of the story. Every clip says the same words
(`Clips.words`), which must never change. A fork copies the
clips of the people its pages have; a tear-out deletes those of people no longer in the story, or who have no look again.
A sequel keeps a person's clip if they still have the look it was made from. That look is read from the log: if the people of
that name ever had two looks, the clip could be of either and stays behind.

The server sends the clip with each line (`POST /speak` with `voice: {text, wav}`, base64, about 1 MB on loopback), so the
sidecar reads no path outside `voice/data` and keeps nothing between runs. It keeps the encoded clips in memory until
it is parked. `POST /design {description, text}` answers a WAV. Both go through `Speech.Speaker`; the fake speaker gives each
voice a tone of its own.

## 6. The reading

The narration is cut at the quotes that have a voice, and each part into sentences as before. The words spoken stay
exactly those of `Speech.sentences`, so the voice evals' WER keeps its reference (a property test).

The page is now cut after it is stored, not while it streams: the reading has waited for the picture since 10 Dec, so
nothing was ever queued early. That removes the listening, dropping and forgetting code.

The reading runs inside the page's own run, one page at a time, so the speaker questions are among the page's calls on the
DM screen and in `calls.jsonl`. No queue and no worker: each part has a deadline, so no turn waits for ever.

The sidecar's port can be reached by any web page, so `/speak`, `/design` and `/reference` accept `application/json` only
(a browser asks before sending that across sites, and is never told yes), at most 3 MB, texts of at most 5,000
characters and clips of at most 20 s (45 s since recordings, #655).

## 7. Failure

- **No voice for a person** (no look yet, or the design fails): the narrator reads their lines, the log says why, and the
  next page tries again.
- **A clip that fails while speaking**, or is too slow: the narrator says that line, with a deadline of its own, and that
  person's other lines on the page. If the narrator could speak, the fault is the clip's, so it is deleted and the next
  page makes a new one. If the narrator could not, the speaker is at fault and the clip is kept.
- **The question fails**, or takes over 30 s for the page: the narrator reads it all.

## 8. Cost

- **Latency:** two one-token questions a quote (a page without quotes asks nothing), and a clip to encode after each park.
  Measured in play mode (§9): 0.43 s a talk page, and 6 to 7 s once for a new speaker, before that page is read.
- **VRAM:** no new model. An encoded clip is a few hundred KB; the KV cache is the same 2,048 tokens. At most 26.4 GB in use with Gemma and speech-to-text (§9).

## 9. Runs

1. **The question: done, both marks met in every repeat** (`20261222-050353-46-speakers`, 22 Dec, eval mode: context 24576, parallel 2;
   build b74ffb86). WrongVoice 0, 0 and 0 of 110; RightVoice 26, 25 and 25 of 30; every question answered. The misses are five
   lines on three pages, all left to the narrator: on two the model says the narrator in both orders, on three the orders
   disagree (one above 0.98 for the right person, the other 0.11 to 0.68). RightVoice is one or two lines above its mark, so
   the confirmation matters. Eval mode says nothing of latency. Command: `dotnet build src/RPGGen.Eval -o .run/eval-46`, then
   `.run/eval-46/RPGGen.Eval.exe speakers --repeats 3 --label 46-speakers`. 300 one-token calls (50 quotes a repeat are on pages with
   someone to ask about, in two orders). Marks: §3, in
   every repeat.
2. **The confirmation: passed** (`20261222-054829-46-talk`, eval mode, the same build): WrongVoice 0 and RightVoice 18 of 19 in every
   repeat; the one miss, a line of the Warden's, was left to the narrator. As written before any label or run: `--set talk --repeats 3`, once, on every distinct quoting page of
   #263's three talk runs (`20261222-035041-263-talk-new-s1`, `-041818-263-talk-new-s2`, `-044621-263-talk-new-s3`; its new
   build, not head; `spikes/npc-voices-46/talk.fsx`): 13 pages, 19 quotations. Two fresh readers label it, neither seeing the
   other's labels, the question or its results; a third settles what they differ on, and three answers make `either`. Marks
   as in §3, in every repeat: WrongVoice at most 2% of the judged quotes, which at this size means none; RightVoice at least
   80% of the people's quotes. No rewording if it fails. The set is small: a pass says little about rare faults.
   Labels (`evals/speakers/talk.jsonl`): the two readers agree on all 19, and every one is a listed person's. So the marks are
   0 wrong and at least 16 of 19 right, and the set has no line of a party member or a stranger to get wrong.
3. **The voices: made 22 Dec, not yet heard by Ryan** (35 WAVs and an index in the main checkout's `.run/46-samples`, not
   committed; text evals ran beside them, so their times are not a measure). Eight designs, none refused, 6.6 to 11.0 s long.
   Whisper heard every word of every clip and line (the only miss: `Ysolde` on the page), and no description was read
   aloud. Nothing clipped or silent; the longest pause inside a line is 0.83 s. GPU memory in use, Gemma included: 19.1 GB
   before, 25.6 GB with the voice loaded, 27.0 GB at most with speech-to-text too. **A fault found and fixed: loudness.** The clips
   lay from -29 dBFS (guard) to -19 (smuggler), the narrator's reference at -27, and a cloned line keeps its clip's level.
   Now each clip is brought to the narrator's level once, when it is made, its peak at most -1 dBFS (`engine.at_level`): on
   the eight clips, -26.8 to -26.3. **Remade with it, 22 Dec 06:24, play mode, nothing else on the GPU:** clips
   within 0.5 dB of the narrator's reference, their lines from -30.5 to -22.2 dBFS. Again none refused or clipped. One line in 24
   has a fault: the smuggler's long one ends with a stray sound after a 1.4 s pause. **Time:** the question takes a page
   0.43 s (median of 13 talk pages, longest 0.53 s; `time.fsx`); a new voice 6.0 to 7.2 s, once a person (the first after
   loading 14.1 s); a page with two voices 26.6 s for 33.0 s of sound (0.81), the narrator alone 30.5 s for 36.4 s (0.84); the first sound
   after a park 1.3 s. GPU memory at most 26.4 GB. **Open, for Ryan:** do the voices suit their people, and is a person still recognisable after a reload
   (`page-after-park`)? Command (the sidecar with this branch's `voice/`; no Gemma needed):
   `dotnet fsi spikes/npc-voices-46/samples.fsx .run/46-samples`. Eight designed voices with three lines each, and one page read
   by the narrator alone, with two voices, and again after a park. It prints design time, first sound, real-time factor,
   words heard and GPU memory. A designed clip whose words heard include its description has read the description aloud: a
   fault. **The sidecar on 8766 must run this branch's `voice/`** (this worktree's `voice` as `--app-dir`, with the main checkout's
   venv); an older sidecar already running is stopped only by whoever started it. Ryan listens: is each a person, does it fit the look, is it the same voice on every line?

4. **With spoken replies (#379), how much there is to hear** (24 Dec, counted offline from the two blind runs' pages, speakers by a blind reader):

   | Run | Pages | With an NPC's line: new | head | NPC lines a page: new | head |
   |---|---|---|---|---|---|
   | `379-blind` | 90, 63 spoken to somebody | 76 (84%) | 8 | 0.92 | 0.16 |
   | `379-blind2` (bystanders fixed) | 100, 60 spoken to somebody | 66 (66%) | 8 | 0.70 | 0.16 |

   No page has two people speaking. A page with a line has 1.06 of them on `379-blind2`. These sets are mostly talk, so ordinary play has fewer.
   **Estimated, not measured:** by the 0.43 s above, the question adds about 0.3 to 0.5 s before the first sound of a page with a line. A new voice still adds
   6 to 7 s, once a person: 22 voices in these ten 10-page stories, so up to 1 page in 5 waits for it.

## 10. Follow-ups

- The Narrator quoting an NPC's answer when it speaks (§1). Without it the voices are seldom heard.
- A `/voice` command to make someone's voice again (the issue's open question).

## 11. Do the child's words give a child's voice? Not shown yet (#345, 23 Dec)

Eight made-up people, one voice from the words before #345 and one from the words now, each saying the same line
(`spikes/voices-345/samples.fsx`; 300 s on the GPU; none refused). Median pitch in Hz, by librosa's pYIN (`spikes/voices-345/pitch.py`); a second method
(autocorrelation) gives every pair the same direction:

| | Old words | New words | |
|---|---|---|---|
| Boy | 239 | 155 | lower |
| Girl | 239 | 224 | lower |
| Dwarf boy | 208 | 133 | lower |
| Child, "they" | 273 | 320 | higher |
| Guard 2, she (old: the first guard's voice) | 150 | 250 | higher |
| Old woman, same words twice | 159 | 247 | chance |
| Old man, same words twice | 146 | 232 | chance |
| Guard, he, same words twice | 151 | 113 | chance |

The same words twice differ by 38 to 88 Hz, as much as old and new do. So one voice of each says nothing about the words:
the new ones are neither shown to help nor to harm. A guard who is a she no longer has the man's voice, by design.

**The run that was to settle it:** `samples.fsx <new folder> takes` designs each child's voice 8 times from
each words (fewer if 8 minutes have gone), then `spikes/voices-345/pitch.py <folder>` measures them. Marks, set before the run, on new minus old: each
child's mean first, then the mean of the four, with its 95% interval. The whole interval above 0, with at least 3 of
the 4 children higher, is a gain; the whole interval below 0 is harm; anything else is not shown, and Ryan's ear decides. (By the spread above, 8 takes can show a
difference of about 26 Hz or more.) If they do harm, the words go back to what they were for children, and the naming by
pronouns stays.

**Result (23 Dec): not shown.** 6 takes of each words for each child (the 8 minutes were up; 531 s, none refused, beside
another job on the GPU). Mean of the clips' median pitch, in Hz:

| | Old words | New words | New minus old |
|---|---|---|---|
| Boy | 179 | 202 | +23 |
| Girl | 268 | 273 | +4 |
| Dwarf boy | 198 | 184 | -14 |
| Child, "they" | 327 | 302 | -25 |
| All four | | | **-3, 95% interval -31 to +26** |

Two of four are higher, and the interval holds 0: neither a gain nor harm. The look already says "boy" or "girl", which
may be why the word in front adds nothing. The new words stay because they are true, not because they were shown to help;
Ryan's ear has the last word. The girl and the "they" child were never below 200 Hz in 12 takes; the boy was in 7 and the
dwarf boy in 9, so **the fault that is left is boys who sound grown up**, by chance of the take.

**What could help (not built):** the highest of three takes, for children only. From the same clips (old and new words
together, every three of the 12), the boy goes from 190 to 231 Hz and the dwarf boy from 191 to 227; below 200 Hz falls from
7 and 9 of 12 to about 16% and 38%. This is worked out from the clips, not tested. It costs two more designs, about 22 s at this run's 11 s each, once a child.

## 12. The highest of three, for a child (#345, 23 Dec)

Ryan heard a boy's low and high take of the same words and chose: "Yes, use the higher".

- **What:** a child's clip is made three times and the highest is kept, in `clips/` as any other, so it is chosen once. A take that fails or
  is silent (the sidecar refuses it) is skipped; if all three fail, the narrator speaks and the next page tries again. Grown-ups have one
  take. A child who already has a clip keeps it.
- **Who is a child:** `Portraits.isChild`, the one place that says so for pictures and voices. **No age or kind is stored
  on a character**, so it reads the word in their look. For the arc's people that word is written by code from the look writer's typed
  choice (`PersonLook.Who.Child`); for the rest it is the model's own word. A stored field would need a new choice in the Resolver's schema
  (new cassettes and an eval run): not built.
- **The pitch** (`Engine/Pitch.fs`) is measured by the server: each 40 ms that has a voice, the period it repeats at, then the middle one.
  - *An octave too low*: twice the period fits as well as the period, so the shortest that fits nearly as well is taken.
  - *An octave too high*: "nearly" is 93% of the best, which an overtone seldom reaches.
  - *Then a bound*: a take read over 400 Hz is not believed to be a child, and is kept only if no other has a reading.
  - *Checked* against pYIN on 84 saved clips, men included: none an octave off, the furthest 0.36 of an octave. Over every three of each child's 12
    takes it keeps clips as high as pYIN's own pick (boy 231 and 231 Hz, girl 295 and 295, dwarf boy 227 and 227, "they" 368 and 379).
    Fifteen husky clips and very short lines had no reading; none of them was a child's.
- **No turn waits for the extra takes.** (Changed 31 December: a player who goes on now ends the page's reading too, and a voice being made for it is thrown away, so fewer than three takes are never kept.) They run behind the page, before it is read, about 22 s once a child (34 s with text evals on the card), and that page is heard that much later. Whatever a player asks that waits for the page (a turn,
  a question to the DM, a tear-out, a new story) ends them the moment it arrives (`Voice.hurried`): the take being made stops, no other begins, and the best of what there is is kept. The first take is
  finished, as any new voice's is. Suggested moves, which the page asks for by itself, do
  wait for them, and a trade is refused ("still drying") while they are made, as during the rest of the page's last steps. A take that runs out of time ends them too: the sidecar is stuck.

**The confirming run, marks set before it** (`spikes/voices-345/boys.fsx <new folder>`, then `pitch.py <the folder>`): the app's own code gives the
boy and the dwarf boy 8 new voices each, 48 designs. Measured by pYIN, not by the measure that chose:

| Mark | |
|---|---|
| Boys kept below 200 Hz | at most 7 of 16 (44% if fewer were made) |
| Kept minus the first take that came out of the same three, the mean of the 16 | its 95% interval is above 0 |
| None kept an octave off: read by code and by pYIN | within half an octave, all |

One take was below 200 Hz 16 times in 24 (old and new words), so one take alone would pass the first about 1 time in 20; by the new words' own 12 takes
(7 below), about 1 in 7, which is why the second mark compares takes of the same run. the 16% and 42% of the saved clips would pass it about 15 times in 16.
Cost: at most 10 minutes; the sidecar's 6 GB and no other model.

**Result (23 Dec, build 80a1db2b): all three marks pass**, on 10 voices, not 16: text evals ran beside it, a take took about 17 s instead of 11, and the script
starts no round after 8 and a half minutes (520 s; at most 27.7 GB on the card with Gemma loaded; none refused).

| Mark | |
|---|---|
| Kept below 200 Hz: at most 44%, so 4 of 10 | **1** (196 Hz); the first takes alone: 7 |
| Kept minus the first take: the interval above 0 | **+59 Hz, +23 to +95** |
| Within half an octave of pYIN | **all 10**, the furthest about a tenth |

Pitch is not all of a child's voice: whether these sound like boys is for Ryan's ear (`.run/345-boys/kept`).

## 13. A word said alone (#308)

**It is mostly the voice, not the checker.** #291's 122 one-word lines had 29 misheard, 20 of them "tin.". 99 of the 122 were heard again on the
CPU, alone and then after another line of the same voice, so that Whisper had more to go on: of the 23 it had wrong alone, 21 were still wrong.
Two of those hold no sound at all. Nobody has listened to them. Short lines that are not alone did well: "Wait. No." and "Stop. Wait." were always heard, and in
people's voices a last word after a pause in the same line ("If you ask me, no.") 50 times in 51.

**Play hardly ever sends one** (`spikes/short-lines-308/count.fsx`, no model; every quote taken as a person's):

| | Turn pages | People's lines | One word | Two | Three |
|---|---|---|---|---|---|
| `20261224-112603-379-blind2-new` | 100 | 142 | 1 | 1 | 5 |
| `20261224-054406-379-blind-new` | 90 | 163 | 0 | 8 | 8 |
| 97 runs of 20 to 24 Dec | 12,985 | 1,250 | 2 | 55 | 48 |

The narrator had none in about 100,000 lines. A one-word quote was already read with the narrator's words beside it. The gap was a word
left at the end of a line cut after dots or a stop (`"It sounds... wrong,"`): it now goes with the sentence before it (`Speech.cutWhole`), and the count is 0.

**Seen on the way (cured in section 14):** the narrator leaves out a single word after a dash at the end of a sentence ("...left to say — run."): 33 of 35
such lines, and people's voices 1 of 17. After a comma it says the word (17 of 17). One sentence in the 12,985 pages has that shape and one more is close to it.

**Since 1 January (#659)** a quote of one word is said by its speaker: with more speech after it, cut off at the pause.

## 14. The last word after a dash (#447, 24 Dec)

**It is the voice, not our text.** The cutter hands over the whole sentence, dash and last word included. #291's saved recordings,
heard again on the CPU: the narrator leaves the word out in 33 of 35, people's voices in 1 of 17. The 33 hold no sound at all after the sentence's
other words; the two that have the word have it after a pause of more than a second.

**How often** (`spikes/dash-447/count.fsx`, no model; 41,141 different pages, 322,653 sentences): 3,440 have a dash, and 3 end with one word after it. Play
writes the dash without spaces ("a shadow moved—Fenn."); #291's lines had spaces.

**The fix** (`Speech.spoken`): after the cut, a dash before a sentence's last word is sent as a comma. Every other sentence is sent as before: of the
322,653, the 3 change and no other does.

**The run, marks set before it** (`spikes/dash-447/`: `lines.tsv` is frozen, `slot.sh` speaks, at most 10 minutes; Whisper hears it afterwards on the CPU). 40 lines,
each said with the dash and with a comma, side by side, once each, by the narrator:

- *one*: 20 lines with one word after the dash, as play writes it. One is from play, two are shortened from play, 17 are made up.
- *longer*: 20 lines from play of at most 14 words with two words or more after a dash, evenly spaced over the 176 there are. The fix does not touch them; they
  are said to learn whether longer endings are lost too, and there the comma stands for every dash.

A last word is lost when it is the last difference between text and hearing, and nothing was heard for it (`run.fsx score`).

| | Mark |
|---|---|
| 1. *one*, with the dash: the fault is there in play's own form | at least 10 of 20 lost; fewer is recorded, and the fix is put to the coordinator again |
| 2. *one*, with the comma: the lost words are back | at least 9 in 10 of those lost |
| 3. *one*, with the comma: none lost anew | at most 1 that the dash had |
| 4. Ordinary sentences are no worse | sent letter for letter as before (the count above: no other of 322,653) |

*Longer* has a rule, not a mark: if the dash loses 2 or more last words and the comma loses fewer, with no more words misheard in all, every dash becomes a comma.
Otherwise the fix stays as it is. If time runs out, the lines said both ways count, and mark 1 becomes half of them.

**Result (24 Dec, 21:17 to 21:26, build 8e37ffd7): all four marks pass.** 549 s beside two text evals, at most 28,355 MiB on the card. Slowed by them, a line took about 8 s,
so all 20 *one* lines were said both ways and only 5 of the 20 *longer* ones.

| | Result |
|---|---|
| 1. the fault in play's own form (10) | **17 of 20** last words lost |
| 2. back with the comma (9 in 10) | **16 of 17**; "stood open, hers." is still lost |
| 3. lost anew (at most 1) | **0** |
| 4. ordinary sentences | sent letter for letter as before |

*Longer*: none of the 5 lost its last word with the dash, so by the rule the fix stays as it is. Five lines, with two to four words after the dash,
are too few to say that longer endings are never lost. Nobody has listened to the sound: Whisper heard it.
