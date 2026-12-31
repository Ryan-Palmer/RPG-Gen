# Class features in play (#27)

The Core half of #27 is on `v2`: the class tables (`Core/data/Features.fs`), the use pools as `Resource`s, and
`Decide.useFeature`. Nothing called them. This note covers the second half: how a feature reaches a page.

Rule (PLAN, 10 Dec): code owns legality, numbers and uses. The model only says "this member uses this feature".

SRD text: `.run/srd/srd.txt` in the main checkout (SRD 5.2.1); line numbers below are from that file.

## 1. The seven features

| Feature | SRD rule (line) | Mechanic in code | Uses (`Resource`) | Recharge |
|---|---|---|---|---|
| Rage (Barbarian 1) | Bonus Action, not in Heavy armor (2905). Resistance to Bludgeoning, Piercing, Slashing; Rage Damage on Strength attacks; Advantage on Strength checks and saves; no spells, no Concentration (2949-2959) | `FeatureStarted Raging`; the numbers are in `Sheet`, `Checks` and `Decide.damage` | `rage`: 2, 3 at level 3 | One on a Short Rest, all on a Long Rest |
| Second Wind (Fighter 1) | Bonus Action: regain 1d10 + Fighter level (4645) | Code rolls and heals | `second-wind`: 2 | One on a Short Rest, all on a Long Rest |
| Sneak Attack (Rogue 1) | Once per turn, +1d6 on a hit with a Finesse or Ranged weapon, with Advantage or an able ally next to the target, and no Disadvantage (5866) | Passive. `Mechanics.strike` calls `Decide.sneakAttack` after a hit | None | — |
| Bardic Inspiration (Bard 1) | Bonus Action: another creature gets a d6, for 1 hour; added to one failed D20 Test (3190, 3235) | `FeatureStarted Inspired`; the die is spent by `Decide.inspire` on the holder's first failed check | `bardic-inspiration`: Charisma modifier, at least 1 | Long Rest |
| Channel Divinity (Cleric 2, Paladin 3) | Cleric: Divine Spark (Magic action, 1d8 + Wisdom: heal, or a Constitution save for damage, half on a save) and Turn Undead (3707-3745). Paladin: Divine Sense, Bonus Action (5249-5275) | Divine Spark: code rolls. Turn Undead and Divine Sense: the use is spent and the story tells the effect | `channel-divinity`: 2 | One on a Short Rest, all on a Long Rest |
| Lay on Hands (Paladin 1) | Bonus Action: touch a creature, heal from a pool of 5 x level; or spend 5 to end Poisoned (5123, 5176-5183) | Code heals, or ends Poisoned | `lay-on-hands`: 5 x level, in Hit Points | Long Rest |
| Monk's Focus (Monk 2) | 1 Focus Point, Bonus Action: Flurry of Blows (two Unarmed Strikes), Patient Defense (Disengage and Dodge), Step of the Wind (Disengage and Dash) (4850-4906) | Flurry: two strikes. Patient Defense: a Dodge. Step of the Wind: spent, told by the story | `focus-points`: Monk level | Short or Long Rest |

Cuts that apply (`docs/rules-cuts.md`): no subclasses; a Rage lasts 10 minutes; a Bardic die lasts its hour; Divine
Spark is Radiant; Turn Undead and Divine Sense are told by the story; touch range is not checked; Sneak Attack's
"ally within 5 feet" uses zones. New rows from this note are in §6.

## 2. What the model writes

A feature the model can ask for is a row of `Features.usable`: a key, the feature, when it is used (Bonus Action or
action) and whom it is aimed at.

| Key | Feature | Time | Aimed at |
|---|---|---|---|
| `rage` | Rage | Bonus Action | — |
| `second-wind` | Second Wind | Bonus Action | — |
| `bardic-inspiration` | Bardic Inspiration | Bonus Action | Another creature |
| `lay-on-hands` | Lay on Hands | Bonus Action | A creature (the user if none is given) |
| `divine-spark` | Channel Divinity (Cleric) | Action | Another creature |
| `turn-undead` | Channel Divinity (Cleric) | Action | — |
| `divine-sense` | Channel Divinity (Paladin) | Bonus Action | — |
| `flurry-of-blows` | Monk's Focus | Bonus Action | A foe |
| `patient-defense` | Monk's Focus | Bonus Action | — |
| `step-of-the-wind` | Monk's Focus | Bonus Action | — |

Sneak Attack is not in the list: code applies it.

The schema change has the shape of #119's cast kind:

