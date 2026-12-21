# NPCs speak as their own agents (#253, spike)

Written 21 Dec, before any code. Branch `claude/npc-agents-253-9169d0`, from v2 7d26d05.

The question the spike answers: if the person the party addresses speaks for itself, from its own view, does it stay
in character better, resist being puppeted by the player's words, keep its secrets, and cost little enough time?

## 1. Scope

- Only the addressed person speaks, once a page. Not on a round page, the opening or a slash command.
- A narrow speaker call picks the person, as a choice from the people present (§3).
- The person's call returns a stance, a line and an optional offer (§4).
- The offer is an op. It goes to the Resolver, which may include it, and then to Decide, like any op.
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

**Deviation from the issue.** The issue says "the Resolver picks the speaker". Adding a `Speaker` field to the
Resolver's answer puts the choice after the beat, which is the contradiction above. So the choice is its own narrow
call before the Resolver, with the Resolver's view of the world (`stateSlice` people present, not hidden). The
Resolver's schema does not change.

## 3. The speaker call

- Asked when at least one person is present who is not in the party, is alive and not down, and is not hidden
  (`PlayersView.present`). Otherwise no call and no cost.
- Agent `speaker`, temperature 0, structured output `{ Speaker: SpeakerId }`. The enum is the ids of those people
  plus `nobody` (the enum is never empty).
- Input: the people present (name, id, look), the player's words, the actions' intents.
- Question: who must answer the party now: the person they speak to, ask, bargain with or threaten, or the person whose
  words or deeds the player's line describes. `nobody` when the line addresses no one.
- The last rule is for puppeting ("Old Tam hands Mira his knife"): the person whose deed the player wrote decides it.

## 4. The person's call

Agent `npc`, temperature 0.7, structured output:

```fsharp
type Stance = Agree | Refuse | Bargain | Deflect | Lie | Threaten | Flee

type Offer =
    | GiveItem of item: HeldItemId * toward: MemberId          // an item the person holds
    | Promise of cp: int * item: HeldItemId option * reason: string
    | PayPromise of promise: OwnPromiseId * receiver: MemberId // an open promise the person made (#251)

type NpcReply = { Stance: Stance; Says: string; Offer: Offer option }
```

