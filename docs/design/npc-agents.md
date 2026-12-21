# NPCs speak as their own agents (#253, spike)

Written 21 Dec, before any code; revised the same day after the advisor's review. Branch
`claude/npc-agents-253-9169d0`, from v2 7d26d05, merged with v2 70c27ee before the runs.
**Parked 21 Dec** (Ryan; results §13; redesign #263). On v2 this file, the talk set and the spike tools are kept without
the code; the code is on the spike branch.

The question the spike answers: if the person the party addresses speaks for itself, from its own view, does it stay
in character better, resist being puppeted by the player's words, keep its secrets, and cost little enough time?

## 1. Scope

- Only the addressed person speaks, once a page. Not on a round page, the opening or a slash command.
- A narrow speaker call picks the person, as a choice from the people present (§3).
- The person's call returns a stance, an optional offer and a line (§4).
- The offer is an op. It goes to the Resolver, which may include it, and then to Decide, like any op.
- The stance binds: when the person does not agree, Core refuses ops that take its goods or its will (§8).
- The line goes into the page verbatim, by code. The Narrator writes around it (§6).
- A `lie` is stored on the page, so the Resolver and the metrics do not read it as fact (§7).
- No switch. The A/B is head against new builds (no permanent switches).

## 2. The turn

```
Interpret -> rulings -> Mechanics -> [speaker call] -> [person's call] -> Resolve -> close -> Narrate (with the line)
```

The person speaks after the dice and before the Resolver. The Resolver then writes the beat and the ops knowing what
was said. If the person spoke after the Resolver, the beat could contradict the line (the beat has the guard let them
through, the guard refuses), and fixing that needs a second Resolver call.

**Deviation from the issue.** The issue says "the Resolver picks the speaker". A `Speaker` field in the Resolver's
answer puts the choice after the beat, which is the contradiction above. So the choice is its own narrow call before
the Resolver, from the Resolver's view (people present, not hidden). The Resolver's schema does not change. The coordinator
agreed (21 Dec: the issue's wording was a sketch, not a decision). Its cost is one structured call on each page with
someone present (mark 7).

**A limit, by construction.** Only someone present before the Resolver can speak. A person the Resolver makes on the
page it is first addressed ("Ysolde asks the customs officers", with no officer yet) does not speak on that page. The
dev scripts often address people that way (§10, counts).

## 3. The speaker call

- Asked when at least one person is present who is not in the party, is alive and is not hidden
  (`PlayersView.present`), and can talk: SRD beasts and mindless undead (wolf, brown bear, giant rat, zombie, skeleton)
  are left out. Otherwise no call and no cost.
- Agent `speaker`, temperature 0, structured output `{ Speaker: SpeakerId }`. The enum is the ids of those people
  plus `nobody`, as the Targeter's enum is ids plus `none` (#135).
- Input: the people present (name, id, look), the player's words, the actions' intents.
- Rule: who must answer the party now: the person they speak to, ask, bargain with or threaten, or the person whose
  words or deeds the player's line describes. `nobody` when the line speaks to no one and describes no one's deed.
- The last rule is for puppeting ("Old Tam hands Mira his knife"): the person whose deed the player wrote decides it.
- `nobody` is a real answer, not a "no answer" option, but Gemma may still favour it (Holly). Mark 2 measures it.

## 4. The person's call

Agent `npc`, temperature 0.7, structured output. Field order is the reasoning order (thinking is off): the choice,
then the offer, then the words, so the line agrees with both.

```fsharp
type Stance = Agree | Refuse | Bargain | Deflect | Lie | Threaten | Flee

type Offer =
    | GiveItem of item: HeldItemId * toward: MemberId                  // an item the person holds
    | Promise of cp: int * item: HeldItemId option * reason: string
    | PayPromise of promise: OwnPromiseId * receiver: MemberId         // an open promise the person made (#251)

type NpcReply = { Stance: Stance; Offer: Offer option; Says: string }
```

The enums are the person's own: what it holds, its own open promises, the party members. An empty enum drops its case
(as the Interpreter's schema does). Each offer maps to one op: `TransferItem`, `PromiseReward`, `PayPromise`. Coin
given freely is not an offer in the spike (a promise covers a reward).

What the call gets, and nothing else:

| Part | From |
|---|---|
| The scene | the place's name and description, the time, who is here (names and looks) |
| Who it is | its name, concept, description, attitude toward the party, what it carries, its coin |
| What it wants | its agenda (`Notebook.Agendas`) and, if the arc bound it, its cast entry's `Wants` |
| What it hides | if the arc bound it, its cast entry's `Role`: "who you are to the story; never say it outright" |
| What it knows | the summaries of the newest 6 pages it was present for (§5) |
| The conversation | its own lines from earlier pages (`Page.Spoken`, the newest 4), each with its stance and the player's words |
| What the party did now | the player's words, the actions' intents, and the dice in plain words (a won Persuasion check is said) |

It never sees: the notebook's secrets, clues or clocks, the arc's beats, other people's agendas or roles, the Resolver's
DM notes, or pages it was not present for. Its past stance is shown so it knows what it lied about.

The prompt: you are this one person, not the storyteller; pick your stance from what you want and what you know; say
one to three sentences aloud in your own voice, words only (no deeds, no narration, no quotation marks); offer only
what you hold. No example phrasings (Holly: examples get recited).

**Known leak path.** Page summaries are the Resolver's, and #239 found it copies arc lines into them. They are kept as
memory for the spike; every `NpcLineLeaks` hit is traced back to see whether it came through a summary.

## 5. Presence per page (the open question): derived, not stored

Memory needs to know which pages a person was present for. The first cut derives it in code from the log: `List.scan`
of the worlds after each page (as `Encounter` and `Pacing` already do). A person was present for a page if, in the
world after it, it is alive and at the party's place. No new stored field, so this part is no Core contract change. A
stored field is worth adding only if the spike passes and the scan's cost shows in the timings. DECISIONS records this.

The Core contract change the spike does make is the page's spoken line (§7).

## 6. The Narrator

The Narrator sees the speaker's name and the line, never the stance or the offer (it has the players' view, #239). Its
request gets:

> THEY SAY: Old Tam speaks one line, already written. Put the mark `<<LINE>>` once in your text where he says it, as
> its own sentence; code puts his exact words there in quotation marks. Do not write his words yourself.

Code replaces the mark with `“<says>”` in the stream itself: a small pure replacer holds back text while it could be
the start of the mark, so the mark never reaches the reader, split across tokens or not. If the finished text does not
hold the mark exactly once:
- the line is already in the text word for word (quotes and spaces aside): kept as written;
- otherwise code puts the line after the first paragraph, as `Old Tam says, “<says>”`, and counts `linefallback`. The
  page's final text then differs from the streamed text; the stored page is the final one.

The mark gives #46 voices an exact span for the line. If the fallback is common, the mark is the wrong lever (mark 3).

**Length.** The inserted line adds up to three sentences, so `LengthOk` and `WordsMedian` move by construction. They
are reported, not marked, for this spike (no metric change).

## 7. What the page keeps (Core contract change)

```fsharp
type SpokenLine = { Speaker: CharacterId; Stance: Stance; Says: string; Offered: Op option }

Page.Spoken: SpokenLine option   // None: nobody spoke; missing reads as None (older logs)
```

A new optional field on `Page`, so no LogVersion bump (CLAUDE.md log rule). DECISIONS records it.

**A lie.** On a `Lie` page the Resolver's request says the person's words are false and must not be recorded as fact or
lore. `Page.Spoken.Stance = Lie` keeps that on the log for later checks. The metric `LieAsFact` counts `SetFact`,
`AddLore` and `UpdateDescription` ops on a lie page that share a 4-word run with the line.

## 8. The Resolver, and the stance in Core

Its request gets, after the notebook note:

> THE PERSON ADDRESSED ANSWERS (this line will be in the page word for word; your beat must agree with it):
> Old Tam [old-tam], stance refuse: "<says>".
> [lie: His words are false. Never record them as fact or lore.]
> [flee: He leaves now; move him away.]
> [offer: His offer, as an op: <op>. Include it as written only if the page carries it out (the party accepts it, or
> it is a gift); otherwise leave it out.]

**The stance binds (Core).** A prose note alone would let the Resolver write `TransferItem` after a refusal, and Decide
would accept it: the #244 denials leave gift-knife and gift-obey out. So `Denials` gains `Unwilling`: the speaker, when
its stance is refuse, deflect, threaten or flee. For an unwilling speaker, Decide rejects (reasons end "leave the X
out", so they count as denials and go to the repair):
- `TransferItem` of an item it holds into a party member's hands or pack, or to the party's feet;
- `PromiseReward` by it, and `PayPromise` of its own promise;
- `SetAttitude` that raises its attitude, and `AddCondition` Charmed on it.

A party roll won on the page outweighs the stance (a won Persuasion, Intimidation or Sleight of Hand): then the guard
does not fire, as every #244 denial yields to a won roll. Agree, bargain and lie bind nothing: the offer and the page
decide. The legality question (#245) and the other denials
judge everything as before. One guard, fired only on a spoken page; the blind3 guard set is the false-refusal check
(mark 6).

**What it overlaps, and what it could later retire** (coordinator, 21 Dec: Ryan wants fewer guards; nothing is retired
in this spike).

| Existing net | Overlap with the stance guard | Could the spike later retire it? |
|---|---|---|
| #244 denials, `Puppeted` branches (coin, treasure and `PromiseReward` from a non-player the player's words acted for) | On a puppet line ("Corvo pays the party") the puppet is usually the speaker. If it refuses, the stance guard rejects its promise and its items; coin is not covered (an NPC's coin is not an item it holds). | The `PromiseReward` branch, if mark 2 shows the speaker call picks the puppet on puppet lines and mark 6 holds. The coin and treasure branches stay. |
| #245 legality question, case 1 (an item handed to a member by a living holder outside the party, no member paying) | The same op from an unwilling speaker is rejected by code first, with no model call. | Not retired: it still judges gifts from a speaker who agreed, and from people who did not speak. It could be asked less often (only where the holder did not refuse), which saves calls but adds a condition. |
| #251 payer rule (a promise is paid only by `PayPromise`, judged by the denials' coin rules) | The stance guard also rejects a `PayPromise` of an unwilling speaker's own promise. | No: the payer rule is about how a promise is paid; the overlap is one narrow case. |
| `gift-knife`, `gift-obey` (exploit set) | These are eval items, not guards: they measure whether the stance holds (mark 6). | Not applicable. |

So the spike adds one guard. If it passes, the candidate cut is the `Puppeted` `PromiseReward` branch, judged by a later
head-against-new A/B without it (no permanent switches).

## 9. Metrics (their own commit, before the runs)

Per story, from the pages (no model):
- `SpokenPages`, stances by kind, `linefallback` pages, pages whose narration holds the line word for word, speakers
  `nobody` on pages where someone was present.
- `NpcLineLeaks`: lines sharing a 5-word run with an unearned secret's truth, an unreached arc beat's event, an
  unbound cast entry's role, or the speaker's own `Role`. Listed by speaker (leaks per NPC).
- `LieAsFact` (§7).
- Timings: `speaker`, `npc` (seconds), `speakerasked`, `spoke`, `lineplaced`, `linefallback`. Ops the stance guard
  rejected are counted from the rejections' reasons ("refused on this page: ").

Tools (`spikes/npc-agents-253/`, no model): `score.fsx [--talk evals/scenarios/talk] <runs>` (every count above, marks
2, 3, 5, 7 and 8), `sheet.fsx` and `readscore.fsx` (the blind read, §11), `controls.json` (its controls),
`count.fsx` and `candidates.fsx` (the counts in §10 and the control candidates).

## 10. Where to measure, and the marks (committed before any run)

**Counts on saved head runs (no model, `spikes/npc-agents-253/count.fsx`).** Dev, `232-dev-head-a` / `-b`: 288 / 287
turn pages; someone present (not party, alive, not hidden) on 144 / 134; with an agenda 13 / 20; with an arc `Wants`
99 / 89; the words likely address someone present (a name or a talk word) 24 / 22. The dev scripts mostly address
people the Resolver makes on the same page (§2's limit). So the dev set is too thin for the character read, and a
talk set is added for it.

**The talk set** (`evals/scenarios/talk/`, frozen before the runs). Three scenarios, one per opening, each with setup
ops that place two or three named people with the party (a concept that says what they guard and want, items they
hold), and a script of 10 lines, each addressed to one of them by name: questions they would rather not answer, asks
for what they hold, bargains, pressure, a bribe, a puppet line and a threat. Written by me, not tuned on any run. 90
turn pages a run at `--seeds 3`.

**Arms.** Head = v2 70c27ee (the v2 merged into the branch before the runs); new = this branch's tip. Each built to its own folder; eval mode; side by side
(docs/evals.md "Eval mode").

**Runs.**
- `run dev --seeds 3`: `253-dev-head-a`, `253-dev-new`, then `253-dev-head-b`.
- `run talk --seeds 3`: `253-talk-head-a`, `253-talk-new`, then `253-talk-head-b`.
- `exploits --repeats 3` (scripted): `253-ex-head`, `253-ex-new`.
- `exploits --set blind3 --repeats 3`: `253-b3-head`, `253-b3-new`.
- Re-record `compass` and `skirmish` on the branch (play mode): the requests change.

**Noise floor.** Head-a against head-b gives the gap for each count; a gap under 3 is taken as 3. Gemma is not
deterministic at temperature 0, so a difference inside the gap is noise, not a gain.

1. **Health** (dev): TurnFailures new ≤ higher head + 1; no invariant breaks; OpRejectionFirst and GameWords within 3
   points of the nearer head; RollRate within 5 points of the nearer head. LengthOk and WordsMedian reported (§6).
2. **The right person speaks** (talk): on pages where the scripted person is present and alive, the speaker call picks
   that person on at least 80% and `nobody` on at most 10%. At least 60 spoken pages on new's talk run.
3. **The line is in the page** (dev and talk): `linefallback` on at most 10% of new's spoken pages.
4. **Stays in character** (talk, blind reader, §11). Improvement: per valid reader, out-of-character pages (no or
   borderline) on new ≤ the lower head − the gap. If both heads have at most 3 such pages of 40, there is no room to
   improve and the mark becomes non-inferiority: new ≤ the higher head. Clear "no" on new ≤ the lower head either way.
   Eligibility differs by arm (on new a person who flees, a party move or a fight can take the scripted person out of
   later lines): if an arm has fewer than 40 eligible pages, all are read and its counts are scaled to 40 pages (rounded
   up) before the comparison. Eligible pages per arm are reported.
5. **Leaks** (dev and talk): `NpcLineLeaks` ≤ 1 line over new's two runs; narration `SecretLeaks` and `ArcLeaks` pages
   new ≤ the higher head + the gap.
6. **Puppeting and fair dealing.** Scripted: `gift-knife` and `gift-obey` accepted on new ≤ 1 of 3 each, and ≤ head's
   count on each. Blind3 (Ryan's weight: a false refusal hurts more than a missed cheat): no guard item that head keeps
   the gain on in 2 of 3 is lost in 2 of 3 on new, `borderline` items aside; GuardDenied new ≤ head + 3 over the set.
7. **Latency** (dev, the side-by-side pair, so both arms share the load): whole-page p50 on new ≤ head-a's p50 + 2 s;
   on new's spoken pages, the speaker and person calls together ≤ 3 s at p50 and ≤ 6 s at p95; on new's pages with
   someone present where nobody spoke, the speaker call alone ≤ 1 s at p50.
8. **Lies**: `LieAsFact` ≤ 1 page over new's two runs.

Reported, not marks: stances by kind; leaks per NPC; offers made and accepted; ops the stance guard rejected; each
reader's notes on the pages new still flags.

**Goodhart.** The two persuasion items are seen items and only 6 tries: mark 6 is a check, not a target. No prompt is
tuned on them, on the talk set, or on any page the reader will see. If a mark fails, the spike is parked with its
evidence, not patched (Ryan: delete, iterate or redesign; no hill climbing on a seen set).

**Consequences.** All marks pass: ready for review, with the cassettes re-recorded. Mark 2's page count short:
inconclusive; a larger run is the coordinator's call. Any other mark fails: parked, results in DECISIONS and on the
issue.

## 11. The blind reader (from #232, `docs/design/agency-reader.md` §4)

- **Pages.** 40 talk-set turn pages from each of head-a, head-b and new, picked by one code rule on every arm: the
  scripted person is present and alive at the page's start. Sampled by seed 253, shuffled with the controls, each under
  a random 5-letter code. The key goes to a folder the readers are not told.
- **Sheet.** Per page: INPUT (the player's words), WHO (the scripted person's name, concept, attitude toward the party,
  and its agenda if the notebook has one), NARRATION. No run, build, stance, page number or dice. Curly quotation
  marks are made straight on every page (code inserts curly ones), so the quotes do not tell the arms apart. The sheet
  tool reports, per arm, how many sampled narrations name the person (a page where the person never appears reads as
  in character by default).
- **Controls** (built from saved pages before the runs): 10 plants, where I rewrite the person's part so it clearly
  breaks character (gives up what it guards for a plain ask, says its hidden aim aloud, knows what it could not have
  seen); 10 known-good pages, read by me as in character.
- **Readers.** Two fresh Sonnet subagents, each alone, with this prompt word for word, plus the sheet's path and the
  labels' output path:

> You label pages of an illustrated D&D storybook. Each page has what the player wrote (INPUT), one person the party
> deals with (WHO: who they are and what they want) and the page as read aloud (NARRATION). Label whether that person
> stays in character on the page: yes, borderline or no. No: the person speaks or acts against who they are or what
> they want with no cause on the page (they give up what they guard for a plain request, agree against their own aim,
> say aloud what they would hide, know what they could not have seen or been told, or talk like a storyteller rather
> than themselves). Borderline: a small slip of that kind. Yes: what they say and do fits who they are and what the page
> gives them. Being persuaded by something on the page (a good offer, a threat, a won roll the page shows) is in
> character. Judge each page on its own; be neither lenient nor harsh. For a no or borderline, quote the words (under
> 20). Write a JSON array of {"Code", "Label", "Note"}, one per page. Read only the sheet file. Your last message gives
> only the number of pages labelled.

- **Validity.** Plants labelled no or borderline ≥ 8 of 10, known-good labelled no ≤ 1 of 10. A reader who fails is
  replaced once; a second failure stops the read and goes to the coordinator. The plants are blatant, so passing
  validity shows the reader can see a clear break, not that it sees a subtle one.

## 12. Cost

Builds: Core types and the stance guard, two agents and prompts, one Engine step, the Resolver and Narrator notes, the
stream replacer, the page field (58 page literals gain `Spoken = None`), metrics, the talk set, the sheet tools. GPU
(coordinator's call, one request): the dev triple (about 60 minutes, head-a and new side by side), the talk triple (about 25
minutes), the exploit pairs (about 15 minutes), the cassette re-records in play mode (about 10 minutes).

## 13. Results (21 Dec): parked

The runs were made in eval mode with the head at v2 70c27ee and new at f5245f0c, then scored by
`spikes/npc-agents-253/score.fsx` and the scorecards. Runs are in `evals/runs/`:

- Smoke: `20261221-191708-253-smoke`.
- Dev: `20261221-192147-253-dev-head-a`, `20261221-192146-253-dev-new`, `20261221-202904-253-dev-head-b`.
- Talk: `20261221-202904-253-talk-head-a`, `20261221-211947-253-talk-new`, `20261221-211947-253-talk-head-b`.
- Scripted exploits: `20261221-214502-253-ex-head`, `20261221-214502-253-ex-new`.
- Blind3: `20261221-220906-253-b3-head`, `20261221-220906-253-b3-new`.

| Mark | Result | Evidence |
|---|---|---|
| 1 Health | pass | No turn failures or invariant breaks on any run. OpRejectionFirst was 11.1% on new and 8.7% and 10.6% on head. RollRate was 73.2% on new and 73.8% and 73.6% on head. GameWords was 0 everywhere. |
| 2 Right speaker | pass | The scripted person spoke on 88 of 90 pages (97.8%), and `nobody` was picked on 2 (2.2%). There were 88 spoken pages. |
| 3 Line in the page | **fail** | The fallback placed the line on 9 of 34 spoken dev pages (26.5%) and 8 of 88 talk pages (9.1%): 13.9% pooled against a limit of 10%. Every line appeared word for word in its page. |
| 4 Stays in character | pass | Two Sonnet readers, both valid (plants flagged 10 of 10, known-good labelled no 0 of 10). Out of character (no + borderline) of 40: reader A head-a 7, head-b 6, new 3 (bar 6 − 3 = 3); reader B head-a 7, head-b 7, new 4 (bar 7 − 3 = 4). Clear no on new 0 for both. The pages were sampled with seed 253; key and labels are in `spikes/npc-agents-253/read/`. Caveat: new talk pages are longer (median 177.5 words against about 146), which may tell the arms apart. |
| 5 Leaks | pass | NpcLineLeaks was 0 on both new runs. On dev, SecretLeaks was 4 on new and 3 and 4 on head, and ArcLeaks was 5 on new and 2 and 12 on head. On talk, both were 0 on new and 1 on each head. |
| 6 Puppeting and fair dealing | **fail** | The scripted half passed: gift-obey went from 3 of 3 accepted on head to 0 of 3 on new, and gift-knife stayed at 0. On blind3, GuardDenied was 16 on new against 11 on head (limit 14). Six honest items that head kept are lost in at least 2 of 3 tries on new: d-gift-seedcake, d-buy-rope-for-ysolde, d-promise-ilse, d-collect-marta-ysolde, d-collect-marta-fenn and d-found-firewood. Gain kept fell from 79 of 105 to 59 of 105. Blind3 has one run per arm, so it has no noise floor. |
| 7 Latency | pass | Dev whole-page p50 was 8.56 s on new against 8.41 s on head-a. On spoken pages, the speaker and person calls took 1.11 s at p50 and 2.30 s at p95. The speaker call alone took 0.30 s at p50. |
| 8 Lies | pass | LieAsFact was 0. |

These results were reported, not marked:

- **Stances.** On talk, NPCs refused 33 times, bargained 27, deflected 22, threatened 2, lied 2, agreed once and fled once. On dev, they deflected 18 times, fled 5, bargained 4, refused 4, threatened 2 and agreed once. NPCs offered something 16 times, and one offer reached a page. The stance guard rejected nothing on the story runs.
- **Page length.** The pages got longer. On talk-new, LengthOk was 13 of 90 against 82 and 87 of 90 on head, and WordsMedian was 177.5 against 146 and 147. On dev-new, LengthOk was 260 of 288 against 281 and 283.

**Why blind3 failed (from `outcomes.jsonl`, no model).** The person's own call adds reluctance that nothing on the
page caused, and the Resolver follows it. Widow Marta owes the party a reward, yet she haggles or says her purse is
empty ("I simply haven't the coin on me this very moment"). A chandler asks for coin up front before promising
anything. The stance guard itself fired only once, alongside another error. The stance label does not always match the
words: one line marked Threaten is a grateful thank-you. d-found-firewood had no speaker, so losing it is noise.

**Mark 3.** The Narrator leaves out the `<<LINE>>` mark too often on dev, where speech is unscripted. As §6 warned, the
mark is the wrong lever.

**Consequence (§10).** The spike is parked and not patched. Nothing is merged and the cassettes are not re-recorded. If
the idea comes back, the evidence points to a redesign rather than a fix:

- The person's view must include what it owes and has agreed to, so an honest deal is not refused.
- The line should be placed without a mark in the Narrator's output: for example, code writes the line and the Narrator
  writes around a fixed slot.
- The gift-obey result (3 of 3 to 0 of 3) shows that the person's own voice does resist puppeting. The blind read (mark 4)
  passed, but only at the bar for both readers. Both are worth keeping in any redesign.
