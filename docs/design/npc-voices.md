# The DM's voices (#46)

Written 22 Dec, after the rules were measured on saved pages and before the frozen set was scored or the voice built.
Branch `claude/npc-voices-46-0c8565`, from v2 dd12563a. Advisor consulted before any of it was built.

A person outside the party speaks their quoted lines in a voice of their own. The narrator reads everything else.

## 1. How often anyone is quoted

The Narrator mostly reports speech ("he muttered that the sea brings nothing but trouble") and rarely quotes it.
Counted over every saved story run (`spikes/npc-voices-46/count.fsx`):

| Runs | Pages | With a quote |
|---|---|---|
| dev, 253-dev-head-a / -b | 312 / 312 | 1 / 3 (about 1%) |
| talk, 253-talk-head-a / -b | 99 / 99 | 17 / 15 (16%) |

Of the 114 quotes in the frozen set (§3), 31 are an NPC's. **So this feature, built as specified, will seldom be
heard.** The Narrator's prompt says only "Dialogue is welcome if the beat implies it". Asking it to quote an NPC's
answer is a prompt change with its own A/B and cassettes; it is not in this ticket (follow-up, §9).

## 2. Who speaks: rules on the text

| | Rules (`Core/Speakers.fs`) | A closed question after the page |
|---|---|---|
| Cost | none | two short Gemma calls a quote, before the reading |
| Unsure | the narrator | the narrator (odds under 0.7 in either order) |
| Where | from the stored page at any time | needs a field on `Page`, or asking again |

The rules, for each quote:

1. No speech unless it ends in a stop, comma or dash (so "criminal", quoted for its own sake, is the narrator's). A
   paragraph with an unpaired quotation mark is all the narrator's.
2. The words with the verb of speaking name the subject: after the quote (`the Warden grunted`, `Bram's voice
   cracked`) or leading into it (`Tam muttered, "..."`).
3. A name decides. Else a word of one person's look or concept (`the fisherman`). `A voice`, `an officer`: nobody we know.
4. `he`, `she`, `the man`: the person who opens the nearest clause before, in this paragraph or the one before it.
   Unsure if another person outside the party is named after that clause.
5. A quote with no such words goes on with the speaker before it in its paragraph. With none, the narrator.

Party members, and creatures that cannot talk (wolf, brown bear, giant rat, zombie, skeleton), get the narrator.
People are those the players could see before or after the page (one can come or go on it).

**The rules were written on** the two 253 talk-head runs and every fifth other quoting page (68 pages). There they give
no line to the wrong person.

**The question, if the rules fail their marks:** for each quote, the people present as numbers and 0 for the narrator
(first-token odds cannot read names, #181), asked in both orders, 0.7 needed in both. It is not built while the rules
pass: one way in play, no switch.

## 3. The frozen set and the marks (committed before any scoring)

`evals/speakers/dev.jsonl`: 89 pages of head story runs that quote someone, one a scenario and page number (the newest),
none of them a page the rules were written on. Each quote is labelled with its speaker's id, `narrator` or `either`.
Labelled by hand from a sheet that does not show what the rules say. The rules were not changed after the labels.

| Mark | |
|---|---|
| 1. WrongVoice: quotes given a person's voice that is not theirs (a party member's, a stranger's, another person's) | at most 2% of quotes (2 of 114) |
| 2. RightVoice: a person's quotes given their own voice | at least 80%, 25 of 31 (always the narrator: 0%) |

A line wrongly left to the narrator is only plain. A line in the wrong person's voice is a fault, so mark 1 is the gate.

**Limit.** The dev pages hold few conversations. The talk runs hold more, but the rules were written on them. A fresh
head `run talk` is the confirmation: #263 plays one (`263-talk-head`), to be labelled before the rules see it, same marks.

## 4. Whose voice, and when it is made

- **One clip a person, frozen.** The first time someone is given a line, the sidecar designs a clip of about 8 seconds
  from their look, before the page is read. Later pages clone it, as the narrator's is cloned.
- **From the look only** (`Visual`), with "a man" or "a woman" in front when the sentence that says who speaks has "he"
  or "she". Never the name (no voice is to sound like a real person), and never the concept (for arc-made people it is
  their secret role).
- **Not yet** while an arc-made person still wears the plain look (#243): the narrator speaks for them until the plot
  step has written their look, or the frozen voice would fit nobody.
- **Crowds:** people of one name share a voice (`Names.nameKey`: "Gondolier", "Gondolier 2").
- **Party members** have none (default). The reader is their voice.
- **A quote of one word** stays with the narrator: VoxCPM2 mumbles a word said alone (`Speech.chunker`).

## 5. Where clips live

`voices/<name key>.wav` and `.txt` (what it says) in the story folder: the voice is part of the story. A fork copies the
clips of the people its pages have; a tear-out deletes those of people no longer in the story, as portraits are.

The server sends the clip with each line (`POST /speak` with `voice: {text, wav}`, base64, about 1 MB on loopback), so the
sidecar reads no path outside `voice/data` and keeps nothing between runs. It keeps the encoded clips in memory until
it is parked. `POST /design {description, text}` answers a WAV.

## 6. The reading

The narration is cut at the quotes that have a voice, and each part into sentences as before. The words spoken stay
exactly those of `Speech.sentences`, so the voice evals' WER keeps its reference (a property test).

The page is now cut after it is stored, not while it streams: the reading has waited for the picture since 10 Dec, so
nothing was ever queued early. That removes the listening, dropping and forgetting code.

## 7. Failure

No clip (the design failed, or no look yet): the narrator reads the line, the log says why, and the next page tries again.

## 8. Cost

- **Latency:** nothing on a page with no new speaker, but a clip to encode after each park (to measure). A new speaker
  costs about 8 s once, before that page's reading (Phase 0: designing runs at about real time).
- **VRAM:** no new model. An encoded clip is a few hundred KB; the KV cache is the same 2,048 tokens. To measure.

## 9. Follow-ups

- The Narrator quoting an NPC's answer when it speaks (§1). Without it the voices are seldom heard.
- A `/voice` command to make someone's voice again (the issue's open question).
