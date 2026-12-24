# Names in a closed choice that swallow what the model meant (#317)

## 1. The rule

**A name in a closed choice must not share its first letters with something the model may want to say instead.** The grammar
does not weigh meanings. It lets the model write its next piece of a word if some allowed name begins that way, and then
holds it to that name. If the model starts "Acrobatics" and the only name that begins with "A" is "Attack", the answer is an
attack, with a target and a weapon to follow, and no error to see.

So, for every closed choice:

1. Ask what else the model could want to write there: a skill, a neutral word, "none", a creature we do not have.
2. If that word begins like exactly one of our names, rename ours, or offer the word.
3. If a kind is chosen where its words make no sense, look at the odds. A reply with logprobs shows them from before the
   grammar (`replay.fsx --probe` in `spikes/ready-322/`, on the branch `claude/ready-322-ed89d8`), so the word it wanted can be read.
4. A new name can also lose the uses you want to keep (#351). Measure both sides before it goes on.

A bare string among objects (always chosen, `Turn.fs`) is the same kind of fault: the grammar decides, not the sense.

## 2. Our choices at risk

Counts: `dotnet fsi spikes/ready-322/checks.fsx <runs folder>`, all saved runs since 7 Dec, each distinct text once, no model.
"Proven" means that the odds were read. "Fits" means that the outcome is wrong in the way the rule predicts, and no odds were read.

| Choice | Name | What it may swallow | Evidence |
|---|---|---|---|
| Kind of act, outside a fight | `Attack` | Acrobatics | **Proven:** on 33 saved moves every kind that began with the token "A" went on "cro" at 1.00 (16 of 16 with #322's change, 24 of 24 on head) |
| Kind of act, in a fight | `Attack` | Acrobatics | Same name, same grammar. Not measured. Here it costs a blow nobody ordered |
| Kind of check | `AbilityCheck` | Athletics, Acrobatics | **Not the cause (section 5):** of 99 reasons that open with "Athletics" or "Acrobatics", 49 came back as a plain ability check, so the hero's skill was lost, and as often now as before (#351). But where the odds were read, the model itself wanted "Ability": on 43 of 47 plain checks in #351's own run. Calling it `BareAbility` cured the lost skill (plain checks 11 to 2 of 30) and took the plain check from raw force (12 to 2 of 16), so it failed (`docs/design/plain-check-name.md` section 6, branch `claude/vigilant-khorana-d4fe92`) |
| Damage type | `Necrotic` | None, or no fitting type | **Fits:** 15 or more of 23 Necrotic reasons are slips, falls and scrapes ("Slipped on wet marble"). Nearly gone: 1 slip in about 11,000 pages since 19 Dec, since slips now seldom cause damage (#352) |
| Condition | `Charmed` | Chilled, Cold | **Fits, few cases:** wading into a freezing sea left the hero Charmed on several saved pages. We have no word for cold |
| Creature kind | `giant-rat` | giant crab, giant octopus | **Fits:** 3 crabs and an octopus. `none` is on offer |
| Kind of act | `Ready` (new, #322) | Religion | No saved case. The blind set's deeds would show a prayer lost |
| Attitude | `Friendly` | Frightened, Fearful | No case looked for. There is no "Neutral" either, but nothing begins with N, so it cannot be swallowed |
| Kind of act | `Cast` | Calm, Catch | Offered only with a spell. No case found |

Looked at and clean: `TakeRest` (every line without a word for rest was a hero recovering), `Impossible` (nothing that was an
investigation or an insight), and the skills themselves. The yes-or-no questions read their odds, so they show a swallowed
answer as low odds. Ids are names from the story; there the "nobody" and "none" words carry the weight.

## 3. The cure for moves: weighed before any choice

- **Rename `Attack` (say `Fight`):** the smallest change, only in the schema and the prompt. "A" then leads nowhere, and the next
  choice in the odds was usually `Check`. It does not give the model the word it wanted, and `AbilityCheck` waits one step later.
- **Accept a skill where a kind belongs:** this is what the model is trying to write, and it would mend both levels. But
  "Acrobatics" for stepping back is itself a needless roll, so moves would become checks, not moves. A larger change to the schema.
- **Ask for the skill first:** a field on every act, talk and rests included. It costs time on every turn and pushes toward a roll.

**Proposal:** no choice yet between the first two. One short probe of both schemas on the 33 moves and 64 attacks, with the answer
mapped to today's types in a spike. Take `Fight` unless accepting a skill wins clearly. Then the blind set and the guards.
`AbilityCheck` and `Necrotic` are changes of their own, each with its own measure.

## 4. The probe, and how it is judged (23 Dec, written before the run)

`spikes/ready-322/cures.fsx`: the raw answers on the 33 saved moves and every second saved attack (32), once with each cure.
Seen lines, so this only picks which cure goes on to a blind set.

- **Cost of a cure:** moves written as an attack, plus moves written as a check or a skill, plus attacks written as anything
  else. A needless check counts as much as an attack (the coordinator). Some of these moves are hard enough for a fair check;
  that is the same for both cures.
- The wording in play now costs 27 on the moves: 16 attacks and 11 checks of 33.
- `Fight` is taken unless accepting a skill costs at least 4 less. If neither costs less than the wording in play on the
  moves, neither goes on.
- **#351:** proven if the token before the grammar at the kind of check is a skill's beginning where `AbilityCheck` was written, on
  most of the 12 saved pages that write it again. **#352:** the same at the damage type, on 5 saved slips. A page that no
  longer writes the fault proves nothing either way.

## 5. The probe: neither cure goes on, by the rule above (24 Dec 00:31, on bd3ed3b3)

| | Moves (33): attack | a check or a skill | no roll | Cost on moves | Attacks lost (32) |
|---|---|---|---|---|---|
| The wording in play | 16 | 11 | 5, and 1 `Ready` | 27 | not run here |
| `Fight` | **0** | 29 | 4 | 29 | 0 |
| A skill as a kind | 1 | 29 | 3 | 30 | 0 |

- **By the rule neither goes on:** neither costs less on the moves than the wording in play. The rule was written before the run and stays.
- What it also shows: `Fight` takes away every false attack and loses no real one. The moves then come back as checks, because
  "Acrobatics" is what the model wants for a step back. So the false attack has two causes: the grammar turns the word into
  `Attack`, and the prompt makes the model want a roll for a plain move ("when in doubt, roll"). A cure for #317 has to meet both.
- **#351: not proven, and the odds speak against it.** 6 of the 12 saved pages wrote `AbilityCheck` again. On 5 of them the model's
  own first choice, before the grammar, was "Ability" (0.68 to 0.94); a skill's beginning ("Ath", "A") had at most 0.07. On the sixth
  it wanted a lower-case "skill" (0.72), which the grammar bars, and "Ability" (0.12) came next. So the model names the skill in
  its reason and then chooses the ability by itself.
- **#352: not measured.** None of the 5 saved slips printed odds for a damage type.
