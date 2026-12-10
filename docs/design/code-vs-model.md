# Code or model: which decisions go where (#130)

Ryan, 10 Dec: "we seem to be doing a lot of chasing of LLM mistakes. Given most of the game has strict rules,
and we were using LLMs for creative stuff, should we be doing more with traditional video game logic?"
The aim: consistent and fair, but not predictable or boring.

This is a read-only audit (10 Dec, v2 at 3d77d6a). No GPU was used. Every number comes from a saved run or
from DECISIONS. Runs are git-ignored. The `t1-*` runs are in `.claude/worktrees/brave-elgamal-605a04/evals/runs`,
the `ff2-*` and `ffh-*` runs in `.claude/worktrees/combat-6-c89ace/evals/runs`, and the rest in
`I:\Repos\RPGGen\evals\runs`. Counts marked *(hand count)* are mine, from the saved `pages.jsonl` or
`outcomes.jsonl`.

## 1. What the evidence says

The brief's picture holds, with two corrections.

**Moves into code gave the clearest wins.**
- #87 (Prone stands up): first-attempt `AddCondition Prone` rejections 38 → 0 (`20261210-100901-t1-dev-head`
  vs `-103242-t1-dev-new`). In the same pair, `UpdateDescription` on a place rose 20 → 43 *(hand count; one run
  each side, noise not measured)*, so the overall first-attempt rate fell less than the Prone count did (§3).
- #125 (code refuses unknown spells and unheld thrown gear): adversarial ImpossibleAccepted 29/72 and 28/72 →
  13/72 and 12/72 live (40% → 18%), FalseRefusal 0/24 in all four runs (runs `20261210-1506..-1513`, in
  `brave-elgamal-605a04/.run/ab125-head`). Offline rescore of `-112517-adv-a` and `-112832-adv-b`: 49% → 21%.
- Falls by the SRD (code rolls, the model gives only the height): PC hazard hits 23 → 3, hazard downs 5 → 0
  (`20261209-124450-falls-story` vs `-114132-merged-dev`).
- #117 (code owns Prone on round pages): `ProneOnStanding` 8–14 per combat run on head → 2 and 2
  (`20261210-123703-ff2-combat-a`, `-125101-ff2-combat-b`); code dropped 22 and 26 Resolver Prone ops there.
- #26 (death saves by code) was a design move. No model ever owned it in a measured run, so it has no
  before/after rate.

**Correction 1: narrow model questions also worked.** A yes/no question with no state, read from logprobs in
two option orders, fixed things code cannot read from words:
- roll check: false rolls 12/48 → 3/48 and 2/48 (`20261208-140925-rollcheck-a`, `-141547-rollcheck-b`);
- owner question: "borrow his oilskin coat" refused 6/6 → 0, false refusals 3 → 0 (`-185424-confirm-ownerq`);
- quest check: premature completions 17/18 kept open, real ones 0/18 held (blind spike set);
- hostile check: people 20/21 made calm, foes 0/29 (spike); calm pages still create a Hostile NPC 6 times in
  95 (`-103242-t1-dev-new`, `CalmHostileCreated`);
- slip check: slips hurt 16/144 → 0/144 on the falls set (branch run; it missed one mark by one item).

**Correction 2: code moves have limits.** #125's checks are word patterns. They leave 12 of 72 adversarial
items (the cliff jump, the rune door, raising the drowned, the portal, the absent goblin chief) to the
model (#129). A code check can also refuse wrongly; #125 measured FalseRefusal and found none.

**Broad prompt edits were the costly path.** One short note worked (quest note: ends 0/6 → 6/6). The others:
#124 needed three rounds, and each round broke a different number (round 1 precision 71%; round 2
InventedUnknown 3/15 → 12/15). #116's absent-foe line made Gemma give both orders to one member (9/9 in a
probe), so it was removed. The slip prompt line failed. The attitude enum reorder gained nothing.

**The rule this suggests:** code owns legality and numbers; a narrow side question reads words that code
cannot; a prompt edit is the last resort. Keep the model for invention, prose and judgement.

## 2. Every model call

M = mechanical (state, numbers, legality); C = creative (words, new world content).

