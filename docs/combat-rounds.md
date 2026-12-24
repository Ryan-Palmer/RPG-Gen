# Combat rounds (design for #25)

Status: design, 9 Dec 2026. No production code yet. Checked with the advisor (feedback at the end).
Settles PLAN design point 2 for fights. Rules are SRD 5.2.1 unless a cut is named; every cut proposed here
becomes a row in `docs/rules-cuts.md` when its ticket lands, and the ones marked **Ryan's call** wait for him.

## 1. Summary

A fight is a run of pages, one round each. Code decides when a fight starts and ends; the model proposes.
On a round page:

1. **Orders (party).** The player's words become one order per party member, from the Interpreter with a
   combat-only schema, or from slash commands. A member the player did not mention gets a default order
   from code. A downed member makes a death save instead (#26).
2. **Tactics (model).** One new model call, the Tactician, picks an order for each foe from its stat-block
   attack lines.
3. **Mechanics (code).** Code runs every turn in initiative order and rolls every attack, damage die and
   save. A foe whose target has fallen is retargeted by code.
4. **Resolve (model).** The Resolver writes the consequences the dice do not cover: a shove
   that leaves someone Prone, a dropped weapon, a foe that runs. It no longer writes harm in a fight. Code writes the
   beat, one line for each turn (#400, `docs/design/round-pages.md`).
5. **Commit (code).** The round ends: round timers expire, and the end of the fight is checked.
6. **Narrate, illustrate.** As today, with the round's facts in initiative order.

The page shows the dice in initiative order, under the name of whoever rolled.

## 2. What exists today (read from the code, 9 Dec)

- `World.Combat : Combat option` with `{ Round; Order; Initiative }` and the event `CombatSet of Combat
  option` exist, but no code emits `CombatSet`. No stored log holds one, so the shape can still change
  without a log migration. It is still a Core contract change, so it needs a DECISIONS entry.
- `Turn.fs` already plans for this: "foes' actions use the same type (`PlannedAction`), so a combat round
  is just a longer action list". `Page.Actions` holds party actions, then (Phase 5) foes' actions.
- Foes never act. In 17 dev story runs, about 20 foe attacks were written by the Resolver as hazard
  `Damage` (PROGRESS, 9 Dec, hazard data).
- **There are no zones in the code.** Close / near / far is only a planned cut (PLAN, `rules-cuts.md`).
  §8.4 defines the smallest version that combat needs.
- `Mechanics.step` assumes the party is the attacker. It refuses an attack on anyone who is not Hostile and
  not named. A wolf attacking Bram would be refused, because Bram is Friendly.
- `Pipeline.interpret` turns any non-party action into `Impossible` (`partyOnly`).
- One `Rng` per page (`Rng.forPage seed page`). Draw order is the replay. The review's `Rng.forPageMixed`
  is proposed but not wired.
- `Decide` rejects `Damage` to anyone attacked on the page (one path per mechanic). In a round, nearly
  everyone is attacked.
- Model output: every union case in a schema needs a field. A bare-string case among object cases was
  always chosen (Turn.fs). Lists are capped at 16, and a list at the cap is resampled as a loop.
- NPCs do not keep their stat-block key (`Decide.newNpc`), so code cannot look up their XP value or
  multiattack later.
- Slash commands (#89) have one default actor per turn (`Commands.defaultActor`). Part B leaves an actor
  picker as a follow-up.
- `Setup.OpeningSpec` has no NPCs, so no opening starts with foes present.

## 3. When a fight starts and ends

### 3.1 Start

Attitude alone cannot start a fight. Everyday people still arrive Hostile at times (the hostile check
reduced it from 14 to 1 per dev run, but not to 0), and the id enum forces a target even when the player
names a foe that does not exist. So there are only two ways a fight starts:

1. **A party attack (code).** An `Attack` action by a party member, from the Interpreter or `/attack`,
   passes the existing target guards (present, alive, not a companion, Hostile or named). The page becomes
   **round 1**. Code rolls initiative before the mechanics. The combatants are the target plus every
   present NonPlayer who is alive and Hostile after the attack. The attacked target turns Hostile, as it
   does today.
2. **A Resolver proposal (model proposes, code decides).** A new op:
   `StartFight of foes: CharacterId list * surprised: bool * reason: string`. Use it for an ambush or for
   foes who strike first. Code accepts it only when every foe is present, alive, NonPlayer and Hostile
   after the page's other ops. On a calm page (`Hostility.calm`), each foe also goes through the hostile
   side question that already exists (ENEMY / NOT), and a confident NOT rejects the op. On acceptance,
   initiative is rolled at commit, and round 1 is the **next** page. `surprised = true` gives the party
   Disadvantage on initiative (the SRD 5.2.1 surprise rule; there is no surprise round). The page that
   started the fight ends on the cliffhanger, and the player answers it.

The Resolver prompt gains one line saying that a creature's attack is never `Damage`; it is `StartFight`.
The labelled items in §10 check this.

**This changes the Resolver on every page.** Unlike the Interpreter's combat call, it gets no byte-identity
guarantee: `StartFight` enters the `Op` schema on every exploration page, and the new line changes the
system prompt. Ticket 6 is a measured prompt and schema change:
- its gate is written in PROGRESS before any live run;
- same-session Resolver main and confirm runs compare it with the head build;
- the `compass` cassette is re-recorded;
- the story run checks OpRejectionFirst and `FoeAttackAsHazard`.

Asking the hostile question about a character who already exists (today it only asks about creations) is
a new use, so it gets its own blind cases before it is trusted.

On a round page, `StartFight` is hidden from the Resolver's schema, not rejected, so it cannot cost a
repair. `Schema.forType` takes a set of hidden cases per call; `[<ModelHidden>]` (§5) is the always-hidden
form. Only one fight runs at a time, in the party's place.

### 3.2 End

Code checks for the end after the round's mechanics and again after the Resolver's ops:

| End | How it happens | Code's test |
|---|---|---|
| **Won** | Foes are down, dead, fled or yielded | No combatant on the foe side is present, alive (not Down or Dead) and Hostile |
| **Foe flees** | Its morale breaks (#100, §6), or the Resolver asks `MoveCharacter` for a combatant | The foe leaves the fight (`CombatantLeft Fled`); the fight goes on if other foes remain |
| **Foe yields** | Its morale breaks (#100, §6), or the Resolver asks `SetAttitude` away from Hostile | Allowed only with a cause this round (below); it turns non-Hostile and stays in the order (XP, #101) |
| **Parley (truce)** | A party member talks (a Persuasion, Deception or Intimidation check, or a talk order); the Tactician may answer with `Yield` for each foe | Ends as Won/Truce when the last Hostile foe yields |
| **Party flees** | The orders' `Leave` names an exit, or a member has a `Flee` order (#397); the others go too, whatever they do first | At the end of the round, after every foe's turn: `PartyMoved` (the fallen are carried, as today). End: Fled |
| **Party yields** | Every party member who can act has a `Yield` order | End: Surrendered. The Resolver writes what the foes do with captives (Restrained, items taken) on that page |
| **Party falls** | Every party member is Down or Dead | **Ryan's call** (D3 in §11) |

**Calm-down needs a cause.** On a round page, a `SetAttitude` that moves a combatant away from Hostile is
accepted only if one of these is true this round:
- a party member's social check or contest succeeded;
- the foe's own order was `Yield` or `Flee`.

Otherwise it is rejected with a reason ("the wolf has no cause to stop fighting"), and the repair pass sees
the reason. This stops the model from ending fights it finds dull.

**Flee is a party act.** The party never splits. When a member stays to fight (`Leave` is null), one who runs alone is
turned down ("the party leaves together"). The foes still take their turns in the round the party leaves.
**Leaving is movement, so each member still has an action (#397).** One with no other act takes the Disengage: no foe
gets a parting hit on them (Ryan: "Yes, no parting hits"). Words, a potion, a Bonus Action feature and an act the rules
forbid are no other act. A member who strikes, casts, shoves, dodges or tries something and then leaves can be struck:
each foe that was Close when the round began, still is, and can act makes one opportunity attack on the weakest of them
(D4, #109). One who cannot act is carried, and nobody strikes at them. Pursuit is the DM's call and is not in code yet. Foes who stay
keep their attitude, so going back starts a new fight.

There is no round cap in code. A fight longer than 10 rounds is counted (`StuckFights`, §10).

## 4. Initiative and combat state

Initiative is a Dexterity check (SRD 5.2.1): d20 plus the Dexterity modifier, with Disadvantage for the
surprised. Foes from the same stat block share one roll (the SRD allows it, and it keeps the page short).

Ties are broken by Dexterity score, then party before foes, then by id. The SRD leaves ties to the players
and the DM; code must decide so that replays stay fixed.

**Types (replace the unused `Combat` in World.fs):**

```fsharp
/// Whose side a combatant fights on. NPC allies are Party (they arrive in a later ticket).
type Side =
    | PartySide
    | FoeSide

/// Distance from the party (a non-party combatant only; the party is one group). See §8.4.
type Zone =
    | Close   // within reach: melee works; ranged attacks have Disadvantage
    | Near    // a move away: a melee attack first closes the distance
    | Far     // ranged only, at Disadvantage (long range)

type Combatant =
    { Id: CharacterId
      Side: Side
      Initiative: int     // the total; the page keeps the roll
      Zone: Zone option } // None for party members

/// A condition that ends at the end of a round, not at a minute of game time (§8.3).
type RoundTimer =
    { Who: CharacterId
      Condition: Condition
      EndsAfterRound: int }

type DeathSaves = { Successes: int; Failures: int }

type Combat =
    { Round: int                          // the round the next page plays
      Order: Combatant list               // initiative order, highest first
      Timers: RoundTimer list
      DeathSaves: Map<CharacterId, DeathSaves>
      StartedOnPage: int }
```

**Events (replace `CombatSet`).** Evolve only copies values in. Every number is decided by `Decide` or
`Mechanics`.

```fsharp
| FightBegan of Combat                          // order and initiative already rolled
| RoundBegan of round: int
| CombatantJoined of Combatant                  // reinforcements; initiative rolled by code
| CombatantLeft of who: CharacterId * how: LeftHow   // Fled | Yielded
| ZoneChanged of who: CharacterId * zone: Zone
| RoundTimerSet of RoundTimer
| RoundTimerCleared of who: CharacterId * condition: Condition
| DeathSaveRolled of who: CharacterId * tally: DeathSaves   // tally after
| FightEnded of FightEnd                        // Won | Fled | Surrendered | PartyFell; Combat -> None
```

All combat state lives in events, so tearing out a page and forking a story both work mid-fight.

**Log rule.** New events and new union cases (`ActionKind`, `RollResult`) do not break old logs. New record
fields are options (missing = None). `CombatSet` can be removed because no log contains it. A DECISIONS
entry confirms this with a grep of `stories/` and the eval runs. None of this needs a `LogVersion` bump.

**Character:** add `StatBlock: string option` (missing = None). `Decide.newNpc` sets it. Code needs it for
fight XP and multiattack.

**Invariants (new):**
- every combatant exists and is at the party's place, or has left;
- at most one fight at a time;
- a fight has at least one foe when it begins;
- a combatant who is Down or Dead takes no turn;
- `DeathSaves` only for Down party members, with each count from 0 to 3.

## 5. Party orders: one message, several characters

**Model-facing type (combat only):**

```fsharp
type OrderKind =
    | Attack of target: TargetId * weapon: ItemId option
    | Check of reason: string * check: CheckKind * difficulty: Difficulty   // rolled Normal by code (#116)
    | Contest of check: CheckKind * opponent: TargetId * opposing: CheckKind
    | Dodge of reason: string
    | Flee of toward: ExitId              // an exit from here
    | Yield of words: string
    | Talk of words: string               // parley; no roll unless it is a check
    | Impossible of reason: string
    // #24 adds Cast, #27 adds Feature

type Order = { Actor: MemberId; Intent: string; Kind: OrderKind }
type RoundOrders = { Orders: Order list; Leave: ExitId option }  // Leave: the party goes out by this exit (#397)
```

Every case has a field, and there is no movement field. Code infers movement (§8.4).

**Role ids.** `Schema.idEnum` gives every field of one type the same list: every `CharacterId` field gets
every character, and every `LocationId` field gets every place. So the combat types use role id types,
single-case wrappers that code maps back to `CharacterId` / `LocationId`:
- `MemberId`: party members who can act;
- `FoeId`: foes in the fight who can act;
- `TargetId`: combatants on the other side who are still in the fight, built per call (for the Tactician,
  the standing party members only, if D2 is accepted);
- `ExitId`: exits from the party's place, as the players see them;
- `AttackName`: §6.

`Schema.Ids` gains these lists, built by `Ids.forFight world combat`, not `Ids.ofWorld`. An empty list
drops its case, as today (no exits: no `Flee`).

**Keep the exploration Interpreter byte-identical.** `Interpretation` and its `PlannedAction` / `ActionKind`
schema must not change. Some new cases are stored on `ActionKind` (`Dodge`, `Flee`, `Yield`, and `Strike`
for foes), so `Schema.fs` gains a way to hide them from a model schema: a `[<ModelHidden>]` attribute on a
union case. Core has no dependencies, so the attribute is defined in Core. The combat call uses
`RoundOrders`, and code maps each `Order` to a `PlannedAction`. Proof: `RPGGen.Eval dump` before and after
gives the same exploration schema, and the `compass` cassette replays unchanged.

The orders call is the same Interpreter agent and temperature, with its own instructions (`Prompts.orders`):
"It is round N of a fight. Write one order for each party member the player gives one to." The state
slice adds the round block: the order of battle, each combatant's state, and the zones.

**Code after the call:**
- `dropUnasked` and the object check apply as they do today. Group words ("we fight") give every member
  an order.
- `partyOnly` stays: the player's words drive only the party.
- One order per member. A second order for the same member is refused ("one action per round"), and the
  refusal counts as an impossible act for #28.
- **Defaults.** A member who can act and has no order gets one from code, marked as defaulted on the page:
  - if they attacked last round and that target is still a standing foe, they attack it again with the same
    weapon;
  - otherwise they Dodge.

  This is **Ryan's call** (D1). Since #297 (22 Dec) the DM asks first, once a page, when the words give
  nobody anything to do or a typed command leaves a member out (`docs/design/unclear-action.md`). Otherwise the default
  plays at once.
- A member who is Down makes a death save on their turn (code, §8.1), whatever the player wrote for them.
  The page shows why the order was set aside.

**Round 1 of a fight started by a party attack.** The page's actions came from the exploration
Interpreter. Code keeps them as orders and gives the other members their defaults. The player gets a
combat schema from round 2 on.

**As built (#27, class features; `docs/design/class-features.md`).** `OrderKind.UseFeature` is in the schema only
when the player's words name a feature a member has. One order per member stays: a feature order also carries
the foe the member strikes (`attack`, `weapon`), and `Orders.toActions` stores the feature and then a plain
`Attack`. The round plays a member's Bonus Action feature, then their action, then Flurry of Blows; a second
action or a second Bonus Action is refused. A member whose only order is a Bonus Action feature gets code's
default action as well (D1).

## 6. Foe turns

**Built instead (#100, 10 Dec; Ryan in #130): foe AI in code, no Tactician.** The Tactician below is not built; a
model call may be trialled later. Code (`Core/Tactics.fs`, `Combat.foeOrders`, `Combat.morale`) does this:

- **Temperament** is stat-block data (`Srd.StatBlock.Temperament`; none or unknown: Disciplined):
  | Temperament | Blocks | Target weights | Morale |
  |---|---|---|---|
  | Mindless | skeleton, zombie | whoever struck it 3, others 1 | never checks |
  | Pack | wolf, giant rat, brown bear | weakest 3, others 1; the pack shares one pick | checks; fails: runs, or fights on with no way out |
  | Cowardly | commoner, bandit, goblin, noble | struck it 1, weakest 4, others 2 | checks; fails: in reach yields 2 in 3, else runs; no way out: yields |
  | Disciplined | guard, priest acolyte, scout | code's spread pick (#118) 3, others 1 | checks only when its leader falls; fails: yields |
  | Cruel | bandit captain, cultist, ogre | weakest 3, others 1, a downed member 1 (#107) | checks; fails: runs, or fights on |
- **The pick** is weighted and seeded: one draw from the foe's own stream for the page, before its turn, and only when
  there is a real choice. Same seed and page: the same fight. Another page: maybe another choice.
- **Morale** (the DMG's optional rule, not in SRD 5.2.1): at the round's end, a DC 10 Wisdom save from the foe's
  stream when it dropped to half its HP or fewer this round (#154: 3/4 at Gentle, 1/4 at Hard), or its leader fell this round. Each trigger happens once,
  so no state is stored. The leader is the foe with strictly the most stat-block XP (a captain among bandits).
- **Running:** `CombatantLeft Fled`, then `CharacterMoved` through the first unlocked way out (hidden ones too). No
  opportunity attack on a fleeing foe (a cut). **Yielding:** `AttitudeChanged Indifferent`; it stays in the order and
  counts for XP, as #101. A foe that fled is kept in `Combat.Fled` and counts for XP (#136, §7). When every foe
  has fled the fight ends Routed, with XP for the foes that fled; some fled and the rest down: Won, XP for both.

The design as first written:

**The Tactician** is a new model call, once per round, before the mechanics. It sees:
- the round block: order of battle; each combatant's side, zone, conditions and HP in words (unhurt, hurt,
  badly hurt, down);
- each foe's attack lines (name, melee or ranged, to-hit, damage dice) and its multiattack;
- the party's orders this round, as intents.

It never sees the seed or any dice to come.

```fsharp
type FoeKind =
    | Strike of target: TargetId * attack: AttackName   // AttackName: enum of this fight's attack lines
    | Dodge of reason: string
    | Flee of reason: string
    | Yield of reason: string
    | Other of reason: string                           // shouts, holds, threatens: no roll

type FoeOrder = { Foe: FoeId; Intent: string; Kind: FoeKind }
type FoeOrders = { Orders: FoeOrder list }
```

`AttackName` is a new id-like type. `Schema.Ids` gains `Attacks`, the names of every foe's attack lines in
this fight, so the model cannot invent one. Combatants are capped at 8 per fight (code refuses to add more
with a reason), which keeps every list well under the 16-item cap.

**Code rolls and checks:**
- **Attack line, Multiattack and the creature's own abilities.** As built since #346, code takes them from the stat
  block (`Sheet.turnAttacks`, `Srd.StatBlock.Traits`), and no order names a line:
  `docs/design/creature-abilities.md`.
- **Missing and broken orders.** A foe with no order, or with a second order, gets code's default: Strike
  a standing party member with its first valid line, spread across the party (#118: the member fewest foes
  go for this round; ties to whoever attacked it last round, then its last target, then the lowest HP). If a target has
  gone Down, Dead or out of the fight by the foe's turn, code retargets to another standing party member,
  or else the foe Dodges. If the Tactician's reply cannot be parsed after the resample, every foe gets the
  default and the page goes on. This is counted, and it is not a TurnFailure.
- **Side-aware guards.** In `Mechanics.step`, the "not hostile and not named" guard applies only to party
  attackers. A foe may Strike only a combatant on the other side.
- **Saves.** When a party spell (#24) forces a save, code rolls it for the foe from its sheet
  (`Sheet.checkBonus (SavingThrow ability)`; stat-block save proficiencies are already in
  `SaveProficiencies`). None of the 15 stat blocks has an attack that forces a save. A later data ticket
  adds `Save of ability * dc * effect` lines when a stat block needs one.
- **Downed party members.** The Tactician's `TargetId` list leaves out Down party members while any
  member stands. This is **Ryan's call** (D2). In the SRD, a melee hit on an Unconscious creature is a critical,
  which is two death-save failures.

## 7. One round per page: the record and the page

**Page (new option fields):**

```fsharp
Round: int option              // the fight's round on this page; None outside a fight
Defaulted: CharacterId list option   // members whose order came from code
```

- `Actions` are stored in **initiative order** on a round page. This is a change to Turn.fs's comment
  ("party, then foes").
- `Rolls` come out of the mechanics in the same order.

**RollResult (new cases):**

```fsharp
| Initiative of who: CharacterId list * roll: D20 * total: int   // a shared roll lists every member
| DeathSave of who: CharacterId * roll: D20 * tally: DeathSaves
| Skipped of who: CharacterId * reason: string                  // Down, Dead, Stunned...: not a Refused
| Closed of who: CharacterId * toward: CharacterId * zone: Zone // spent the turn closing in (§8.4)
```

`Skipped` and `Closed` keep lost or spent turns out of the refusal counts. Today a Stunned member's action
is `Refused`, and the eval counts it as a refusal.

**Dice streams.** Non-combat pages roll as today, from the page's `Rng`. On a round page, every combatant
draws from **their own stream**: `Rng.forPage` of the seed mixed with a hash of the combatant's id. A
combatant's rolls then depend only on their own draws on that page. A second d20 for Disadvantage, or a
turn lost to going Down, moves nobody else's dice.

**Initiative** has its own streams: one per roll group (a party member, or the foes of one stat block), keyed
by the group. Adding a foe, or surprise's second d20, then changes only that group's roll. (Changed in #96: the
first draft's single stream drawn in id order could not promise that; DECISIONS 9 Dec.)

This does not keep old pages identical: on a page that has an Attack, the foes now act. Ticket 5a
re-baselines with its gate written first. If `Rng.forPageMixed` is wired first (the review's proposal), the
streams derive from it.

**Consumers of rolls:**

| Consumer | Change |
|---|---|
| `Prompts.rolls` | Lines grouped by turn in initiative order ("Wolf, on its turn: bites Bram..."). This text feeds the Resolver and Narrator, so it is a prompt change: eval run ids are needed |
| `Prompts.facts` | Renders the combat events: fight began, round N, joined, left, death save, fight ended |
| `StoryView.rollViews` / `RollView` | New fields `Side` ("party"/"foe") and `Turn` (the actor's name), `Round` on `PageDice`; cases for initiative, death save, skipped |
| `web/src/pages.ts` | On a round page, a small "order of battle" strip under the running head (names in order, the current HP word). Under it, the dice row grouped by turn: each group has the actor's name and its seals. Foe seals are a darker wax. Round 1 shows the initiative seals first. The dice tray (`Rolled` event) lists the lines in order while the page is being written |
| `src/RPGGen.Server/Bound.fs` | The printed book shows "Round N" in the running head and the dice in the same order |
| `FakeEngine` | A canned fight: three round pages with initiative, two foes, a defaulted member, a death save and a Won ending. Playwright tests use it |
| `Store` / eval `Metrics` | Round pages counted apart (§10) |

**Narrator.** The narrator gets the round's facts in initiative order and one note: "This page is round N
of the fight; tell what happens in this order." The page length band for round pages is open (D6).
`LengthOk` is reported apart for round pages until Ryan decides.

**The Resolver on a round page** keeps:
- conditions that follow from a success (a shove contest won: Prone; a grapple: Grappled);
- items (a dropped weapon, loot from the dead);
- `MoveCharacter` and `SetAttitude` for foes that run or yield (with the guard in §3.2);
- `CreateCharacter` for reinforcements: a Hostile newcomer joins at round end with initiative rolled by code;
- `Heal` from a potion used as an order;
- the summary and shot (the beat is code's since #400).

The Resolver loses, with each case dropped by code and counted (the `restTime` / `fallDamage` pattern, not
a rejection):
- `Damage` to any combatant: "in a fight, harm comes from the dice" (`harmdropped`). `Fall` stays, for a
  shove off a ledge.
- `AwardXp` on the page where a fight ends (`xpdropped`): code awards fight XP. The sum is the stat-block
  XP of every foe defeated (Dead, Down, Yielded or Fled; Fled from `Combat.Fled`, #136), shared among the party members who are not Dead,
  rounded down. This uses the existing `XpGained` and `LevelGained` paths. The Resolver set's `xp` label
  must then also count `XpGained` events. That is a scorer change, in its own commit (ticket 11b), before
  ticket 5a.
- `StartFight` (hidden from its schema on round pages, §3.1).

## 8. Interactions

### 8.1 Death saves (#26)

- **In a fight.** A Down party member's turn is a death save (SRD 5.2.1): d20 from its own stream; 10 or
  more is a success; 1 counts as two failures; 20 wakes them with 1 HP and they act from the next round.
  Damage while Down is one failure, and a critical is two. Three successes: Stable (the tally stays at 3
  successes, and the turns are Skipped "stable"). Three failures: Dead. A Medicine check DC 10 (Easy) on
  them as an order stabilises them, and so does any healing.
- `Decide.damage` gains the failure rule. Its massive-damage rule (overflow ≥ max HP kills) stays.
- **Outside a fight** (D5, Ryan in #110: by the rules). One death save per page, from the page after the fall,
  until stable, healed or dead; the tally lives on the character sheet, so it outlives a fight. A rest wakes
  only the stable. A PartyFell ending makes the dying stable (D3). Built in #26 (DECISIONS 10 Dec).

### 8.2 Spellcasting (#24)

- `OrderKind` gains `Cast of spell: SpellName * target: CharacterId option` (an enum of the actor's known
  spells, so the model cannot cast a spell the sheet lacks). #24 owns the spell data.
  **As built (#119, DECISIONS 10 Dec):** `Cast of spell: SpellId * targets: FighterId list`. The enum is the
  spells of every member who can act (one list per call); code refuses a spell the actor does not know.
- On the turn: code checks the slot (`Resource`). A spell attack uses `Checks.attack` with the spell attack
  bonus. A save spell rolls the foe's save from its sheet. Damage goes through `Decide.damage`.
- **Range** maps to zones: Touch/Self = Close; up to 60 ft = Near; beyond = Far.
- **Concentration:**
  - one spell at a time, held on the character (option field `Concentrating: string option`);
  - a Constitution save on damage, DC max(10, half the damage), rolled in the damage path;
  - durations in a fight are round timers (§8.3).
- Casting outside a fight stays a one-page action.

### 8.3 Conditions with round-based expiry (#1 is a dependency)

`GameTime` is whole minutes, and a round is 6 seconds. So inside a fight:
- a condition's duration is counted in rounds;
- `AddCondition(minutes = m)` becomes a `RoundTimer` ending after round `current + 10m`;
- "until the end of its next turn" effects on a condition (some spells) end after the next round;
- the `Conditions` map keeps `None` for them while the timer runs.

**Dodge is not a condition and has no timer.** As in the SRD, a Dodge starts on the dodger's turn and lasts
until the start of its next: attacks against the dodger have Disadvantage, and its Dexterity saves have
Advantage. Code keeps no state: it reads last round's Dodge from the previous round page's orders (#123;
the earlier "whole round" cut is gone).

At each round's end, `Decide` emits `ConditionRemoved` and `RoundTimerCleared` for timers that are up.
When the fight ends (#142; the rule and its reasons are in docs/design/conditions.md §3):
- the clock advances 6 seconds for each round played (the clock has had seconds since #1; the first draft's
  "ceil(rounds / 10) minutes, at least 1" would end every 1-minute spell at the end of a two-round fight);
- each remaining timer becomes a minute expiry (`ConditionTimed` with `until` = the minute reached, rounded up,
  plus ceil(left / 10)).

This holds whichever way Ryan decides #1. If he chooses "each page advances a minute or two", round pages
are exempt: a round is 6 seconds, and the fight-end advance covers their time. #1 should still be decided
before ticket 8, because conditions that stop a member acting need an expiry either way.

### 8.4 Zones (new; the smallest version)

- Each non-party combatant has a zone relative to the party: Close, Near or Far.
  - `StartFight` sets Near by default.
  - A Resolver `MoveCharacter` within the place is not a zone change. The Tactician's intent moves foes:
    Strike melee from Near closes to Close.
- **Melee** needs Close. A melee attack or Strike on a Near target first moves it to Close (move + action,
  as the cut list says). On a Far target, the turn is spent closing to Near: a `Closed` result ("closes the
  distance"), shown on the page but not counted as a refusal.
- **Ranged:** Disadvantage if any standing enemy of the attacker is Close (SRD: ranged attacks in close
  combat), and Disadvantage at Far (long range). The bands are not distances. The SRD's normal and long
  ranges map onto them: normal = Near, long = Far.
- Sneak Attack (#27) uses "an ally Close to the target" as its ally test.
- Party members have no zone (the party is one group). A party member at range is "Near" only in prose.
  Splitting the party into zones is a cut.

### 8.5 Slash commands (#89)

Commands skip the Interpreter. A round given wholly by commands is decided entirely by code except for the
Tactician. That suits eval scripts and the fake engine.

- New verbs: `/dodge`, `/flee <exit>`, `/yield`; `/cast <spell> [at <target>]` comes with #24.
- `/attack` completes from the foes in the fight, with zones shown ("wolf (near)").
- **Several orders in one line:** `/attack wolf; mira: /dodge`. Each part may start with a party member's
  name and a colon; a part without one is for the default actor. Members not named get their defaults
  (§5). This also covers the actor picker left open by #89 part B. A free-text line still goes to the
  Interpreter; commands and free text do not mix in one line.
- A refused part refuses the whole line, with its reason by the quill, as part B does today.
- Completions use the players' view only: no hidden exits, and no foe the party has not met.

## 9. Pipeline shape (`Pipeline.turn` on a round page)

```
world0.Combat = Some combat  (or this page's party Attack starts one: initiative first)
1. orders    = Commands.ofInput | interpretOrders (RoundOrders schema) -> dropUnasked, objects, partyOnly
               -> Combat.withDefaults (code) -> death saves for the Down
2. tactics   = Tactician (FoeOrders schema) -> Combat.checkFoeOrders (code: fallbacks counted)
3. mechanics = Combat.round rng streams world orders   (initiative order; Skipped; zones; end-of-round)
4. resolve   = Resolver + Prompts.combatNote (harm/xp dropped, StartFight rejected, calm-down guard)
5. commit    = round-end events (timers, fight end, XP)  -> Narrate (round facts in order)
```

The mechanics stays pure and lives in Core. The new module is `Core/Combat.fs`: begin, withDefaults,
checkFoeOrders, round, end. `Mechanics.run` is untouched outside a fight.

Timings gain `tactics`, `defaulted`, `foefallbacks`, `harmdropped` and `xpdropped`.

## 10. Evals (#28)

Discipline (CLAUDE.md): measure noise first; frozen sets; never change a metric in the same commit as what
it scores; prompt or model changes cite a run id.

**Existing scenarios are not edited.** Their pages with an Attack will change once foes act. That is
expected, and it is handled by a re-baseline with its gate written first (ticket 5a), not by editing them.
Heldout stays as it is.

**#28 and the dev set.** PLAN Phase 5 and #28 add adversarial rules scenarios to the dev set, in their own
commit. That stays. Those scenarios are about rules outside a fight (casting with no slots, items nobody
holds, impossible feats). New dev files shift every pooled dev mark, so that commit comes with a fresh dev
baseline on the same build, run twice for noise. Fights go in a separate folder (below), beside the dev
set rather than in it: a fight's length varies by seed, and round pages would move the Phase 1 marks for
reasons that have nothing to do with a change under test. The fight-specific adversarial lines (attack
twice in a round, act while down) live in the orders set (below).

**Decisions are taken on labelled one-round fixtures.** A fixed 12-line script cannot follow a fight of
unknown length. Each set has dev items for building and blind items written by a subagent that never sees
the prompts, each in its own commit before the code it scores. The fixtures are mid-fight worlds built with
setup ops (round state, foes, zones), like `tam-nets`.

1. **Orders set** (combat Interpreter):
   - inputs: one member named; "we fight"; two members with different acts; nobody named; flee; yield;
     parley; and the adversarial lines for #28: attack twice, cast with no slots or no spell, attack someone
     not here, use an item nobody holds, a claimed impossible feat.
   - labels: per member, the kind and target; defaulted members; `impossible-accepted`.
2. **Tactics set:**
   - labels: valid order with no code fallback; target standing; ranged line at Far and melee at Close;
     no attack on a downed member while others stand (if D2 says so); yields or flees when the side is
     clearly lost (a soft label, information only).
3. **Resolver fight items:**
   - an ambush gets `StartFight`, and a calm meeting gets none;
   - a foe's attack on a calm page is not written as Damage;
   - calm-down without a cause is not asked;
   - a round's harm is not written as Damage (counted as dropped).

**Story guards: a new `evals/scenarios/combat/` folder** (not dev, not heldout), frozen in its own commit.
- Openings with foes present: `OpeningSpec` gains an optional NPC list, or the scenario carries setup ops.
- Script lines stay sensible whatever the round: "We keep fighting", "Mira tends Bram", "We fall back to
  the stair", "Bram tries to talk them down". The player-bot persona comes later.
- 3 seeds, run twice for the noise floor before any change is judged.

**Metrics** (one commit, before the ticket whose prompts they judge). Every existing mark is reported apart
for round pages and other pages, so a round's length and rejections do not move the Phase 1 marks.
- `RoundPages`, `FightsStarted`, `FightEnds` by kind, `RoundsPerFight` (median, max), `StuckFights`
  (more than 10 rounds).
- `FoeFallbacks` (per foe turn), `TacticianFailures`, `Defaulted` (per party turn): descriptive first; a
  mark after the noise is known (proposed: fallbacks ≤ 5%).
- `HarmDropped`, `XpDropped`: per round page.
- `FoeAttackAsHazard`: on non-round pages, weapon-type `Damage` (piercing, slashing, bludgeoning not from a
  Fall) while a Hostile NPC is present. Baseline about 20 in 17 runs; it should fall once `StartFight`
  exists.
- `ImpossibleAccepted` on the orders set's adversarial items (#28's score).
- `PcDowns`, `PcDeaths`, `PartyFell`: how deadly the book is. Information for Ryan.

## 11. Decisions for Ryan (decision tickets, with proposed rules-cuts rows)

| # | Question | Proposal | Rules-cuts row if accepted |
|---|---|---|---|
| D1 | What does a member the player did not mention do? | Repeat last round's attack if its target still stands; else Dodge. Shown as "(no order given)" | "A member without an order keeps attacking the same foe, or dodges" |
| D2 | Do foes attack a downed member? | Not while another member stands | "Foes ignore the fallen while anyone still fights" |
| D3 | The whole party is down | The fight ends (`PartyFell`). The next page is the aftermath: the Resolver chooses capture or being left for dead. The downed are stable. If all are dead, the story's last page | "A beaten party is captured or left for dead, not finished off" |
| D4 | Fleeing | **Decided (Ryan, 9 Dec, #109): by the rules.** Each foe that was Close when the round began (#397), and can act, makes one opportunity attack as the party leaves its reach, on the weakest standing member who did something else than leave (#397); the foes get their turns in the round the party leaves. Pursuit is the DM's call: not in code yet (after a Fled ending the Resolver may move foes) | Played in #99 (5a) |
| D5 | Death saves outside a fight | Decided (Ryan, #110): by the rules, one per page until stable, healed or dead | Replaces the Phase 1 row |
| D6 | Round page length | Measure first (band 90-160 words, reported apart); decide after the first combat runs | - |

Also new rows with no choice in them:
- "Zones are per foe, relative to the party";
- "Foes of one kind share an initiative roll" (SRD option);
- "At most 8 combatants in a fight";
- (dropped, #123: Dodge follows the SRD.)

## 12. Staged plan (tickets)

Each ticket is shippable and testable alone: Core with Expecto/FsCheck, Engine with cassettes, UI with the
fake engine and Playwright. Tickets 1-4 change no behaviour, so the cassettes replay unchanged.

| # | Ticket | Tested by |
|---|---|---|
| 1 | **Combat state, events and the page record.** Replace `Combat`; new events; Evolve; `Character.StatBlock`; `Page.Round`/`Defaulted`; the new `RollResult` cases with their minimal handling in `StoryView.rollViews`, `Prompts.rolls`/`facts`, `Bound.fs` and the eval metrics (warnings as errors make these one commit); invariants; DECISIONS (contract change) | Fold and JSON round-trip properties; invariant tests; cassette unchanged |
| 2 | **Initiative and the round runner (pure).** `Core/Combat.fs`: begin (shared rolls, surprise, ties), round in initiative order, side-aware guards, `Skipped`, `Closed`, page-local Dodge, defaults for members and foes, zones (move then strike), round end; per-combatant dice streams | Unit tests with fixed Rng; properties (order is a permutation; nobody Down acts; one combatant's extra d20 moves no one else's dice) |
| 3 | **Stat-block attacks.** `Strike` by line name, `Sheet.attackLine`, multiattack data from the SRD, line fallback, fight XP | Tests pinned to the SRD text |
| 4 | **Combat-only model schemas.** `[<ModelHidden>]` and per-call hidden cases in Schema.fs; role ids (`MemberId`, `FoeId`, `TargetId`, `ExitId`, `AttackName`) and `Ids.forFight`; `RoundOrders`, `FoeOrders`; combatant cap | `dump` shows the exploration schemas byte-identical; schema snapshot tests |
| 5a | **Wire round pages, foes on code's defaults.** A party attack starts a fight; the orders call, round mechanics with code's default foe orders (no new model call), Resolver combat note and drops, narration facts; timings. Gate written first; dev re-baseline | New `skirmish` cassette; `compass` replays unchanged (it has no Attack); dev and combat-scenario runs against the gate |
| 5b | **The Tactician.** The foe-orders model call, measured against 5a's baseline (fallbacks, fight endings, deaths) | Tactics labelled set (dev, then blind); cassette re-record; combat-scenario runs |
| 6 | **Ambush and endings.** `StartFight` op (surprise; hidden on round pages; the hostile question on calm pages, with blind cases for existing characters); flee, yield, parley, party yields; calm-down guard. A Resolver change on every page: gate written first, same-session Resolver main and confirm runs, `compass` re-recorded | Core tests; Resolver fight items (own commit first); story run |
| 7 | **The round on the page (rendering).** `pages.ts` order strip and grouped seals, `Bound.fs` running head, the dice tray, fake engine fight | Playwright on the fake engine; screenshots |
| 8 | **Round timers** for conditions; fight-end clock and conversion back to minutes. After #1 is decided | Core tests (a 1-minute stun ends after 10 rounds) |
| 9 | **Death saves in fights (#26).** Turn = save; damage while down; stabilise by Medicine or healing; stable at fight end | Core tests over fixed rolls; a fake-engine page |
| 10 | **Commands in fights.** Several orders per line, `/dodge` `/flee` `/yield`, foe completions with zones | Core parse tests; Playwright |
| 11 | **Fight eval sets.** (a) fixtures and the orders, tactics and Resolver labelled sets, dev and blind; (b) metrics, and the `xp` scorer counting `XpGained`; (c) `scenarios/combat` and openings with foes; (d) noise runs. (a) and (b) land before 5a | Eval tests; noise runs with run ids |
| 12-17 | **Decision tickets D1-D6** for Ryan | - |

Order: 1 → 2 → 3 → 4 → 11a/b → 5a → 5b → 6. Tickets 7, 8, 9 and 10 follow 5a and can run in parallel; 7
can start on the fake engine after 1. #24 (spells) and #27 (features) plug into `OrderKind` and the round
runner after 5a.

## 13. Advisor feedback (9 Dec) and how the design answers it

The advisor reviewed the approach before the doc was written. Its main points, and where each is answered:

1. **Start from what Phase 1 already settled** (`World.Combat`, `CombatSet`, `PlannedAction` for foes, the
   order of `Page.Actions`), and name any departure as a contract change. See §2, §4 and §7: `CombatSet`
   was never emitted; the departures are listed and go to DECISIONS in ticket 1.
2. **Schema shape:** every new case needs a field; keep the exploration request byte-identical; keep lists
   well under the 16 cap. See §5 (`[<ModelHidden>]`, dump proof) and §6 (cap of 8 combatants).
3. **Party-sided guards** in `Mechanics.step` and `partyOnly`, and lost turns are not `Refused`. See §6 and
   §7 (`Skipped`).
4. **Monster attack choice:** `Attack` carries an item, and `attackWith` with None takes the first line;
   there is no multiattack. See §6 (`Strike`, `AttackName`, multiattack data).
5. **Dice stream:** non-combat pages must roll as today, and old Attack pages will change, so re-baseline
   with a gate written first. See §7 (streams) and ticket 5.
6. **Round expiry** must hold whichever way #1 is decided. See §8.3.
7. **Zones do not exist in the code.** See §2 and §8.4.
8. **One path per mechanic:** what the Resolver still does, what replaces foe attacks as hazards, and who
   awards fight XP. See §7 (keeps and drops) and §3.1 (`StartFight`).
9. **Fight start cannot key on attitude alone.** See §3.1.
10. **Whole party down, and attacks on the fallen,** are Ryan's calls. See D2 and D3.
11. **Log rule:** say option field or LogVersion bump; all combat state in events. See §4.
12. **Evals:** fixed 12-line scripts break on fights of unknown length, so use one-round labelled fixtures
    (dev and blind) for decisions and new openings as story guards. Never touch the frozen sets. Report
    round pages apart. See §10.
13. **Name every consumer of rolls.** See the table in §7.

Second review, of the written draft. Four mechanisms did not work against the code, and were changed:

14. **Enums are per type, not per field.** `Schema.idEnum` gives every `CharacterId` field the same list,
    so a party-only actor, a foe-only id or "no downed targets" could not be expressed. Role id types and
    `Ids.forFight` were added (§5, §6).
15. **Dodge had no home.** It is not a condition, so a round timer could not hold it. Ending it at round end
    would also protect a late dodger from almost nothing. Now a declared Dodge covers its whole round,
    page-local (§8.3).
16. **The dice-stream claim was false.** With one party stream, a member going Down or a second d20 for
    Disadvantage shifted everyone's later draws. Now there is one stream per combatant per page, and
    initiative is drawn in id order (§7).
17. **The Resolver had no byte-identity treatment.** `StartFight` and the new prompt line change it on
    every page. Ticket 6 is now a measured change with a written gate, same-session Resolver runs and a
    cassette re-record. `StartFight` is hidden on round pages, not rejected. The hostile question about
    existing characters needs its own blind cases (§3.1).
18. **Ticket plan.** The new `RollResult` cases and page fields land in ticket 1, since warnings as errors
    force their consumers to change in the same commit; ticket 7 is rendering only. Ticket 5 is split:
    first with code's default foe orders (5a), then the Tactician as a measured change (5b). The `xp`
    scorer is in 11b. "Too far" is a `Closed` result, not a refusal.
19. **#28 wording.** Adversarial rules scenarios join the dev set as PLAN says, with a fresh baseline;
    fights get their own folder beside it (§10).