- `FeatureId` is a new id type. Its enum (`Schema.Ids.Features`) is the keys offered this turn.
- `ActionKind.UseFeature of feature: FeatureId * target: CharacterId option` (the Interpreter).
- `OrderKind.UseFeature of feature: FeatureId * target: FighterId option * attack: TargetId option * weapon: ItemId option`
  (the fight's orders call). `FighterId` is #119's type, copied word for word: anyone in the fight who is here
  and not dead.
- With no feature offered, the enum is empty, the case drops out, and the schema is the same text as before.

The model gives no amount and no heal-or-harm flag:

- Lay on Hands heals what the target is missing, as far as the pool goes. It ends Poisoned (5 from the pool)
  when the words say "poison" and the target is Poisoned.
- Divine Spark harms a Hostile creature, or one whom the words say that the hero burns, and heals anyone else.

### When a feature is offered

`ClassFeatures.offered world input members` reads the player's words outside quotes.

1. Take the members the words name, or all of them when the words name none.
2. For each, keep the usable features of their class and level whose cue the words contain ("rage", "second wind",
   "inspire", "lays her hands on", "divine spark", "channel divinity", "flurry", ...).

A feature is offered even when its uses are spent, so code can refuse it with the reason. A member who lacks the
feature is offered nothing ("Mira flies into a rage" changes nothing for a rogue). In all the frozen sets and
scenario scripts no line contains a cue, so every existing request keeps its bytes (test: `FeatureRequestTests`).

The prompt gets one note after the player's words, only when a feature is offered (`Prompts.featureNote`): what
`UseFeature` means and which member has which offered feature. The system prompts do not change.

## 3. One order per member stays

Most of these features are Bonus Actions. A barbarian rages and attacks in the same turn. The orders call still
writes one order per member (the system prompt and the list cap do not change), so the feature order carries the
attack: `attack` and `weapon` say whom the member also strikes with their action.

`Orders.toActions` turns that order into two stored actions, the feature and then a plain `Attack`. The rest of
the code sees only the two flat kinds.

The round runner (`Combat.round`) plays, for one member:

1. a Bonus Action feature, if they have an order for one;
2. their action (their first other order);
3. Flurry of Blows last, so the strikes land on the foe the action closed with. With no foe named it strikes
   the foe of the member's attack.

A second action is refused ("one action per round"), as before. So is a second Bonus Action. Divine Spark and
Turn Undead are actions: an attack beside them is refused.

A member whose only order is a Bonus Action feature still has their action. `withDefaults` gives it (D1: the
attack of last round, else a Dodge), and the page marks the member as defaulted.

Outside a fight a page has no action limit. The Interpreter writes two actions for "Bram flies into a rage and
charges the wolf", the feature first.

## 4. In code

| Step | Where |
|---|---|
| Data: the usable features, their time, aim and cue | `Core/data/Features.fs` |
| Gate | `ClassFeatures.offered` |
| One function for the page and the round: guards, `Decide.useFeature`, the refusal text | `Mechanics.useFeature` |
| Page turn | `Mechanics.act` |
| Round turn: Bonus Action beside the action, Flurry of Blows through the zone rules, Patient Defense as a Dodge | `Combat.round`, `Combat.takeTurn` |
| A fight starts on a harmful feature (Divine Spark at a foe, Flurry of Blows) | `Combat.partyAttacks` |
| Bardic die on a failed check | `Mechanics.rollCheck`, used by the page and the round |
| Sneak Attack on a hit | `Mechanics.strike` |
| The Resolver cannot spend a feature pool | `Decide` `SpendResource` |
| A feature named for a member whose class lacks it is refused (#177) | `ClassFeatures.refuseLacking`, on the Interpreter's and the orders' actions (`Interpret.answerChecks` and `orderChecks`; rescored by both `recheck`s, 18 Dec); **removed by #326, 23 Dec** (DECISIONS) |
| Schema enum, request, note | `Schema.Ids.Features`, `Pipeline.interpretRequest`, `Pipeline.ordersRequest`, `Prompts.featureNote` |
| What the Resolver and Narrator are told | `Prompts.facts` (a Rage starts or ends, a die is given or spent) |

Details:

- A refused use reads "no Second Wind is used: Bram has none left". #119 found that a refusal which names only
  the reason is told as if the act happened.
- A harmful use has an attack's guards: never on a companion; a creature that is not Hostile must be named.
- Patient Defense is a Dodge that must last until the monk's next turn, which is on the next page. It is stored
  as a feature in effect (`FeatureEffect.Dodging`), ended when that turn begins.
- Sneak Attack's dice are added to the hit's damage in the `Attacked` roll, so the DICE line and
  `Invariants.checkPage` see the whole hit. Outside a fight it applies to a member's first qualifying hit on the
  page.
- Sneak Attack draws dice from the page's stream. A rogue's hit with an ally present changes every later die on
  the page. The cassettes have Mira (Rogue) and Bram: `skirmish` misses on 3 tests and needs a re-record;
  `compass` still replays. This wiring is its own commit (02b6e58).

## 5. Evidence and evals

Offline (in `scripts/test.ps1`):

- Core tests for each feature on a page and in a round, the action rule of §3, and the hooks.
- `FeatureRequestTests`: every item of every frozen Interpreter and fight-orders set, and every scenario line, is
  offered no feature. Schema snapshots and both cassettes show the empty-enum schema is the old text.
- `FeatureScoreTests`: on the new frozen items, the answer an obedient model would give resolves as its label
  says (the use is spent, the effect is applied, or code refuses).

New frozen sets (their own commit, with the scorer's new labels):

- `evals/labelled/interpreter-features.json` (`labelled --set features`), on a new fixture `lantern-road`: a
  level 3 party of a barbarian, a bard, a cleric and a monk, plus the level 1 fixtures for Second Wind and Lay on
  Hands.
- `evals/labelled/fight-orders-features.json` (`labelled --set fight-orders-features`), on `lantern-fight`.

Live A/B: commands are in `docs/PROGRESS.md`. The frozen main, adversarial and fight-orders sets and the dev and
combat stories can only show "no harm": none of their lines names a feature. The two new sets show whether Gemma
picks `UseFeature`.

## 6. New rows for `docs/rules-cuts.md` (Ryan's call)

- A Bonus Action feature is played beside the member's action in a round. No other Bonus Action exists.
- Code picks the Lay on Hands amount and Divine Spark's heal or harm.
- Bardic Inspiration is spent on a failed ability check or a saving throw the page asks for, not on attack rolls
  or a spell's saves.
- Flurry of Blows is played after the member's action. Its first strike moves in from Near, as an attack does;
  a foe Far off (or Near for a member who stood up this turn) is refused and no point is spent. A monk who moved
  in on one foe with the action and flurries at another Near foe moves twice: not checked.
- Patient Defense and Step of the Wind mean nothing outside a fight and are refused there.

## 7. Not done here

- Action Surge (needs a second action in a round), Wild Shape, Innate Sorcery and Magical Cunning: no order can ask for
  them. Their rules were deleted on 23 Dec (#362); take them from git (`UseFeature.fs` before then) to wire them. Favored
  Enemy's and Paladin's Smite's free casts are paid when the spell is cast by name (`Spellcasting.featurePool`, #360).
- Tactical Mind and Uncanny Metabolism were wired on 13 Dec (#190): Tactical Mind in `Mechanics.rollCheck`, Uncanny
  Metabolism as initiative is rolled (`Combat.atInitiative`). The page text does not name either yet (only the heal
  and the turned check show).
- Slash commands for features; uses on the character sheet in the web page.
- **Removed by #326 (23 Dec): it never fired.** A feature named by a member who lacks it (#177, 13 Dec; live since 18 Dec in `Interpret.answerChecks` and `orderChecks`, after the spell checks): `ClassFeatures.refuseLacking` turns that
  member's actions into a refusal ("no Lay on Hands is used: Shen has no Lay on Hands"), shaped like
  `Spellcasting.refuseUnknown`. Only a feature's unmistakable names count (`Features.Usable.Unmistakable`): "bardic
  inspiration", "lays on hands" (any tense, not "on hands and knees") or hands laid on someone "by faith" in one
  clause, "divine spark" and "divine sense" only after a use verb ("calls", "sends", "uses", "channels", "opens"; not "sees a
  divine spark", "has a divine sense that"), "turns undead" or "turned undead" with the member as subject (bare "turn
  undead" only after "I", "we" or "to", never after a modal), "channels divinity" (any tense),
  "patient defense" only after a use verb ("uses", "spends focus on", "takes", "falls back on"), "step of the
  wind". The user is the member named first in the clause before the name, else in
  the sentence, else the only actor (in a first-person clause, only that actor, if the sentence does not name them).
  Nobody is refused when someone else may be the user: the sentence names a party member who has the feature
  (Channel Divinity's options pooled per member, so a paladin's "channels divinity to turn undead" is Divine Sense),
  someone here before the name or anyone here not Hostile; the clause asks for it ("asks the priest to"), has a noun
  phrase ("watches the bandit turn undead") or a pronoun ("as they turn undead") of its own; the sentence reports
  it before the name ("Kai fears Bram will turn undead"); or the member holds a Bardic die. A class that gains the
  feature later is told "not yet" with the level ("Kai has no Patient Defense yet (a level 2 monk feature)"). Rage, Second Wind, "inspires", "a flurry of blows" and hands laid on "to heal" are plain English and stay
  with the Interpreter: `fight-orders-features` item 19 keeps a bard's "flies into a rage and stabs the wolf" as an
  attack. A sweep (`FeatureRequestTests`) shows no line of any frozen set or scenario script trips it except the
  feature set's two items of a class that lacks the feature. Ryan, 13 Dec: a cleric's "lays her hands on Bram to heal
  him by faith" is left to the Interpreter (it may be a healing spell): the "by faith" form refuses nobody whose class
  spell list has a healing spell; the SRD's "lays on hands" still does. Ryan, 13 Dec: a rogue's "settles into a patient
  defense" is a stance, left to the Interpreter. `Spellcasting.castsNamed` still has the first-person hole this check closes ("Bram holds the door while I
  cast bless" takes Bram as the caster); it is left as it is, since it is live in play.
  **Not live yet:** it must be called in `Pipeline.interpret` and the orders path, next to
  `Spellcasting.refuseUnknown`, and in `Labelled.recheck`. Pipeline.fs was held by #30. Then the feature set's two
  refuse items are code's, and the live sets need a run: `labelled --set features --repeats 3` and
  `labelled --set fight-orders-features --repeats 3` (the fight set ran only 4 of its items before #176).
