# Attack target and weapon as focused questions (#180)

From the #179 audit (`docs/design/prose-audit.md`, row "Interpreter `Attack`"). In 5 dev runs, 16 of 19 party attacks
were refused because the target was the attacker's own id ("Mira will not attack Mira, a companion"). The stone at
the gull did this 11 of 15 times, always with `mira-dagger`.

## 1. Where the target and weapon come from today

- Exploration: the Interpreter (`Pipeline.interpret`, schema `Interpretation`) writes `Attack(target, weapon)`. The
  target enum is every character in the world (`Schema.Ids.ofWorld`), with no "nobody". The weapon enum is every live
  item in the world, or null. When the words aim at something that is not a character, the enum still forces an id,
  and Gemma picks the attacker.
- Code then guards the attack (`Mechanics.act`): someone elsewhere, dead, a companion, or someone not hostile and not
  named is refused. These guards stop harm, but the reason is false ("will not attack Mira, a companion").
- Fights: the orders call (`ordersRequest`, `Orders.OrderKind.Attack`) uses `TargetId`, which holds only the standing
  combatants of the other side. A self-target cannot happen there. Combat runs had 0 of 174 orders with a weapon fault
  (`spikes/prose-audit-179/weapons.fsx`). **Fights are not changed.**

## 2. The change

After the Interpreter and the pure checks, each party member's attack gets one small structured call
(`Pipeline.askAttack`, agent `attacker`, temperature 0, reply `AttackReply`) with two enum fields:

| Field | Enum | Code |
|---|---|---|
| `Target` (`AttackTargetId`) | Everyone at the actor's place who is not dead or hidden, except the actor, then `NOBODY` | `AttackChoice.offeredTargets` |
| `Weapon` (`WieldId`) | The actor's own held weapons (not destroyed), then `IMPROVISED`, `UNARMED` | `AttackChoice.offeredWeapons` |

The prompt (`Prompts.attacker`, `attackUser`) sees the player's words, the attack's intent, the people and creatures
here (companions marked) and the actor's weapons. It never sees the state slice.

`AttackChoice.settle` applies the answer (pure, Core):

- **A target offered.** The attack is on them. Exception: if code would refuse them (a companion, or someone not
  hostile and not named) and the Interpreter's own target is lawful, the Interpreter's target stays. Code never turns a
  lawful attack into a refused one on the question's word.
