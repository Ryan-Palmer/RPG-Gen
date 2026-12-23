# Condition durations (design for #138, #142, #150)

Status: rule written 10 Dec, before the code. Code owns when a condition ends; the model only says which
condition and, if it knows, for how long. Rules text is SRD 5.2.1 (CC-BY-4.0); the local copy is
`.run/srd/srd.txt`.

## 1. What goes wrong today

Measured offline on saved dev runs (18 stories each) with `spikes/phase6/lingering_conditions.fsx`:

| Run (current rule) | PC conditions on at the last page with no expiry | Repair pages caused only by a 0-minute condition |
|---|---|---|
| `20261210-172124-131-dev-head` | 3 | 6 of 67 |
| `20261210-201548-f100head-dev` | 6 | 9 of 48 |
| `20261210-162243-v2head-dev` | 3 | 4 of 71 |
| `20261210-184230-dev119-head` | 5 | 11 of 78 |

Three causes:

1. **`minutes: null` means "until removed", and nothing removes it.** Bram was Restrained for 11 pages and 69 game
   minutes while he dug, climbed and argued (`f100head-dev`, compass-trouble s1). The 0-minute rule tried in #131
   did the same (`20261210-174533-131-dev-a`: 10 such conditions at the last page).
2. **A re-add with `null` wipes a running expiry.** Pip's Poisoned had 5 minutes; a second `AddCondition` with
   `null` made it endless (`dev119-head`, greyhollow-trouble s3 p6).
