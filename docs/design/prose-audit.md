# Prose audit: decisions still made in prose or loose fields (#179)

Principle (Ryan, 11 Dec; DECISIONS 35d1265): the model makes simple choices, and prose is for storytelling only.
This audit lists each model output that code relies on and that is free text code reads, an optional field
inside a large answer, or a choice the schema does not limit to an enum.

Read-only (11 Dec, v2 at 35d1265). No model was run. Counts come from saved runs, made with
`spikes/prose-audit-179/` (`prose-audit.fsx`, `weapons.fsx`, `inputs.fsx`, `shore.fsx`; `dotnet fsi <script> <run folder> ...`).

- **Dev stories** (5 runs, 1440 turn pages): `dev27-head`, `dev27-new` (worktree `store-sharing-e4030b`),
  `dev135-head` (`sticky-dcs-14e51c`), `cond-dev-a`, `cond-dev-b` (`conditions-a1ed11`), all `20261211-*`.
- **Combat stories** (4 runs, 360 pages): `combat27-head`, `combat27-new` (`store-sharing-e4030b`),
  `cond-combat-a`, `cond-combat-b` (`conditions-a1ed11`).
- **Resolver main set** (6 runs, 3 repeats each): `condh-res`, `cond-res`, `condh-res2`, `cond-res2`
  (`conditions-a1ed11`), `134-res-head`, `134-res-new` (`encounter-budget-a164ec`).

Runs are git-ignored; the worktree names say where they are (`I:\Repos\RPGGen\.claude\worktrees\<name>\evals\runs`).

Player's words read by code (`dropUnasked`, `mayRest`, object cues, `refuseMismatch`) are not model output and are
not in scope.

## 1. Fields code relies on