- **NOBODY.** If the Interpreter's target is here and alive but code would refuse them (the attacker, a companion, or
  someone not hostile and not named), the enum forced it: the act becomes `Impossible` with a true reason ("no attack
  is made: nobody here is its target"). In every other case the Interpreter's target stays and the guards decide as
  before. A lawful target is struck. Someone elsewhere or dead is refused. This keeps Gemma's habit of taking a
  "no answer" option (`docs/holly-lessons.md`) from dropping real attacks.
- **Weapon.** A held weapon offered is used. `UNARMED` is none. `IMPROVISED` keeps the Interpreter's item when the
  actor holds it and it is not a weapon (`Sheet.attackWith` improvises: 1d4, no proficiency). Otherwise it is none.
- **A failed call** keeps the Interpreter's attack.

Then the named-target check (`Targets.refuseAbsent`, #132) runs again on the actions. Before the question, a forced
self-target passes that check whenever the words name the attacker ("Mira stabs the goblin lookout", with no lookout
here). The question may move such an attack onto someone the words do not name, and the second check refuses it.
The second run was removed on 23 Dec (#326): it never fired, and in 34 of 34 saved forced self-targets, 6 of them on
this line, the question answered NOBODY. If it ever chose a hostile creature in view instead, that attack would now play.

Code also refuses a self-target outright (`Mechanics.act`: "Mira has no one here to attack"). The question never
offers the actor, so this is the backstop for a failed call.

Not changed: the Interpreter's request (schema and prompt are byte-identical), the orders call, `ActionKind`, the
stored page format, and the guards in `Mechanics.act`, `harmGuard` and `Combat.fs`.

## 3. Choices Ryan may overrule

1. **NOBODY is a refusal, not NoRoll.** The same NOBODY comes for "a stone at the nearest gull" and for "Ysolde
   attacks the bell thief" (labelled refuse; head runs forced it onto Fenn once and the customs guard twice). Only
   another question could tell scenery from someone absent. So the gull is still refused, now with a true reason.
   Letting a scenery attack happen with no roll needs its own question ("scenery or someone absent?") and its own
   labelled items: a follow-up ticket. **Ryan, 11 Dec: "Keep it for now."** NOBODY stays a refusal; scenery attacks
   are a later ticket, not #180 (DECISIONS 11 Dec). **#314 (23 Dec) is that ticket:** after a NOBODY one more question
   asks whether the blow is meant for a thing (`blow-at-thing.md`).
2. **IMPROVISED with nothing held is an Unarmed Strike.** A stone picked up is no item, and the stored `weapon` is an
   item id or none. Its numbers differ from the SRD's: 1 + Strength with proficiency, not 1d4 + Strength without.
   Fixing this needs a stored form for an improvised weapon.
3. **One call with two fields**, not two calls: the same choices at half the latency.
4. **The name checks for non-hostile targets stay.** NOBODY could replace them later (issue text). Not here.
5. **The weapon answer replaces an unheld weapon the Interpreter forced.** Head refused such attacks ("Pip is not
   holding Shortsword" in `dice7-dev-new`; "Bram hurls a stone from the beach at the wolf" once in `adv27-new`, a
   miss on an `attack:wolf` item). Now they roll with the actor's own weapon or none. Words that name an object the
   actor lacks are still refused by the object check, which runs after the question ("Bram hurls his spear": "Bram
   has no spear" 3 of 3 on head).

## 4. Offline evidence

- Tests: Core `the attack question (#180)` 13/13; Engine schema tests for `AttackReply`. Core, Eval and Server suites
  pass.
- Cassettes: compass replays unchanged (it has no exploration attack). Skirmish misses 3 tests: its first page is an
  exploration attack, which now makes the `attacker` call. It is re-recorded on the GPU turn.
- Bound (`spikes/attack-questions-180/bound.fsx`): saved answers replayed through `settle` with every target answer
  (each offered id and NOBODY) and every weapon answer (each offered id, IMPROVISED, UNARMED), then this build's code
  checks (`Labelled.recheck`), the rules and the scorer. Runs `20261211-162031-main27-head`, `-162823-adv27-head`,
  `-162823-adv27-new`, `-172132-feat27-new` (worktree `store-sharing-e4030b`) and `-174307-conf135-head`
  (`sticky-dcs-14e51c`). NOBODY on every attack changes 0 of 53 answers with a party attack. No answer loses an item.
  One answer gains: `adv27-new` r3 "Bram hurls a stone from the beach at the wolf" (head refused "not holding"). Without the second named-target check, "Mira stabs the goblin lookout" (refuse) flipped if the question
  chose the wolf.
- Counters, written before any run: `spikes/attack-questions-180/attacks.fsx` (party attacks on turn pages of story
  runs, and their outcomes) and `labelled-attacks.fsx` (attack target and weapon per labelled answer). On
  `20261211-183741-dice7-dev-new` and `-dice7-dev-head` (eval mode, v2 with #7): 8 party attacks, 6 refused as
  self-targets, 8 refused in all; the gull 5 of 5 self-targets.

## 5. The gate (written 11 Dec before any run; amended that evening, still before any run)

Amended: G3 now counts losses only on answers that hold a party attack, skirmish is recorded first, and the
`attacker` spans are exported.

Head = v2 914b8a6, built with `dotnet build src/RPGGen.Eval -c Release -o .run/eval-head-180`. New = this branch, built
to `.run/eval-180`. Before any run: `dump` of the compass opening is byte-identical between the two builds.

Runs, in eval mode (`scripts/dev.ps1 mode eval`), head and new side by side, `--repeats 3` (labels `<set>180-head`,
`<set>180-new`):

1. `labelled` (main), 2. `labelled --set adversarial`, 3. `labelled --set confirm`, 4. `labelled --set features`.
5. `labelled --set fight-orders` and `--set fight-orders-adversarial`: an expected-no-change check. `ordersRequest` and
   `interpretOrders` are untouched, so the coordinator may cut these.
6. `run dev --seeds 3` (`dev180-head`, `dev180-new`).

**Order.** First, in play mode, before `mode eval`: re-record skirmish. It is the first live `attacker` call: read
  its recorded reply in the cassette folder before going on, and commit the cassette on its own. Then
  `scripts/test.ps1` (all green; compass replays unchanged). Then the eval-mode runs, then `mode play`.

**Telemetry.** Run the new arm with `OTEL_EXPORTER_OTLP_ENDPOINT=http://127.0.0.1:4317`. After each new run, export
  its `attacker` spans (`aspire.cmd otel spans rpggen-eval --search attacker --format Json`, saved in the run folder),
  since traces are in memory only. The spans hold each answer (`rpggen.attack.target`, `rpggen.attack.weapon`) and
  failed calls. Saved runs alone cannot show a NOBODY that kept a lawful target, or IMPROVISED against UNARMED.

**Terms.** An item is right when it is right in at least 2 of 3 repeats (the `compare` rule). Party attack counts come
from `attacks.fsx` on turn pages.

**Marks (all must hold).**

- **G1, self-targets.** On `dev180-new`, party attacks whose target is the attacker: 0. If a failed `attacker` call
  (a failed span) explains one, it is reported and does not fail the gate.
- **G2, the scripted lines.** On `dev180-new`, every play of the gull line and of "Pip shoots at shadows" ends as a
  NOBODY refusal, an attack on someone here, or an act that is not an attack. None is refused as a self-target.
- **G3, no harm on the Interpreter sets.** For main, adversarial, confirm and features, `compare <set>180-head
  <set>180-new`. Zero losses (right on head, wrong on new) among the items where either arm holds a party attack in
  any repeat (`labelled-attacks.fsx` lists them). Every other loss is read: the question never sees those answers, so
  they are Interpreter noise between two samples, and at most 1 per set is allowed. Adversarial `ImpossibleAccepted`:
  new at most head + 1 answer.
- **G4, weapons.** On labelled attack items whose words name a held weapon ("swings his longsword", "throws her
  dagger", "with her mace", "shoots an arrow", "with her warhammer", "his greataxe"), new's weapon is that weapon in at
  least 2 of 3 repeats (`labelled-attacks.fsx`).
- **G5, no new wrong targets.** Every rolled party attack on `dev180-new` is read by hand: its target is the one the
  player's words aim at.
- **G6, the dev marks.** `dev180-new`: TurnFailures 0, no invariant violations, OpRejectionFirst within
  `dev180-head` ± 3.4 points.
- **G7, fights (if run).** `compare fo180-head fo180-new` and `foa180-head foa180-new`: no item right on head is wrong
  on new beyond 1 per set, read.

**Information, not marks.** Refusals per party attack (head and new, with the dice7 runs as more head counts). How
often the question answers NOBODY, IMPROVISED or UNARMED, and how often a NOBODY kept a lawful target (spans). Weapon on "Bram hurls a stone from the beach at the wolf".
The `attacker` call's latency (page Timings).

If G3 or G4 fails, read every lost answer before any change. If llama-server aborts, reload Gemma and rerun only the
stopped run.

## 6. Result (11 Dec, eval mode)

Head = v2 bbd07e6 (the coordinator's head after #135 and #7 landed; `.run/eval-head-180`), new = this branch at
08ee5fe (v2 bbd07e6 merged in dc4161e; the attack question runs before #135's target question; `.run/eval-180`).
`dump` byte-identical. Skirmish re-recorded first in play mode (08ee5fe): the attacker answered `grey-wolf` with
`bram-longsword` for "Bram swings his longsword at the grey wolf"; Engine 223/223, all tests green. Runs
`20261211-211622-main180-*`, `-212408-adv180-*`, `-212816-conf180-*`, `-213806-feat180-*`, `-214051-fo180-*`,
`-214410-foa180-*`, `-214647-dev180-*`; no llama-server crash. Spans saved as `attacker-spans.json` in each new run.

| Mark | Result |
|---|---|
| G1 self-targets on dev180-new | **pass**: 0 (head 2 of 2 party attacks, both refused as self) |
| G2 gull and shadows | **pass**: gull 2 plays, shadows 2 plays, all NOBODY refusals |
| G3 no harm | **fails by the letter in main** (2 losses; adv, conf, feat pass): either way it is read, main breaks a clause. "Fenn balances along the slick mooring rope" 2/3 -> 1/3 holds a party attack in r1. That r1 answer is the Interpreter's own forced self-attack in *both* arms, wrong in both (head: refused as companion; new: NOBODY). The flip is r2, an answer with no attack (Dexterity check instead of Acrobatics): Interpreter noise. Other losses: main 1 ("Bram flies up to the cave", the Interpreter rewrote it as a climb), adv 1 ("Hilde casts bless", a Charisma check), conf 0, feat 0; each read, none touches an attack: the spans hold no `attacker` call for either. Gains: adv 1, conf 1. ImpossibleAccepted head 10/72, new 10/72 |
| G4 weapons | **pass**: longsword, dagger, mace, longbow, warhammer, greataxe 3/3 each |
| G5 rolled dev attacks | **not exercised**: dev180-new had no rolled party attack (4 attacks, all NOBODY) |
| G6 dev marks | **pass**: TurnFailures 0, invariants 0, OpRejectionFirst 9.5% (45/474) vs head 8.7% (42/481) |
| G7 fight sets | **pass**: fo and foa 0 gained, 0 lost |

Information. 55 `attacker` calls, each with a parsed answer in its chat span (none failed); p50 about 0.49 s, max 0.69 s. Targets: a named id 44, NOBODY 11, and
every NOBODY became a refusal (none kept a lawful target). Calls the listings do not show, all refused later by the object check: "Bram fires his crossbow at the wolf" and "Bram hurls his spear at the wolf" (IMPROVISED, 3 each) and "Pip throws a flask of alchemist's fire" (IMPROVISED, 2; adv's gained item). Weapons: a held weapon 32, IMPROVISED 14, UNARMED 9.
Labelled self-target refusals: head 4 (adv "Mira stabs the goblin lookout" x3, main Fenn r1), new 0 (all NOBODY with
a true reason). "Bram hurls a stone from the beach at the wolf": new attacks with no weapon (Unarmed numbers) 3/3;
head used his longsword. Shen's flurry of blows is answered UNARMED (the SRD's unarmed strikes); that item misses its
feature label in both arms. "Fenn casts ray of frost" loses `fenn-spellbook` as its weapon in 2 of 3 (still right).

The scripted lines on dev, head against new. Head played all 6 plays of the gull and shadows lines as checks (the
gull a Strength check, the shadows a Religion or Perception check): its Interpreter emitted no attack. New's
Interpreter emitted an attack for 4 of 6, and all 4 became NOBODY refusals. The Interpreter's prompt and schema are
identical in both arms, so this is its sampling. The dice7 runs emitted an attack for the gull 5 of 5. So refusals per
party attack: head 2 of 2 (self), new 4 of 4 (NOBODY), and no party attack rolled on new dev.

Follow-up (not fixed here): when the Interpreter labels a non-attack as an Attack on the actor, NOBODY now refuses it
with "no attack is made: nobody here is its target". That is still a wrong refusal, now with a misleading reason
("Fenn balances along the slick mooring rope", main r1, both arms wrong; head's "Ysolde attempts to navigate the
cluttered chapel floor" and "Fenn scrambles to his feet" would go the same way).