3. **A fight drops its round timers when it ends (#142).** The condition keeps no expiry, and the clock does not
   move for the fight's rounds.

Timed conditions are not at fault. A 5-minute Frightened that stays 12 pages is 12 pages of 10 to 30 seconds each.

## 2. The rule: every condition has an end that code owns

| Condition | How the SRD ends it | In code | No minutes given |
|---|---|---|---|
| Prone | Stand up (half the movement) | Ends on the bearer's next act (#87); no clock | - |
| Unconscious at 0 HP | Regain Hit Points | Healing only (#82); no clock | - |
| Unconscious (asleep) | Sleep: up to 1 minute | Clock | 1 minute |
| Grappled | "A Grappled creature can use its action to make a Strength (Athletics) or Dexterity (Acrobatics) check against the grapple's escape DC, ending the condition on itself on a success." Also when out of the grappler's range | Clock, and the escape check (§4) | 1 minute |
| Restrained | By its source. Falling Net: "Restrained condition until it escapes ... a DC 10 Strength (Athletics) check, freeing itself or another creature". Entangle, Black Tentacles: a Strength (Athletics) check, or 1 minute | Clock, and the escape check (§4) | 1 minute |
| Poisoned | A duration: "for 1 hour" is the most common (Potion of Poison, poisons, traps); 1 minute to 24 hours elsewhere | Clock; Lay on Hands also ends it | 1 hour |
| Blinded, Deafened, Frightened, Paralyzed | "for 1 minute" is the most common | Clock | 1 minute |
| Charmed, Invisible | The spell's duration (Charm Person, Invisibility: 1 hour) | Clock | 1 hour |
| Incapacitated, Stunned | "until the end of its next turn" (Sleep's first save, Stunning Strike) | Clock | 1 round (momentary) |
| Petrified | Until magic removes it | No clock | Until removed |

**No minutes** is `null` or 0 (or less). Code then uses the last column. So:

- 0 minutes is accepted. It is not "until removed" and it is not refused: the 0-minute repair goes.
- Only Petrified, Prone and the downed character's Unconscious can be without an expiry.
- Minutes the model gives are kept as they are (a night in a cell: 480).
- One round outside a fight is one minute on the clock (a round rounds up, as for spell conditions).

**A re-add keeps the later end** (in a fight; outside one it leaves the end alone since #277, §8). A second `AddCondition` for a condition the character has never shortens it and
never removes its expiry. A condition a Concentration spell holds stays the spell's.

## 3. Fights (#142; replaces the fight-end lines of docs/combat-rounds.md §8.3)

- In a fight a duration counts rounds, 10 a minute (as today). No minutes: the default, in rounds (1 or 10 or 600).
- **When a fight ends** (Won, Routed, PartyFell, Fled, Surrendered), in this order:
  1. the clock moves 6 seconds for each round played (`Decide.passTime`; minute expiries that are due end);
  2. a timer due at this round's end ends its condition, unless a spell still holds it (section 9);
  3. each other timer becomes a minute expiry: the minute the clock has reached (rounded up), plus
     ceil(rounds left / 10). New event `ConditionTimed(who, condition, until)`: the condition is not new, so no
     page fact says "is now Poisoned" again;
  4. `FightEnded`.
- §8.3 said "ceil(rounds / 10) minutes, at least 1". It was written before the clock had seconds (#1). A whole
  minute would end every 1-minute spell and feature at the end of a two-round fight, since their minute ends were
  stamped while the clock stood still.
- A duration that starts in a fight (a spell, a feature) counts its minutes from the clock plus the rounds
  already played, rounded up. It can end up to a minute late, never early.

Not done: a minute expiry set before a fight does not run out during the fight. It ends when the fight's time
reaches the clock at the fight's end. A fight is rarely longer than a minute.

## 4. The escape check

A Grappled or Restrained character who succeeds on their own Strength or Dexterity check (Athletics, Acrobatics,
or the bare ability) is free: code removes both conditions after the roll, on a normal page and on a round page
(where the check is the turn's action, as the SRD asks).

- The DC is the Interpreter's pick from the ladder, as for every check. Code does not know the source's escape
  DC (the SRD's run from 10 for a net to 20).
- A companion frees someone through the story: the Resolver's `RemoveCondition`.
- Foes do not make escape checks (they have no check orders); their clock frees them.

The clock is the backstop for when nobody tries. A creature that tries every round gets 10 tries in a minute.

## 5. Death saves and Exhaustion (#150)

"When you make a D20 Test, the roll is reduced by 2 times your Exhaustion level." A death save is a saving
throw, so the total (the d20 minus the penalty) is compared with 10. The rules for a 1 and a 20 read the die
itself ("when you roll a 1 on the d20").

## 6. Ryan's calls

Wired as proposed so they can be measured; each is one line to change.

1. **The backstop for Grappled and Restrained is 1 minute.** A captive tied up with no minutes is free after a
   minute unless the Resolver gives minutes or, once it is over, adds it again (#277). The other choices: 10 minutes, 1 hour,
   or no clock at all (then a forgotten one never ends, as today).
2. **Poisoned with no minutes lasts 1 hour**, the SRD's usual figure. It is Disadvantage on attacks and ability
   checks for most of a 12-page story. A shorter default (10 minutes) would be a storybook cut.
3. **Any successful Strength or Dexterity check frees a held character**, not only one made to escape. A
   Restrained character who has just climbed a cliff is not Restrained.

## 7. Measures

Offline (no model), saved dev runs replayed against their own clocks (`lingering_conditions.fsx`; an estimate,
since the story would differ once a condition ends): PC conditions with no expiry at the last page 3, 6, 3, 5
-> 0 in each of the four runs above; in `f100head-dev` the six stretches that lost their expiry go from 50
condition-pages to 32.

GPU A/B commands are in docs/PROGRESS.md under "Next step".

## 8. Poisoned and Frightened that never seem to end (#277)

Written 22 Dec, before any rule was scored. In the soak (25 long stories) 65% of turn pages end with a hero Poisoned
or Frightened, against 32% over all saved eval stories (`spikes/soak-32/`, #32). Two parts of today's rule can cause
it: the first length the model gives (often 10 minutes or 1 hour, with pages of 2 to 5 minutes), and §2's "a re-add
keeps the later end", which lets a hero who already has the condition get a new, later end.

### What the SRD 5.2.1 says

| | Effect | How it ends |
|---|---|---|
| Any condition | "A condition doesn't stack with itself; a recipient either has a condition or doesn't." | "various rules define how to end a condition": each source gives its own end |
| Poisoned | Disadvantage on attack rolls and ability checks | The source's time: often 1 hour, from a turn to 24 hours. Some let the target repeat the save. Lay on Hands, Lesser Restoration and Protection from Poison end it |
| Frightened | The same, "while the source of fear is within line of sight" | Nearly always 1 minute, with a save at the end of each turn ("Typically, a Frightened creature repeats the saving throw") |
| Short Rest, Long Rest | - | Neither list of benefits ends a condition, except that a Long Rest lowers Exhaustion by 1. They end short ones only because an hour or eight hours pass |

So the SRD does not say that a second dose leaves the first end alone: it only says the condition does not stack.
"No later end" would be a house rule. Code already lets a rest's time pass (`Rest.rest` calls `advanceTime`).
Code also gives Frightened its Disadvantage with the source out of sight, which the SRD does not; noted, not changed.

### Rules to replay

- **Today:** a re-add keeps the later end.
- **A, no later end:** outside a fight, a condition the character already has with an end keeps that end. One with no
  end still gets one. In a fight nothing changes.
- **B, rest:** a short or long rest also ends Poisoned and Frightened.
- **C, shorter spans** (for information: §6.2 makes the length Ryan's call): A, and Frightened given outside a fight
  lasts at most 1 minute. **D:** C, and Poisoned lasts at most 10 minutes.

The replay (`spikes/conditions-277/replay.fsx`) reads the saved pages, their accepted ops and their clocks. **It cannot
show how a story would have gone on.** With the condition over, the dice, the words and the model's next ops would
all differ. Fight pages stay as played.

### Marks (fixed before scoring; on the 25 soak stories)

0. **The replay is sound:** under today's rule it gives the same answer as the saved world (a hero Poisoned or
   Frightened at the page's end, or not) on at least 99% of turn pages. If not, no other number counts.
1. **Less stuck:** turn pages that end with a hero Poisoned or Frightened fall from 65% to 50% or less.
2. **Fewer bad rolls:** the heroes' checks made while Poisoned or Frightened fall by a quarter or more.
3. **A real poison still bites:** of the Poisoned given to a hero who does not have it, on a page with a word of poison,
   as many as today are still on at the next page, and none ends before its own time.
4. **Fights are untouched:** no fight page differs because of a condition given in a fight.

Reported, no mark: the pages owed to the first length and those owed to later ends; re-adds with a word of poison or
fear on the page whose later end A drops (its cost); conditions with a rest inside them; failed checks that would
have passed on the first die; conditions given with no cause on the page (a separate problem, only counted here); and
the same over all runs since 11 Dec, when §2's rule was in.

A is built if marks 0 to 4 pass. If mark 1 or 2 fails, the choice goes back to Ryan with the numbers.

### Result (22 Dec): rule A fails marks 1 and 2

`dotnet fsi spikes/conditions-277/replay.fsx arc-soak soak32-compass` is the 25 stories the marks name (1,378 turn
pages; a 26th soak story was finished after the ticket and has neither condition). All runs since 11 Dec: 1,800
stories, 22,987 turn pages.

| | Today | A no later end | B rest | C: A, Frightened 1 min | D: C, Poisoned 10 min |
|---|---|---|---|---|---|
| Soak pages ending with either (mark 1: 50% or less) | 64.7% | **55.9%, fail** | 64.7% | 48.0% | 46.0% |
| Soak checks made with either (mark 2: down 25%) | 456 | **392 (-14%), fail** | 456 | 345 (**-24.3%, fail**) | 313 (-31%) |
| All runs, pages ending with either | 31.1% | 29.6% | 31.1% | 24.4% | 23.9% |
| All runs, checks made with either | 4,943 | 4,681 | 4,943 | 3,729 | 3,650 |

- **Mark 0 passes:** the replay of today's rule agrees with the saved world on every turn page, and gives the exact
  end of every held condition (1,576 of 1,576 in the soak).
- **Mark 3 passes for A and C:** every new Poisoned with a word of poison is still on at the next page (34 of 34;
  today 25 of 25) and keeps its own time. D fails it: it cuts poisons the model gave 30 minutes or an hour.
- **Mark 4 passes** for every rule: no fight page that starts alike ends differently.
- **B does nothing.** A rest already ends them by the clock: no page changes in 1,800 stories.

**Why A is not enough.** The first length is most of it: 770 of the 891 soak pages stay under A. The model mostly asks
for 10 minutes (Poisoned 110 of 155, Frightened 50 of 127, then 5 minutes 41), a turn page takes a median of 1
minute, and 45% take less. So one 10-minute give can last 10 pages or more. And once A lets a condition end, the
Resolver gives it again: 29 new gives to a hero who had it before, against 9 today.

**What A would cost:** in the soak it drops a later end 50 times for Poisoned and 18 times for Frightened on a page
that has a word for it.

**Conditions with no cause on the page** (counted only; a word search, so approximate). New gives with no word for it:
soak, Poisoned 10 of 35 and Frightened 21 of 35; all runs, 140 of 449 and 848 of 1,590.

The replay cannot show how a story would have gone on, and it does not show that ending a condition frees a stuck
scene. On the same first dice, 40% of the soak's checks made with either would have passed, against 16% as rolled.

### Rule C is built, and Ryan said yes (22 Dec)

Yes to both parts: outside a fight Frightened lasts at most 1 minute, and getting any condition again while it lasts never adds time.
The question Ryan was shown did not give the mark 2 figure below.

C passes marks 0, 1, 3 and 4 and **fails mark 2 by a little: 24.3% fewer checks, against 25%.** The mark stays. By the
rule above, the choice was Ryan's.

- **Outside a fight, a condition with an end keeps that end.** Once it is over, a new one is new. This covers every
  condition and everyone. In all runs since 11 Dec today's rule gave 1,217 later ends outside a fight; 1,093 were a
  hero's Poisoned or Frightened, then Frightened on others 38, Restrained 29, Stunned 23.
- **Outside a fight, Frightened lasts at most 1 minute** (`Clock.longestMinutes`: one line, and its test in
  `ConditionTests`). Poisoned keeps the time the model gives.
- **In a fight nothing changes.** Won, routed or lost, a fight closes after the page's ops. So a Frightened given on
  its last page was given in the fight: it keeps the model's time, and what is left goes to the clock whole (10
  minutes stay 10). Afterwards no re-add moves it. When the foes surrender or the party flees, the fight is over before the
  ops, so the 1-minute limit applies.
- A Frightened that a spell gives keeps the spell's time.
- **Wider than what was scored.** The marks count only heroes' Poisoned and Frightened. The code also drops the other
  124 later ends above: a hero Restrained for 1 minute and then given 480 is free after the first minute, unless given it
  again.
- **A real second dose adds nothing** while the first lasts. Mark 3 looks only at new poisons, so it does not cover this.

Checked against the code that ships: `Clock.addCondition` gives the same end as the replay's rule C on all 270 gives in
the soak (3,754 of 3,754 in all runs). No new page-backed Poisoned gets less than its own time (0 of 34). A condition
that was on in a fight is behind 49 of C's 661 soak pages, so the fight path is a small part.

**Not shown:** that stories move on. C also makes the Resolver's repeats matter more: in all runs, 1,056 new gives go to
a hero who had it before, against 281 today. Conditions with no cause on the page are #281.

### Conditions with no cause (#281)

#281 tried a question that drops a Poisoned or Frightened with no cause on the page. It is parked (22 Dec): it lost too many real ones
(`docs/design/no-cause-conditions.md`). So false conditions are still given, and this rule limits how
long they last. Mark 2 stays missed.

## 9. Several holders (#344, 23 Dec)

Two spells can hold one condition on one creature: a wizard's Sleep and a bard's Hideous Laughter. The condition stays
until the last of them ends.

- Each `Concentration.Holds` names every condition its spell holds, also one that another spell or a clock already
  keeps there.
- One rule says whether a condition stays (`Spellcasting.stands`): a spell holds it, or it has time left of its own (a
  round timer or a minute expiry), or it is the Prone or Unconscious of a downed character.
- Whatever ends (a spell, a timer, a minute) goes through `Spellcasting.ended`, which removes only what no longer
  stands. Spells that end together end one after another, each in the world the last one left.
- A condition removed by other means (healing, an escape, `RemoveCondition`) is held by no spell any more (`Evolve`).
- A caster caught in their own Sleep loses it at once, and everyone it held is free. Before, they stayed held for good.
- A condition with no end that was there before the spell (Prone after a shove) is not the spell's.

The Resolver's `AddCondition` for a condition that a spell holds still adds nothing (section 2): the model often repeats
what the page already shows, and a clock from a repeat would outlast the spell. Core's own spells do give it a clock.

A Concentration spell that both hurts and gives a condition would need more care: the damage can end another caster's
hold before the new one is recorded. There is none in the data, and `SpellTests` checks that.

Not done: Prone given by a shove while a spell also holds it goes with the spell. Nothing records the shove as a second
cause, and the Prone one ends it on their next act anyway.