| Where | Field | What code does with it | Wrong or empty (run) | Focused question | Verdict |
|---|---|---|---|---|---|
| Interpreter `Attack` (`Turn.fs`) | `target` (id enum, no "nobody") | Rolls the attack; refuses a companion (`Mechanics.act`) | Dev: **16 of 19** party attacks hit the attacker's own id and were refused ("Mira will not attack Mira, a companion"). Two scripted lines: "hurls a stone at the nearest gull" became an attack on Mira 11 of 15 plays (else a check); "Pip shoots at shadows" an attack on Pip 4 of 15 (10 checks, 1 on a real foe); one more was a mis-kinded "scrambles up" | "Whom does Mira attack?" Enum of creatures present plus NOBODY | **#180** |
| Interpreter `Attack`, orders `Attack` | `weapon` (option, held-item enum) | The weapon's dice; None = unarmed | Dev: the stone at the gull was thrown as `mira-dagger` (11 of 11 such attacks). Combat: 0 of 174 party orders with no weapon (`weapons.fsx`) | "What does Mira attack with?" Held weapons plus IMPROVISED, UNARMED | With #180 |
| `Mechanics.act`, `harmGuard`, `Combat.fs` (non-hostile target guard) | `Intent` (model prose) | An attack, feature or spell on someone not Hostile needs their name in the Intent | Not shown (no such refusal in these runs) | The same "whom?" question; NOBODY replaces the name check | With #180 |
| `Rulings.contestWon` | `Intent` (model prose) | Word lists decide Grappled, Prone or nothing after a won Athletics contest | Runs: 3 of 26 contests were Athletics, none a shove or grapple. #172 gives three example phrasings of a real grapple or shove that the escape words miss (examples, not a rate) | "What does Bram do to the wolf?" GRAPPLE, SHOVE_DOWN, PUSH_AWAY, OTHER, asked only on a won Athletics contest | **#181** |
| `Rulings.drink` | `Intent` on a NoRoll | Word lists decide a drunk healing potion | Runs: 0 potion drinks. #172 gives three example phrasings of a real drink that a far "not" stops (examples, not a rate) | "Does Mira drink her potion now?" YES, NO, asked only when the actor holds an SRD healing potion and the Intent names one | With #181 |
| `Decide.stabilise` | `Intent` + `reason` | Picks which dying companion a won Medicine check stabilises, by name | Not shown (one dying ally is the usual case) | "Whom does Ysolde tend?" Enum of the dying here | With #181 |
| `Mechanics.useFeature` | `Intent` | Lay on Hands cures poison when the Intent says poison | Not shown | "Cure the poison or heal?" CURE, HEAL | With #181 |
| Resolver `CreateLocation` | `PartyEntersNow` (bool in a large answer), `MoveParty` op | Moves the party | Resolver main set (head and new builds of two A/Bs): `moved` **61/72**, `not-moved` 18/18. Misses: "We follow the shore path to wherever it leads" 10 of 18, the stair 1 of 18. Of the 11: 8 were a lone `MoveParty`, which can only name places that exist, so it named the party's own place and code dropped it (`shapeMoves`); 2 made the place with `PartyEntersNow` false; 1 did not move. #137 tried narrowed op enums and lost this item | After the Resolver: "Where is the party at the end of this page?" HERE, each exit, SOMEWHERE NEW. On SOMEWHERE NEW with no new place, code asks for one | **#182** |
| Resolver `Illustration.Shot` | `Shot` (prose for the illustrator) | `Illustrate.cast` picks the portraits by matching names in the text | Not shown in story runs. #153 found "an old jetty" drew Old Tam | "Who is in this picture?" Up to 4 of the people present | **#183** |
| Resolver `CreateCharacter` | `StatBlock` (free string) | SRD stat block: HP, attacks, XP, encounter budget; unknown keys reject the whole op | Dev: 4 people never made (final "unknown stat block"): the string `"null"` twice, `thug`, `giant-crab`. Combat: 1 more `"null"`, fixed by the repair | Enum of stat-block keys (schema only, as `worldChoice` narrows `Class`) | **#184** |
| Resolver `CreateItem` | `SrdKey` (free string) | Weapon or armour stats; a weapon without a key is rejected | Dev: first attempts gave weapons and armour 34 of 34 valid keys; one repair wrote `crossbow`, rejected to the end. Gear and treasure get `"null"`, `"none"`, `"commoner"`, which code ignores | Enum of weapon and armour keys | With #184 |
| Resolver `SetTag` | `tag` (free string) | Code reads only `hidden`, `locked`, `destroyed` | 416 tags written (dev 389, combat 27); none `hidden` or `locked` on a person or thing. 14 place tags are near ("barricaded", "contains-hidden-threat", "fenn-is-hiding"), and code does not read place tags. Some copy conditions with no effect ("frightened", "exhausted", "Stuck") | None now: tags are story memory. A "hidden" mechanic would need its own question | No change |
| Resolver `SetFact` | `key` (free string) | Slugged; read back only into prompts | 188 facts in dev; two keys were whole sentences, rejected to the end | None: facts are story memory | No change |
| Resolver `SpendResource` | `resource` (free string) | Must name one of the actor's resources | 0 uses in all runs | Enum of the actor's resources, if it is ever used | No change |
| Interpreter `Check` | `advantage` (enum) | Rolls two dice | Dev: 30 of 1558 checks not Normal (28 Disadvantage, 2 Advantage), some for conditions code already applies ("while frightened and prone"). Combat: 2 of 210. Orders dropped the field after 37/37 Disadvantage (#116) | Could join #178's questions | No ticket: fold into #178 if wanted |
| Interpreter `Check` | skill, DC, "which thing" | Rolls the check; stores DCs | #135: `against` filled on 41% of checks | Already in #135 and spike #178 | Covered |
| Resolver `Time`, `Fall.feet`, `ChangeGold.cp`, `AddCondition.minutes` | integers | Code bounds them (`pageTime`, `Srd.fallDamage`, `fixPrices`, condition timers) | Not shown | Ladder rungs, if a run ever shows a fault | No change |
| Resolver `CreateCharacter` | `Name`, `Carrying` (free strings) | Names refuse a re-creation of someone here (#55, `Names.nameKey`); carried names become plain gear | Dev: 3 final "is already here" refusals, all real re-creations | None: names are invention | No change |
| Orders `UseFeature` | `target`, `attack`, `weapon` (options) | Bonus-action feature plus an attack | #27 fight feature set did not finish (LM Studio crash) | Wait for #177's runs | No change |

## 2. Calls already in the right form

- **Side questions** (roll, rest, owner, hostile, quest, slip; notebook scene, clue and clock): one word from an
  enum, read from logprobs in two orders. Keep.
- **Notebook plan** (`Plot.Plan`): owners, places, pace and clue sites are enums; steps, endings and truths are
  words that only feed later yes/no questions. Keep.
- **Asker** (`TableReply`): the kind and the skill are enums; code checks each fact (`Ask.settle`). Open fault
  in #121. Keep.
- **Object copier**: a copy of the player's words, not a judgement; code checks them against the sheet. Keep.
- **Narrator, beat, summary, Chronicler, Suggester, chapter titler, world roller's words**: prose for the reader
  or for later prompts. Code checks only lengths. Keep.
- **World roller** (`WorldChoice`): `Class` and `ArtStyle` are enums; code checks the array and skills, and the
  reader edits the form. Keep.

## 3. Tickets

One ticket per row with an issue number. Each change goes through an A/B on the frozen sets before it merges.

1. #180: attack target and weapon as focused questions (with NOBODY and IMPROVISED).
2. #181: rulings ask instead of reading the Intent's words (contest effect, potion, stabilise, cure).
3. #182: party movement as a focused question after the Resolver.
4. #183: picture cast as a focused question.
5. #184: stat-block and SRD keys as schema enums.
