# Retrieval (#31)

> **Deleted 13 Dec after two failed gates (Ryan); see section 16.** Bring it back from git if needed: `f1e0c2b` (the
> code as first gated, with this record) or `79c10fb` on branch `claude/retrieval-5a1121` (the retry: latest entry's
> pages left out, rest, margin). `FarReuse` stays (docs/evals.md "Repetition").

10 Dec. The slice forgets detail as a story grows. Retrieval brings back the few older records that are
closest to the player's action, for the Resolver only. It is off by default.

It follows the code-first rule (PLAN, #130): code decides what may be recalled, how much, and who reads it. The
embedder only ranks.

## 1. What the slice loses today

Read from the code and from `20261210-154227-long-chron` (six stories of 25 pages, the #29 run):

| Part of the slice | Today | At 25 pages |
|---|---|---|
| Facts | every fact (`Prompts.stateSlice` prints them all; nothing is matched by name) | 0 to 8 facts, 0 to 769 characters |
| Lore | every line | 0 lines in all six stories |
| Pages since the latest chronicle entry | one summary line each | at most 8 lines |
| Pages up to the latest chronicle entry | only the entry's whole-story account (at most 1,600 characters) | 24 pages in 763 to 1,731 characters |
| Older chronicle entries' accounts of their own pages (`ThesePages`) | not in the slice | 2 of the 3 entries |
| A page's beat (the Resolver's plain account, about 330 characters) | never in a later prompt | all of them |

So #31's text ("facts and lore are matched by names in the action") describes the plan, not the code. Facts and
lore are small and all present. What the slice has lost is **old pages**: their beats, and the older entries'
accounts. Retrieval works on that.

## 2. What is embedded

One record (a *memory*) per item, built by code from the page log alone (`Recall.batch`, one page at a time):

| Memory | Text embedded | Line shown when recalled |
|---|---|---|
| Page | the page's summary and beat | `- Page 7: <beat>` (the summary when the page has no beat) |
| Chronicle entry (#29) | its `ThesePages` | `- Pages 0 to 8: <account>` |
| Fact | `key = value`, from the page's `FactSet` events (asides included) | `- Fact: key = value` |
| Lore | the line, from the page's `LoreAdded` events | `- Lore: <line>` |

The sources are an allowlist. The notebook (`World.Notebook`, `Page.Plotted`), the narration and the players' view
are never read. A page's narration is not embedded: its words are prose, and the beat is the record.

The embedder is `text-embedding-nomic-embed-text-v1.5` in LM Studio (`/v1/embeddings`), through
Microsoft.Extensions.AI's `IEmbeddingGenerator<string, Embedding<float32>>` over the OpenAI client. Its model card
(huggingface.co/nomic-ai/nomic-embed-text-v1.5, read 10 Dec) says every text must carry a task prefix, so documents
are sent as `search_document: <text>` and the query as `search_query: <text>`. Vectors have 768 numbers.

## 3. What may be recalled (candidates)

Only what the Resolver's request does not already show:

- a page whose summary line has left the slice (its number is at or below the latest chronicle entry's page);
- every chronicle entry's `ThesePages`;
- a fact or lore line that the world still holds and that the slice does not print. Today the slice prints them
  all, so none is ever a candidate. The rule is by text, so it starts to work the day the slice is capped (section 9).

Before the first chronicle entry (pages 1 to 8) there is no candidate, no call is made and the request is unchanged.

## 4. When

- **After each page**, in the background, the page's memories are embedded in one request (`Recall.remember`):
  behind the picture, the reading and the chronicle entry (so a new entry is embedded with its page), before the
  plot step, under the story's pen. The next turn waits for it, as it waits for the chronicle.
- **On a turn page** (never the opening, never a round page of a fight), after the Interpreter and the dice and
  before the Resolver: the query is the player's words and the actions' intents. It is embedded alone in one
  request. Any memory still without a vector (an old story, a fork, a failed step) is embedded first, page by page
  in page order.
- A failure never costs the page. The turn goes on with nothing recalled, and the failure is counted.

Request bodies are deterministic (a page's memories in a fixed order; the query alone), so a cassette records and
replays them: the embedder shares the engine's `HttpClient`, and the cassette works at the HTTP layer.

## 5. Where vectors are kept

`memory.jsonl` beside the page log: one line per vector, `{ Key; Vector }`. The key is a hash of the model's name
and the prefixed text. The vector is base64 of its float32 values (about 4 KB a line; about 100 KB at 25 pages).

The file is only a memo of text to vector. The memories are derived from the pages every time, so:

- tear-out leaves the file alone (a line nobody asks for is never read);
- a fork starts without one and fills it on its first step;
- another embedder means other keys, so every memory is embedded again;
- a lost or torn file costs one request per page, once.

## 6. How many, and how much

`Recall.defaults`, all in code:

| Setting | Value |
|---|---|
| Floor (lowest cosine similarity that counts) | 0.5, **unmeasured**: GPU step 0 picks it |
| Items | at most 4 |
| Chronicle entries among them | at most 1 |
| One item | at most 420 characters, cut at a sentence's end |
| The whole section | at most 1,400 characters (about 350 tokens; the slice is about 1,200 tokens at 25 pages) |

Ranking is cosine similarity, highest first; ties go to the newer page. The picked items are shown in page order
(deterministic, and it reads as a record). With nothing above the floor the section is empty and the request is
byte-identical to today's.

The section is data, not instruction (holly-lessons: instructions placed in data get read out). It comes at the
end of the Resolver's slice, after the story so far:

```
EARLIER IN THE STORY (older pages closest to this action):
- Page 3: ...
- Pages 0 to 8: ...
```

## 7. Who reads it: the hidden rule

**Only the Resolver.** The Interpreter's and the Narrator's requests are byte-identical with the switch on or off.

- A beat is the DM's text. With the notebook on (#30) a beat may use an agenda or an earned truth. It goes back
  only to the role that wrote it.
- Facts and lore are the DM's too: the players' view never shows them (`Questions.prompt`, `StoryView`), only
  what was told at the table. So they go to the Resolver, which already reads every one.
- The Narrator gets what matters through the beat, as now. Holly measured that memory injected into the speaker
  was parroted back (7 of 9): "feed facts to the Resolver, not prose hints to the narrator".
- The notebook is not a source. An unearned truth stays in no prompt but the plotter's.
- No players'-view prompt (asker, suggester, chronicler, titler, player-bot) and no page, SSE event or bound book
  carries the section. Nothing new is written on a `Page`: only counts go in its `Timings`.

Tests hold this by construction: the Narrator's and Interpreter's request bodies are compared with the switch on and
off, and the memories of a story whose notebook holds secrets are searched for every secret, clue, agenda and
clock step.

## 8. The chronicle and the notebook

- **Chronicle (#29).** The chronicle is the gist of every page in a bounded space. Retrieval is the detail of a
  few pages, chosen by the action. A chronicle entry is what makes a page a candidate, so retrieval does nothing
  until the chronicle has run. `Prompts.storySoFar` is not changed.
- **Notebook (#30).** The two notes are separate and both go to the Resolver: the recalled section is the past
  (in the slice), the notebook's note is pressure and direction (after the request). The plot step does not read
  the recalled section. The order behind a page is: picture, reading, chronicle entry, memories, plot step.

## 9. Switches, and what is not built

`Engine.Recall` (a `Recall.Recaller option`), `None` by default. With it off there is no embedding call and every
request is as before: the compass and skirmish cassettes replay with no new recording.

- Server: `--recall on` (`RPGGEN_RECALL=on`). The fake engine builds no prompt, so it ignores the switch.
- Eval: `run <set> ... --recall`; `quiz <run> --recall`; `recall <run>` (section 10).
- The embedder must be loaded by hand (section 11): the server and the eval runner never load a model.

**Not built, for Ryan to decide:**

1. **A cap on FACTS and LORE in the slice.** It would bound the slice in very long stories, and recalled facts
   would fill the gap. It also changes the Interpreter's and Narrator's requests, and no saved story is near a cap
   (8 facts at most). It is a second change and wants its own A/B on a 50-turn soak set.
2. **Recalled lines for the Narrator.** Not without a measure of parroting first.
3. **A 50-turn soak set.** The long set (24 turns) holds two or three chronicle entries a story. That is the
   smallest story where retrieval has anything to recall.

## 10. Eval plan

**Tooling** (each in its own commit, apart from the change it scores):

- `quiz <run> --recall`: the continuity quiz (#29) asked from the story-so-far lines **plus** the recalled section
  for that question, built by the same code as a turn's (the question is the query). `StoryLength` counts both.
  Questions and scoring do not change. A quiz question names its subject, so it is a better query than a player's
  action: this arm is an upper bound on what a turn would recall.
- Scorecard counts from each page's `Timings` (all 0 with the switch off): turn pages with something recalled,
  items, characters, candidates under the floor, failures, and `recall` seconds. An arm that is on but silent must
  not read as "no effect".
- `recall <run> [--lexical] [--floors]`: retrieval alone over a saved run, no Gemma. It writes each turn page's
  recalled section (`recall.txt`, for hand reads), the counts, and `EvidenceRecalled`: of the quiz's questions whose
  evidence page has left the slice, the share where that page or the entry that covers it is recalled.
  `--lexical` uses the word-hash test embedder (no LM Studio): the offline baseline. `--floors` prints the
  counts at each floor from 0.3 to 0.8.

**What the quiz can show.** In both saved quiz runs (`20261210-155712-quiz-chron`, `-155723-quiz-chron-full`) every
miss from page 8 is a `Visited` question whose answer is NO (a place made but never reached): 10 of 15 wrong with
the chronicle, 13 of 15 with every page's line; the other 35 questions are all right
(`spikes/phase6/recall_offline.fsx misses`). A recalled page that names such a place is likely to push towards YES. So the quiz
has almost nothing for retrieval to win, and one kind it can lose.

**Marks, written before any run:**

- Quiz from page 8, paired on the same stories (`--recall` against plain): right within 5 points (the #29 mark).
  `Visited` NO is reported apart and is not expected to improve. No gain is promised.
- `EvidenceRecalled` (`All`) with nomic at its chosen floor above 27/50, the word-hash row at floor 0.5; the
  word-hash row at 0.3 (32/50) is reported beside it. The two embedders' scores are on different scales, so the
  floors themselves do not compare. Information the first time.
- Long and dev stories, new against head: `TurnFailures` 0; no invariant violations; `OpRejectionFirst`,
  `RepairRate`, `GameWords`, `LengthOk` inside head's band; `StuckPages` and `Stalls` within noise;
  `Recreations` no higher; `RepetitionAcross` within noise (Holly's parroting, through the beat).
- Recall counts on the long run (scorecard `Recall`): `Recalled.Hits` at least a third of `WithCandidates`, and
  `Failures` 0. Otherwise the arm is silent and gives no verdict.
- Latency: turn p50 at most 0.3 s above head; `recall` p50 and p95 reported.
- Hand read: the first 20 recalled sections of the long run (by scenario, seed, page): is each item about the
  action, and does the page keep to it or contradict it?

## 11. GPU commands

One session. Nothing here loads a second large model. Stop before `judge-story`: `ModelGuard.alone` refuses a second
loaded model, so unload the embedder first.

**Two strings are unverified** (no `lms` command was run while this was built): the name `lms load` takes for the
embedder, and the `identifier` that `lms ps --json` then reports. `ModelGuard.has` and the `/v1/embeddings` request
both use `Recall.model` (`text-embedding-nomic-embed-text-v1.5`) and match the identifier exactly. So step 0 begins
by reading them. If the identifier differs, unload it and load it again under that name (`lms load --help` shows
the flag; `--identifier` in current builds): a `--recall` command otherwise stops with "is not loaded".

```
# Step 0: the embedder, alone questions first
lms ls                                                       # the embedder's key as LM Studio lists it
lms load text-embedding-nomic-embed-text-v1.5 --gpu off      # CPU first: no VRAM (use the key from lms ls)
lms ps --json                                                # its "identifier" must be text-embedding-nomic-embed-text-v1.5
pwsh -File scripts/dev.ps1 status                            # VRAM against 30.5 GB; Gemma still 12288 / parallel 1
dotnet build src/RPGGen.Eval -o .run/eval-recall
E = dotnet .run/eval-recall/RPGGen.Eval.dll
L = <the folder of 20261210-154227-long-chron>               # in the chronicle session's worktree, evals/runs

E recall L --floors --label rc-floors                        # wire check (768 numbers), the floor table, seconds per call
E recall L --lexical --floors --label rc-floors-lexical      # the baseline (no LM Studio)
#   pick Recall.defaults.Floor from the table; a change is its own commit
E play                                                       # Gemma's seconds per page with the embedder loaded
#   against the same command with the embedder unloaded (Holly: a second loaded model slowed prompt reads 6x)
#   if the CPU embedder is slow (recall p95 above 0.3 s): lms unload it, load it without --gpu off, read VRAM again

# Step 1: the quiz, paired on the saved stories
E quiz L --label rc-quiz-plain
E quiz L --recall --label rc-quiz-recall

# Step 2: stories, arms interleaved, one build
E run long --seeds 2 --label rc-long-head
E run long --seeds 2 --label rc-long-new --recall
E quiz <rc-long-new> --label rc-quiz-new-plain
E quiz <rc-long-new> --recall --label rc-quiz-new-recall
E recall <rc-long-new> --label rc-read                       # the sections for the hand read
E run dev --seeds 3 --label rc-dev-head
E run dev --seeds 3 --label rc-dev-new --recall

lms unload text-embedding-nomic-embed-text-v1.5
```

If LM Studio refuses the OpenAI client's `encoding_format: "base64"`, step 0 fails at the wire check. The fallback
is a hand-written `IEmbeddingGenerator` over raw HTTP asking for floats (as `Llm.firstWordOdds` goes around the
framework). The client itself reads both forms (checked against a stub, 10 Dec).

No cassette needs a new recording: with the switch off no request changes.

## 12. As built (10 Dec)

| Part | Where |
|---|---|
| Memories, candidates, ranking, budget, the section | `Engine/Recall.fs` (`batch`, `candidates`, `rank`, `pick`, `section`, `defaults`) |
| Embedder | `Recall.embedder` (the OpenAI client's `IEmbeddingGenerator`, over the engine's `HttpClient`); `Recall.lexical` (word-hash stand-in, no model) |
| The two steps | `Recall.remember` (a page's memories, one request a page), `Recall.recall` (the query alone, then rank and pick) |
| Memo | `Recall.Shelf`; on disk `Engine/Store.fs` (`memory.jsonl`, `Store.shelf`, `memo`, `appendMemo`); in memory `Recall.inMemory` |
| The turn | `Engine/Pipeline.fs` (`Engine.Recall`, the `recall` span, `resolveWith`'s `recalled`, the `recall*` timings) |
| Server | `--recall on`, `Backend.liveWith`, `Server/Memories.fs`, `Pictures.withRememberer` |
| Eval | `run ... --recall`, `quiz ... --recall` (`Quiz.storyFor`), `recall <run>` (`Eval/RecallEval.fs`), `Metrics.recallMarks`, `ModelGuard.has` |
| Tests | `RecallTests`, `RecallTurnTests` (Engine); `RecallEvalTests` (Eval); `MemoriesTests`, `SettingsTests` (Server) |

Departures from sections 1 to 11: none. One note: a page's own last line. The page just before the one being written
may be at the latest chronicle entry's page (an entry is written after its page), so its beat can be recalled on the
very next turn. That is by the rule (its summary line has left the slice), and the saved run shows it happening.

## 13. Offline evidence (10 Dec, no model called)

- **The switch off changes nothing.** `Prompts.fs`, `Schema.fs` and Core are untouched. `RPGGen.Eval dump` (slice,
  schemas, the four fixtures) is byte-identical to the branch's base 4bfaa77 (`diff -r`, empty). The compass and
  skirmish cassettes replay with no new recording.
- **The switch on, with nothing to recall, changes nothing.** The whole compass story replays from its cassette
  with `Engine.Recall` set (six pages, no chronicle entry), and the embedder gets no request (`RecallTurnTests`).
- **Only the Resolver reads the section.** One turn is played twice against the compass recordings (a fake model
  that answers by agent), with the switch off and on, on a story with a chronicle entry and a notebook full of
  secrets. The Interpreter's, Narrator's, object copier's and roll check's request bodies are byte-identical; every
  Resolver request has the section with the switch on and none has it off; no request and no embedded text holds a
  secret, clue, agenda, clock step or scene question (`RecallTurnTests`, `RecallTests`).
- **Failure costs nothing.** With an embedder that throws, the turn is written, the Resolver's request has no
  section and `recallfailed` is 1; on the server the page is stored and the reason logged (`MemoriesTests`).
- **Cassettes.** Embedding requests recorded through `Cassette.Handler` replay with the embedder unreachable: the
  same vectors, the same section, the same scores (`RecallTests`).
- **Wire.** The OpenAI client sends `{"input":[...],"model":"text-embedding-nomic-embed-text-v1.5",
  "encoding_format":"base64"}` to `/v1/embeddings` and reads back both a float array and base64
  (`spikes/phase6/recall_offline.fsx wire`, against a stub). Whether LM Studio accepts `encoding_format` is GPU step 0.
- **Sizes** (section 1): `spikes/phase6/recall_offline.fsx sizes` over `20261210-154227-long-chron`.
- **Word-hash baseline** (`recall <long-chron> --lexical --floors`, run `20261210-212303-rc-lexical`): 107 turn
  pages, 67 with a candidate (none before a story's first chronicle entry). At floor 0.5: something recalled on 6
  of 67 pages, 11 items, 3,544 characters (about 320 an item); `EvidenceRecalled` 27/50 (54%): `Visited` 27/42,
  `AppearedFirst` 0/4, `ReachedFirst` 0/4. At floor 0.3: 56 of 67 pages, 191 items, `EvidenceRecalled` 32/50 (64%).
  Word-hash scores are not nomic's: the table shows the tooling works and gives nomic a baseline to beat. It says
  nothing about where nomic's floor should be.
- **Not measured:** everything that needs the embedder or Gemma. The floor (0.5), the section's wording, the effect
  on the quiz and on stories, the embedder's seconds per call and its effect on Gemma's speed are all unmeasured.

## 14. The GPU gate (12 Dec, v2 ba00d1f, one build `.run/eval-recall`)

Step 0. `lms ps --json` reports the embedder's identifier as `text-embedding-nomic-embed-text-v1.5` (matches
`Recall.model`; loaded `--gpu off`, 0.08 GB, context 2048). LM Studio accepts the client's `encoding_format`. VRAM
21.6 GB with Gemma (play mode) and the embedder. Gemma's page seconds are the same with the embedder loaded
(`play`: 8.9, 5.9, 4.4, 4.6, 5.3 s) and unloaded (6.5, 5.8, 4.8, 6.8, 4.6 s).

| Mark (section 10) | Head | Recall | Verdict |
|---|---|---|---|
| `EvidenceRecalled` All (`20261212-203116-rc-floors`; word-hash `-203145-rc-floors-lexical`) | word-hash 27/50 | nomic 41/50 (Any 47/50) | pass |
| Quiz from page 8, saved stories (`-203319-rc-quiz-plain`, `-203331-rc-quiz-recall`) | 40/50 | 38/50 | pass (within 5 points) |
| Quiz from page 8, new long run (`-210554`, `-210605`) | 36/49 | 35/49 | pass |
| Long `TurnFailures`, invariants (`-203346-rc-long-head`, `-205009-rc-long-new`) | 0, none | 0, none | pass |
| Long `OpRejectionFirst`, `RepairRate` | 39/204, 37/126 | 24/165, 24/112 | pass |
| Long `GameWords`, `LengthOk`, `Recreations` | 0, 124/126, 0 | 0, 109/112, 0 | pass |
| Long `StuckPages`, `Stalls` | 36/126, 2 | 39/112, 5 | borderline (head runs 2 to 4 stalls) |
| Long `RepetitionAcross` | 3.2% | 4.0% | **fail** (other chronicle-arm head runs 3.2%, 3.2%) |
| Long narration 4-grams found in pages more than 3 back (hand script) | 3.0% | 4.1% | **fail** (head band 3.0 to 3.6%; 5 of 6 paired stories higher) |
| Dev (`-210624-rc-dev-head`, `-213308-rc-dev-new`): failures, invariants, rejection, repair, stuck, stalls, repetition | 0, none, 39/455, 39/287, 33, 2, 1.7% | 0, none, 46/485, 46/287, 33, 0, 1.6% | pass |
| Recall counts (long): `Recalled` of `WithCandidates`, `Failures` | | 74/74, 0 (dev 119/119, 0) | pass |
| Turn p50 at most 0.3 s above head | long 5.91 s, dev 5.04 s | long 5.56 s, dev 5.38 s | dev +0.34 s: **marginal fail** (Resolve p50 +0.10 s; `recall` p50 0.007 s, p95 0.010 s) |

**The floor is inert for nomic.** Every turn query's top four score 0.70 to 0.94 (median 0.88), so floor 0.5 drops
nothing and the four-item budget decides. Evidence is flat from floor 0.3 to 0.55. `Recall.defaults.Floor` stays 0.5.

**Hand read** (first 20 sections of `-210622-rc-read`). Every item is about the scene, and no page contradicts one.
But the picks are mostly the pages just dropped from the slice, which the latest chronicle entry already covers, and
the same three or four come back turn after turn. In bell-long s2 (pages 8 to 13) the recalled "slipped on the wet
marble" beats are followed by more slipping, which fits the repetition rise.

**Verdict: the switch stays off.** Retrieval finds the evidence (41/50) but does not help the quiz, and on the long
set it raises reuse of old prose. Candidate next steps, each its own A/B: a floor near 0.85 (or relative to the best
score), leaving out pages the latest entry covers, or a diversity rule against recalling the same pages each turn.

## 15. The retry (Ryan, 12 Dec: "Yes, try again"); arms and marks written before any run

**What changes** (all behind `--recall`; off changes nothing):

1. **Not what the latest chronicle entry tells.** `candidates` leaves out the pages the latest entry covers (its
   `From` to its page) and that entry's own account. Earlier pages and earlier entries stay. So nothing is recalled
   before the second entry: on the long set from about page 17, and on dev (one entry) almost never.
2. **Not what the last turn recalled.** `recallTurn` leaves out the pages recalled on the latest `Rest` earlier turns
   (1), and notes what this turn recalled (`Recent`, kept in memory per story; an entry is noted by its page, so that
   page's record rests too). Questions (the quiz, `recall <run>`'s evidence) use `recall`: nothing rests or is noted.
3. **A floor relative to the closest.** `Margin` 0.05: a memory more than 0.05 under the best score is not recalled
   (the fixed floor 0.5 stays under it). Section 14: nomic's top four sit between 0.70 and 0.94, so the fixed floor
   dropped nothing; the hand read saw the 0.73 to 0.76 "The story began" line picked beside 0.93s.

**The mark to beat is reuse of old prose.** It is measured by `FarReuse` (new, own commit 2c65858, on v2 0270c9f: phrases found on
pages more than 3 back) and `RepetitionAcross`. `rescore` of the saved runs gives the band (only three head runs):

| Long runs (chronicle on) | FarReuse | RepetitionAcross |
|---|---|---|
| `20261210-154227-long-chron` | 2.53% | 3.17% |
| `20261212-182756-nb-long-head` | 2.72% | 3.24% |
| `20261212-203346-rc-long-head` | 2.53% | 3.17% |
| `20261212-205009-rc-long-new` (first recall arm, failed) | 3.10% | 3.99% |

Dev: head 1.24% / 1.71%, the first recall arm 1.20% / 1.62%.

**Arms:** head (switch off) against new (`--recall`), one build, interleaved as in section 11: `run long --seeds 2`
both arms, `quiz <new long> ` plain and `--recall`, `recall <new long> --label rc2-read`, then `run dev --seeds 3`
both arms. Embedder loaded `--gpu off` as before.

**Marks:**

- **Reuse (pass/fail).** Long: `FarReuse` new at most head + 0.3 points and at most 2.8%; `RepetitionAcross` new at
  most head + 0.3 points and at most 3.5%. Dev: both at most head + 0.3 points.
- **Guards.** `TurnFailures` 0 and no invariant violations; `OpRejectionFirst`, `RepairRate`, `GameWords`,
  `LengthOk` inside head's interval; `Recreations` no higher; long `Stalls` at most 4 (head runs 2 to 4).
- **It acts.** Long: `Recalled` at least a third of `WithCandidates`, `Failures` 0. If long `WithCandidates` is
  under 15 pages, the arm acted too rarely to give a verdict on reuse, and that is the result.
- **Quiz** on the new long run, from page 8, `--recall` against plain: within 5 points.
- **Hand read** of the first 20 recalled sections (`rc2-read`): no page recalled on two turns running; each item
  about the action; does the page keep to it or contradict it.
- **Report only:** turn p50 (Ryan, 12 Dec: a few seconds do not matter), `recall` seconds, `EvidenceRecalled`
  (expected to fall: evidence under the latest entry is no longer a candidate by design; the table ignores the
  margin and the rest, so it stays an upper bound).

## 16. The retry's gate (13 Dec, branch 2acc8a0 on v2 6ed3779, one build `.run/eval-rc2`)

Gemma in play mode (12288 / parallel 1) and the embedder `--gpu off`, 19.3 GB. A first attempt stopped when the
machine was shut down overnight; its partial head folder is renamed `20261213-004701-rc2-long-head-PARTIAL-shutdown`
and not counted. Runs: long `20261213-105811-rc2-long-head` / `-111436-rc2-long-new`, quiz `-113120-rc2-quiz-plain`
/ `-113132-rc2-quiz-recall`, hand read `-113146-rc2-read`, dev `-113148-rc2-dev-head` / `-115821-rc2-dev-new`.

| Mark (section 15) | Head | Recall | Verdict |
|---|---|---|---|
| Long `FarReuse` (at most head + 0.3 points and at most 2.8%) | 2.78% (351/12608) | 2.82% (448/15891) | **fail on the cap** by 0.02 points; +0.04 points on head passes |
| Long `RepetitionAcross` (at most head + 0.3 points and at most 3.5%) | 3.52% (537/15240) | 3.54% (654/18487) | **fail on the cap** by 0.04 points; +0.01 points on head passes |
| Dev `FarReuse`, `RepetitionAcross` (at most head + 0.3 points) | 1.31%, 1.84% | 1.40%, 1.91% | pass, but nothing was recalled on dev (below) |
| Long `TurnFailures`, invariants | 0, none | 0, none | pass |
| Long `OpRejectionFirst` (inside head's interval) | 28/190 = 14.7% (10.4-20.5%) | 53/207 = 25.6% | **fail** (first gate the other way: 19% head, 15% recall) |
| Long `RepairRate` (inside head's interval) | 28/108 = 25.9% (18.6-34.9%) | 46/129 = 35.7% | **fail** (just outside) |
| Long `GameWords`, `LengthOk`, `Recreations` | 0, 105/108, 0 | 0, 124/129, 0 | pass |
| Long `Stalls` (at most 4) | 2 | 5 | **fail** (5 again, as in the first gate) |
| Dev guards: failures, invariants, rejection, repair, length, stalls | 0, none, 52/476, 51/288, 277/288, 0 | 0, none, 47/481, 47/280, 274/280, 0 | pass (`LengthOk` 0.97857 is a hair over head's upper bound 0.97854, on the good side) |
| It acts (long): `Recalled` of `WithCandidates`, `Failures` | | 48/48 of 129 turn pages, 0 | pass (48 at least 15) |
| Quiz from page 8, new long run (within 5 points) | 43/48 | 43/48 | pass (overall 48/53 both) |
| Hand read: no page recalled on two turns running | | 0 of 48 sections | pass, but see below |
| Report only: whole-page p50 | long 5.7 s, dev 5.1 s | long 5.9 s, dev 4.9 s | |
| Report only: `recall` seconds; `EvidenceRecalled` All | | p50 0.007 s, p95 0.009 s; 20/48 (was 41/50) | |

**This head sits above the band section 15 measured** (2.53 to 2.72% and 3.17 to 3.24%): head is just under the
`FarReuse` cap (2.78%) and over the `RepetitionAcross` cap (3.52%). Recall's rise over its paired head is now small (+0.04 and +0.01 points, against +1.1 and +0.8 in the first
gate), but per story it is still higher in 4 of 6 (bell s1 head is a short story: 553 phrases). As written, the
reuse mark fails, and three guards fail. Rejection and repair moved the other way in the first gate, so they may be
noise, but the marks do not allow for that. A noise figure: dev recalled nothing (below), so dev new against dev head
is head against head, and it moved +0.09 points on `FarReuse` and +0.07 on `RepetitionAcross`, more than the long
arm's recall delta.

**Dev did not exercise recall at all:** `WithCandidates` 0 on 280 turn pages. Dev stories hold one chronicle entry,
and the latest entry's pages are now left out, so dev is a second head arm here.

**Hand read.** Pick lists of all 48 sections (a script over `rc2-read/recall.jsonl`): the rest works as built, and
no page comes back on the next turn. But with `Rest` 1 the picks alternate between two sets, turn after turn: 32 of
48 sections share a page with the section two turns back (compass-long s1 pages 16 to 23: pages 1-4, then 5-7, then
1-4 ...). The candidates are only the first entry's eight pages until a third entry exists, so the pool is small and
the query barely steers it. The first 20 sections (bell-long s1 p21-24, s2 p16-24, compass-long s1 p16-23) read
against the pages `-111436-rc2-long-new` wrote: 1 is about the action (bell s1 p24: the mace and the butcher's first
blows, recalled as the fight resumes); 8 are close in kind (compass s1: Mira slipping on wet shale and Bram's rope,
recalled while he holds her above the sludge); 11 are not (the canal-steps pages beside a fight with the Slasher or
the shadow, or a search of the Fisherman's Hearth; bell s1 p23 recalls pages 2, 5 and 6 at 0.69 to 0.70). No page
contradicts an item, and none brings a recalled scene back (no canal or bell words on bell s2 pages 20 to 24).

**Verdict: the switch stays off.** As written, the gate fails: both reuse caps, by 0.02 and 0.04 points (head is
over one of them too), and three long guards (rejection, repair, stalls). Against its paired head, reuse no longer
rises. Over two gates, retrieval finds the evidence but does not move the quiz (equal both times). With the latest
entry's pages left out, what is left to recall in a 24-turn story is the opening pages, and most of them are not
about the action.