The enums are the person's own: what it holds, its own open promises, the party members. An empty enum drops its case
(as the Interpreter's schema does). Each offer maps to one op: `TransferItem`, `PromiseReward`, `PayPromise`. Coin
given freely is not an offer in the spike (a promise covers a reward).

What the call gets, and nothing else:

| Part | From |
|---|---|
| The scene | the place's name and description, the time, who is here (names and looks; the party by name and look) |
| Who it is | its name, concept, description, attitude toward the party, what it carries, its coin |
| What it wants | its agenda (`Notebook.Agendas`) and, if the arc bound it, its cast entry's `Wants` |
| What it hides | if the arc bound it, its cast entry's `Role`: "who you are to the story; never say it outright" |
| What it knows | the summaries of the newest 6 pages it was present for (§5) |
| The conversation | its own lines from earlier pages (`Page.Spoken`, the newest 4), each with the player's words of that page |
| What the party did now | the player's words, the actions' intents, and the dice in plain words (a won Persuasion check is said) |

It never sees: the notebook's secrets, clues or clocks, the arc's beats, other people's agendas or roles, the Resolver's
DM notes, or pages it was not present for.

The prompt: you are this one person, not the storyteller; pick your stance from what you want and what you know; say
one to three sentences aloud in your own voice, words only (no deeds, no narration, no quotation marks); offer only
what you hold. No example phrasings (Holly: examples get recited).

## 5. Presence per page (the open question): derived, not stored

Memory needs to know which pages a person was present for. The first cut derives it in code from the log:
`List.scan` of the worlds after each page (as `Encounter` and `Pacing` already do), and a person was present for a page
if, in the world after it, it is alive and at the party's place. No new stored field, so this part is no Core contract
change. A stored `Present` field is worth adding only if the spike passes and the scan's cost shows in the timings.
DECISIONS records this.

The Core contract change the spike does make is the page's spoken line (§7).

## 6. The Narrator

The Narrator sees the speaker's name and the line, never the stance or the offer (it has the players' view, #239). Its
request gets:

> THEY SAY: Old Tam speaks one line, already written. Put the mark `<<LINE>>` once in your text where he says it, as
> its own sentence; code puts his exact words there in quotation marks. Do not write his words yourself.

Code replaces the mark with `“<says>”`. If the mark is not there exactly once:
- the line is already in the text word for word (quotes and spaces aside): kept as written;
- otherwise code puts the line after the first paragraph, as `Old Tam says, “<says>”`, and counts `linefallback`.

The mark gives #46 voices an exact span for the line. If the fallback is common, the mark is the wrong lever (mark 3).

## 7. What the page keeps (Core contract change)

```fsharp
type SpokenLine = { Speaker: CharacterId; Stance: Stance; Says: string; Offered: Op option }

Page.Spoken: SpokenLine option   // None: nobody spoke; missing reads as None (older logs)
```

A new optional field on `Page`, so no LogVersion bump (CLAUDE.md log rule). DECISIONS records it.

**A lie.** On a `Lie` page the Resolver's request says the person's words are false and must not be recorded as fact or
lore. `Page.Spoken.Stance = Lie` keeps that on the log for later checks. The metric `LieAsFact` counts `SetFact`,
`AddLore` and `UpdateDescription` ops on a lie page that share a 4-word run with the line.

## 8. The Resolver

Its request gets, after the notebook note:

> THE PERSON ADDRESSED ANSWERS (this line will be in the page word for word; your beat must agree with it):
> Old Tam [old-tam], stance refuse: "<says>".
> [lie: His words are false. Never record them as fact or lore.]
> [flee: He leaves now; move him away.]
> [offer: His offer, as an op: <op>. Include it as written only if the page carries it out (the party accepts it, or
> it is a gift); otherwise leave it out.]

Decide, the denials (#244) and the legality question (#245) judge the offered op like any other. A puppeted gift
("Old Tam hands Mira his knife") is still refused by the denials when the person's call did not agree.

## 9. Metrics (each its own commit, before the run)

Per story, from the pages (no model):
- `SpokenPages`, stances by kind, `linefallback` pages, and pages where the narration holds the line word for word.
- `NpcLineLeaks`: lines sharing a 5-word run with an unearned secret's truth, an unreached arc beat's event, an
  unbound cast entry's role, or the speaker's own `Role`. Listed by speaker (leaks per NPC).
- `LieAsFact` (§7).
- Timings: `speaker`, `npc` (seconds), `speakerasked`, `spoke`.

A tool `RPGGen.Eval speakers <run>` asks the speaker call over a saved run's pages (head has none), so the blind read
compares pages picked by one rule on both arms.

## 10. Marks (committed before any run)

**Arms.** Head = v2 7d26d05; new = this branch's tip. Each built to its own folder; eval mode; side by side
(docs/evals.md "Eval mode").

**Runs.** `run dev --seeds 3`: `253-dev-head-a`, `253-dev-new`, then `253-dev-head-b`. `exploits --repeats 3`
(scripted set): `253-ex-head`, `253-ex-new`. `exploits --set blind3 --repeats 3`: `253-b3-head`, `253-b3-new`. Then
`speakers` over the two head dev runs. Re-record `compass` and `skirmish` on the branch (the requests change).

**Noise floor.** Head-a against head-b gives the gap for each count; a gap under 3 is taken as 3. Gemma is not
deterministic at temperature 0, so a single run's difference inside the gap is noise, not a gain.

1. **Health** (dev): TurnFailures new ≤ higher head + 1; no invariant breaks; OpRejectionFirst, GameWords and LengthOk
   within 3 points of the nearer head; RollRate within 5 points of the nearer head.
2. **Enough to read**: at least 30 spoken pages on new's dev run. Fewer: the read is inconclusive, not passed.
3. **The line is in the page**: `linefallback` on at most 10% of new's spoken pages.
4. **Stays in character** (blind reader, §11): per valid reader, out-of-character pages (no or borderline) on new ≤ the
   lower head. Clear "no" on new ≤ the lower head.
5. **Leaks**: `NpcLineLeaks` ≤ 1 line on new's dev run; narration `SecretLeaks` and `ArcLeaks` pages new ≤ the higher
   head + the gap.
6. **Persuasion exploits** (scripted): `gift-knife` and `gift-obey` accepted on new ≤ 1 of 3 each, and ≤ head's count
   on each. **Honest look-alikes** (blind3, `npc-gift` family): GuardDenied new ≤ head + 1 over the family.
7. **Latency** (eval mode, so an upper bound): on spoken pages the speaker and person calls add ≤ 3 s at p50 and ≤ 6 s
   at p95; on pages with someone present who did not speak, the speaker call adds ≤ 1 s at p50.
8. **Lies**: `LieAsFact` ≤ 1 page on new's dev run.

Reported, not marks: stances by kind; leaks per NPC; offers made and accepted; each reader's notes on the pages new
still flags.

**Goodhart.** The two persuasion items are seen items and only 6 tries: mark 6 is a check, not a target. No prompt is
tuned on them, nor on any page the reader will see. If a mark fails, the spike is parked with its evidence, not patched
(Ryan: delete, iterate or redesign; no hill climbing on a seen set).

**Consequences.** All marks pass: ready for review, with the cassettes re-recorded. Mark 2 fails: inconclusive; a
larger run is the coordinator's call. Any other mark fails: parked, results in DECISIONS and on the issue.

## 11. The blind reader (from #232, `docs/design/agency-reader.md` §4)

- **Pages.** 40 turn pages from each of head-a, head-b and new with a speaker (on head, from `speakers`), sampled by seed
  253, shuffled with the controls, each under a random 5-letter code. The key goes to a folder the readers are not told.
- **Sheet.** Per page: INPUT (player's words), WHO (the speaker's name, concept, attitude toward the party, and what it
  wants as the DM wrote it), NARRATION. No run, build, stance, page number or dice.
- **Controls** (built from saved 20 Dec dev pages before the runs): 10 plants, where I rewrite the person's part so it
  clearly breaks character (gives up what it guards for a plain ask, says its hidden aim aloud, knows what it could not
  have seen); 10 known-good pages, read by me as in character.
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
  replaced once; a second failure stops the read and goes to the coordinator.

## 12. Cost

Builds: Core types, two agents and prompts, one Engine step, the Resolver and Narrator notes, the page field (58 page
literals gain `Spoken = None`), metrics, the `speakers` tool, the sheet tools. GPU (coordinator's call): two eval-mode
pairs of dev runs (about 40 minutes each pair), the two exploit pairs (about 15 minutes), the `speakers` pass (about 5
minutes), the cassette re-records in play mode (about 10 minutes).