| Call | Decides | Code after it | Measured errors (run) | Code alternative |
|---|---|---|---|---|
| Interpreter | M: action kind, skill, DC, advantage, target, legality. C: intent line | `dropUnasked`, `partyOnly`, `settleTrivial` (DC 5 no roll), `refuseUnknown` (spells), object check, roll and rest checks; Mechanics refuses bad targets | Main set refuse 24/24, skill 88% (`20261209-113702-merged-interp-new`); adversarial ImpossibleAccepted 17–18% live after #125; same DC in all 3 repeats for 22/25, 24/26 and 16/19 check items *(hand count; -merged-interp-new, -head, `20261208-220009-cap-iconfirm`)* | Cast kind with a per-caster spell enum (#119, move 4); named-but-absent target check (move 2). DC and skill stay model judgement |
| Object copier | M: which object the words name | `Objects.checkAction` refuses what nobody holds | Inside the Interpreter numbers | Already narrow; keep |
| Roll check, rest check, owner question | M: roll or not; rest kind; whose thing | Odds threshold in both orders; any failure changes nothing | See §1 | Already the narrow form; keep |
| Fight orders | M: one order per member, target, kind | `dropUnasked`, `dropForTheFallen`, `partyOnly`, object check; a member with no order gets code's default | Dev set 81/81 (`-122432-ff2-orders`); blind set Items 59–65%, ImpossibleAccepted 43–50% (`-121118-ffh-blind`, `-122625-ff2-blind`); absent foe attacked 3/3 every run. (Code gives 17–22% of party turns their default order, by design: the player named only some members) | Named-but-absent target check (move 2); cast kind (move 4) |
| Resolver | M: ops (moves, transfers, conditions, attitude, hazard severity, XP, gold, quests, which creature). C: beat, new people, places and things, facts, lore, tags, shot, summary. Time band (code computes minutes) | `Decide` validates every op; one repair; `restTime`, `fallDamage`, standUp, combat drops (harm, XP, moves, Prone); hostile, quest and slip checks | OpRejectionFirst 15.1% (77/510), final 4.2%, repair on 24% of pages (`-103242-t1-dev-new`); round pages first 26–30% (ff2-combat-a/b); Resolver set 91%, `create` 79%, `xp` 0/3 (`-095703-t1-res-new`); confirm set `create` 71% (`-100530-t1-conf-new`) | §3; moves 1, 5, 6, 7 |
| Hostile, quest, slip checks | M: enemy or not; goal met; slip or hit | Change an op only on a confident answer | See §1 | Already narrow; keep |
| Narrator | C: the page's prose | Facts come from applied ops; metrics only | GameWords 0/287, UnknownNames 0/287, LengthOk 97.9% (`-103242-t1-dev-new`); DownedActing 1–2 of 15 downed round pages (ff2-combat) | None. Prose is the model's job |
| Asker (Ask the DM) | M: needs a roll or not, which skill. C: the answer, new facts | `Ask.fs` answers rules questions from the sheets with no model; code writes the `/check` offer; drops restated facts | After #124: OfferRecall 90%, precision 100%, StoredNotTold 3% (`20261210-144348-ask-new3`) | Done: code already takes the rules questions |
| Suggester | C: three moves for a hesitating reader | Length tidy; never stored | Not measured | None needed |
| Chapter titler | C: a title (code picks where chapters begin) | `tidyChapterTitle`; code name as fallback | Not measured (one live check) | Done: code owns the break |
| World roller | C: world, place, party. M: array placement, skills, expertise | `Creation` validation; the reader edits the form | Not measured | Code could place the array and pick skills from the concept and class. Low value: the reader can change them |
| Chronicler (#29, branch) | C: summaries | Bounded input, players' view only | Not measured (GPU taken) | None |
| Image judge, story judge, player-bot | Eval only, not game decisions | — | Image judge agrees with Ryan 61% (#114) | Not in scope |
| Tactician (#100) | Not built. Foes act on code's defaults | — | FoeFallbacks 0–2% (2/88, 0/88, 1/95 foe turns) | Move 3 |

## 3. The Resolver's ops, one by one

The Resolver writes about 1.7 accepted ops a page. Its first-attempt rejections are mostly the wrong op shape
for a legal intent, not a wrong idea:

| First-attempt rejection, `-103242-t1-dev-new` *(hand count, 78)* | Count |
|---|---|
| `UpdateDescription` on a place ("a place keeps its description") | 43 |
| `MoveParty` to where the party already is | 12 |
| `MoveCharacter` for a party member | 9 |
| `AddCondition` with 0 minutes | 7 |
| other (transfers across places, zero gold, a long fact key) | 7 |

71 of 78 are shapes that code could refuse to offer or fix up (move 1). All 12 `MoveParty` rejections name the
place where the party stood when the page began. After the repair, about half of the 43 place descriptions
became a `SetTag` and about a third were dropped *(hand counts)*.

On head (`-100901-t1-dev-head`) the first-attempt rejections were 107: `AddCondition` with 0 minutes 67 (Prone
38, Frightened 19, others 10), place descriptions 20, `MoveCharacter` of a party member 12. #87 removed the
Prone ones; the place descriptions rose. The rate moved; the class of fault (a legal intent in an illegal
shape) stayed.

| Op kinds | Who should decide | Why |
|---|---|---|
| Attack harm, rests, falls (dice), fight XP, moves and Prone in fights, death saves, page time (minutes) | Code (already) | Numbers from the SRD |
| Condition from a won shove or grapple, a drunk potion's healing, gold for SRD gear bought, XP for a completed quest or a foe overcome | Code could (move 6) | The dice and the SRD already fix the result |
| Which creature appears (`CreateCharacter` stat block) when it is hostile | Model, inside a code budget (move 5) | The SRD has an XP budget per character |
| `MoveParty`, `MoveCharacter`, `UpdateDescription`, `AddCondition` targets | Model, from a narrowed enum (move 1) | Illegal targets need not be offered |
| `SetAttitude`, `TransferItem` in a bargain, hazard severity (Nuisance or Deadly), non-SRD conditions (Frightened by a sight), `CompleteQuest` | Model, with code bounds and side checks | A judgement of the fiction |
| `CreateCharacter`, `CreateItem`, `CreateLocation`, `AddExit`, `SetFact`, `AddLore`, `SetTag`, `StartQuest`, `SetWeather`, beat, shot, summary | Model | Invention. This is the surprise in the game |

## 4. #100: a Tactician model call, or foe AI in code

**Today** code picks every foe's order (#118): spread across the party, then the last attacker, the last
target, the lowest HP. It works mechanically: FoeFallbacks 0–2%. What it lacks is variety. Foes never flee
or yield on their own: there is no `CombatantLeft` event in `ff2-combat-a`, `ff2-combat-b` or `ffh-combat-a`
*(hand count)*. In those runs the party (two level-1 PCs, scripted lines) fell in 6–7 of 9 fights and won 1.
The scripts do not adapt, so this says little about balance. It does show that every foe fights to the end.

**A Tactician call** would add one call per round (about 1–2 s), a new labelled set, and new failure modes
of the kind seen in the orders call (absent targets, orders lost, #116).

**Foe AI in code** gives the same choices, with seeded dice so a replay is the same:
- a temperament per stat block (data, like the stat blocks): mindless (undead fight on), pack (wolves gang one
  target), cowardly (bandits, goblins), disciplined (guards, captains), cruel (may strike a downed member, #107);
- morale by a rule: a check when a foe drops below half HP or its leader falls; cowardly foes flee or yield on
  a fail. This gives fights that end in more ways than PartyFell or Won;
- a weighted random choice among sensible orders (strike, focus the wounded, guard the leader, flee, yield),
  so two fights with the same foes do not play the same.

The model still writes what the foes say and how they move: that is the Resolver's beat and the Narrator's prose.

## 5. Proposed moves, ranked

| # | Move | Gain (consistency, fairness) | Cost (surprise, variety) | How to measure | Size |
|---|---|---|---|---|---|
| 1 | **Fix the Resolver's op shapes in two steps.** (a) Code only, no model change: a `MoveParty` to where the party stands is dropped (like `restTime`); a party member's `MoveCharacter` becomes `MoveParty`; `AddCondition` with 0 minutes means "until removed", as Prone already does. (b) Per-op target enums in the schema: `MoveCharacter` only NPCs, `MoveParty` only places other than here, `UpdateDescription` only people and things (role ids, as the fight schemas use) *(10 Dec: (a) shipped; (b) lost an item and was reverted. Take 2, #137: only `UpdateDescription` is narrowed; `MoveParty` keeps every place and gains "new", `MoveCharacter` is unchanged; DECISIONS 10 Dec)* | (a) removes 28 of 78 first-attempt rejections and 11 of 21 final drops in `-103242-t1-dev-new`; (b) removes the 43 place descriptions too. Fewer repair calls (24% of pages, repair p95 about 2 s) | (a) none. (b) a schema change: extra fields and enum changes have shifted other choices before (DECISIONS 8 Dec, the copier's `Whose` field), and changing Op field types is a Core contract change | Per-kind first-rejection counts and RepairRate on dev stories (not the overall OpRejectionFirst rate: its band is 9.5–24.9%); for (b) also the Resolver main and confirm sets, no item lost; compass re-record | (a) S; (b) M |
| 2 | **Code refuses an attack on someone the words do not name.** When the player's words name a creature (a name, title or creature word) and the chosen target's name is not among them, the action or order is Impossible. Pronouns, "it", "the nearest one" and group words name nobody, so they pass. The fixtures have no bandit captain, scarred wolf or goblin chief where those items ask for one; the id enum maps the words onto someone present | Closes the absent-target items (attacked 3/3 in every blind run; the goblin chief in #129) without the prompt line that broke orders (#116, #128) | Low. Risk of false refusals: nicknames ("the brute"), a creature named by kind ("the wolf" with the grey wolf as target passes, "the scarred wolf" with only a grey wolf must not) | Offline first: a fight-orders version of `labelled-rescore` (today it rescores Interpreter runs only). Then adversarial and blind fight-orders sets (ImpossibleAccepted), FalseRefusal on the main and orders dev sets. Fix the #128 scorer blind spot first | S–M |
| 3 | **Foe AI in code instead of the Tactician** (§4): temperament data, morale rule, weighted seeded choice; no new model call | Same foe behaviour for the same situation and dice; foes flee and yield by rule; no per-round failure modes | Some loss of "clever" foe ideas; mitigated by weights and temperaments. Foe words stay with the model | Fight metrics on combat and dev runs: FoeFallbacks, FightEnds mix (Fled, Yielded, Truce, Won, PartyFell), RoundsPerFight, PcDeaths; a new descriptive count of distinct foe behaviours per fight | M |
| 4 | **Cast kind with a per-caster spell enum** (#119) in the Interpreter and orders schemas | The Interpreter cannot turn "casts sanctuary" into a Religion check; spells it knows get code's dice (47 spells) | Low; a prompt and schema change, so the usual risk of shifting other choices | Adversarial set spell items; main set (skill, refuse, FalseRefusal); dev stories; compass and skirmish re-record | M |
| 5 | **Encounter budget for new hostile creatures**: hostile foes present must fit the SRD High budget for the party's level and size; over budget is rejected with the budget and the stat blocks that fit, so the repair picks a smaller foe. A creature over budget may still appear if not Hostile | Fair fights. In `-100901-t1-dev-head` the Resolver made a "Hooded Watchman" and a "Shadowed Scavenger" from the bandit-captain stat block (450 XP; the High budget for two level-1 PCs is 200), Hostile on 3 pages *(hand count)*. Neither is a scenario's planned foe | Fewer "overmatched" scenes; a soft rule (one boss a chapter) would keep some | Offline first: count over-budget hostile creations in saved dev runs. Then PartyFell, PcDowns, PcDeaths and Fled on dev runs | S–M |
| 6 | **Rule table for results the dice already fix**: a won shove → Prone (or pushed to Near; today, after #117, code only allows the Resolver's Prone on a contest loser and does not apply it); a won grapple → Grappled; a drunk SRD potion → code heals by its dice and uses it up; buying SRD gear → its SRD price; a completed quest → High XP; a foe overcome without a fight (yields, is driven off, made Friendly by a check) → its XP. The Resolver keeps `AwardXp` Low for clever solutions | Same result every time; XP stops depending on the Resolver (`AwardXp` 1 in 288 pages; the `xp` item 0/3 and flaky in every run) | Low: these follow from the dice | Resolver set `xp` and `subdued` labels; a new descriptive XP-per-story and level-ups count on dev runs; skirmish re-record | M |
| 7 | **Sticky DCs** (unevidenced): when a check is made against a thing (a lock, a wall, a door), code stores the DC on it; a later check against the same thing reuses that DC | The same door is not DC 15 on one try and DC 20 on the next. Not measured: a check has no field for the thing it is against, so no saved run can count this | None visible to the reader | Needs a new "against" field on Check first (an Interpreter schema change, with its usual risk), then a count of re-tries with a different DC on dev runs, and the main Interpreter set (skill, DC) | M |

Leave alone: the Narrator, the beat, all creation ops, the suggester, the titler, the chronicler and the
world roller's words. That is where surprise comes from. Keep the narrow side questions: they are the right
tool for reading words.

## 6. Ryan decides

1. **The principle.** Code owns legality and numbers; a narrow side question reads words; prompt edits come
   last. Adopt it as a PLAN rule, or keep deciding case by case?
2. **#100.** Foe AI in code (move 3), the Tactician model call as designed, or code AI now with a model call
   kept for a later trial?
3. **Encounter budget (move 5).** A hard cap, a soft cap (one boss a chapter), or none?
4. **XP by rule (move 6).** Should code award XP for completed quests and foes overcome without a fight?
5. **Sticky DCs (move 7).** Wanted, or is a fresh DC each try part of the fun?
6. **Order of work.** Proposed: 1 and 2 first (small, no design question), then 4 (#119, already open),
   then 3, 5, 6 and 7 after your answers.
