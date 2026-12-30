/// Short and long rests: Hit Dice, Arcane Recovery, and when a rest may start.
module RPGGen.Core.Rest

open RPGGen.Core.Harm
open RPGGen.Core.Clock

/// Returns the HP and Hit Dice left.
[<TailCall>]
let rec private spendHitDice (rng: Rng) (character: Character) hp dice =
    if dice > 0 && character.Hp.Max - hp >= character.HitDie / 2 + 1 then
        let _, rolled =
            Rng.roll rng (Dice.d 1 character.HitDie |> Dice.plus (Sheet.modifier character Constitution))
        // SRD 5.2.1 Short Rest: "You regain Hit Points equal to the total (minimum of 1 Hit Point)" (#88).
        spendHitDice rng character (min character.Hp.Max (hp + max 1 rolled)) (dice - 1)
    else
        hp, dice

/// Arcane Recovery (Wizard 1, #27): "When you finish a Short Rest, you can choose expended spell slots to recover",
/// of "a combined level equal to no more than half your Wizard level (round up), and none of the slots can be level 6
/// or higher", once per Long Rest. Code chooses: the highest expended slots that fit, on the first Short Rest with a
/// slot spent (docs/rules-cuts.md). Nothing happens, and the use is kept, when no slot is spent.
let arcaneRecovery (character: Character) =
    let pool = Features.Pools.arcaneRecovery

    match character.Resources.TryFind pool with
    | Some recovery when recovery.Current > 0 && Sheet.hasFeature character Features.ArcaneRecovery ->
        let recovered, _ =
            [ 5..-1..1 ]
            |> List.mapFold
                (fun budget level ->
                    match character.Resources.TryFind(Spellcasting.slotPool level) with
                    | Some slots when slots.Current < slots.Max && level <= budget ->
                        let taken = min (slots.Max - slots.Current) (budget / level)

                        Some(ResourceSet(character.Id, Spellcasting.slotPool level, slots.Current + taken)),
                        budget - taken * level
                    | _ -> None, budget)
                ((character.Level + 1) / 2)

        match List.choose id recovered with
        | [] -> []
        | slots -> slots @ [ ResourceSet(character.Id, pool, recovery.Current - 1) ]
    | _ -> []

/// Minutes that must pass after a long rest ends before another may start (SRD 5.2.1: 16 hours).
let longRestGap = 16 * 60

/// The minutes until another long rest may start.
let private untilNext (world: World) =
    match world.LastLongRest with
    | Some ended -> max 0 (World.minutes ended + longRestGap - World.minutes world.Clock)
    | None -> 0

/// When a long rest that starts now has had its eight hours; a night broken off and taken up again keeps its own (#338). The
/// next long rest counts from here, however long the party sleeps on. In a bed taken before another may start, the eight hours
/// begin as soon as they may, as in a camp on the road.
let restedAt (world: World) =
    match world.LastLongRest with
    | Some rested when World.nightLeft world > 0 -> rested
    | _ -> GameTime(World.minutes world.Clock + untilNext world + 8 * 60)

/// The minutes the party sleeps when nothing wakes it: until the morning.
let sleepOf (world: World) = World.minutes (World.morningAfter (restedAt world)) - World.minutes world.Clock

/// Who sleeps where the party does, and is not of it: an escort, a friend, a captive; one knocked out too. No enemy whom
/// nothing holds, not the dead, and nobody whom the players have not seen: the page would tell of them.
let besideParty (world: World) : Character list =
    world.Characters.Values
    |> Seq.filter (fun person ->
        person.Location = world.PartyLocation
        && not (List.contains person.Id world.Party)
        && person.Life <> Dead
        && not (DeathSaves.rolling person)
        && not (person.Tags.Contains "hidden")
        && (person.Attitude <> Hostile || person.Conditions.ContainsKey Restrained))
    |> Seq.toList

/// Rests for the whole party (SRD). Short rest: one hour; spend Hit Dice (rolled, plus Con) while at least
/// half a die's worth of HP is missing; short-rest pools refill. Long rest: eight hours; full HP, all Hit Dice,
/// every pool, one level of Exhaustion removed, and any spell code prepares that the caster lacks (#404).
/// A stable character who is Down wakes on a rest (docs/rules-cuts.md): on a short rest with 1 HP (the SRD's "a stable
/// creature regains 1 HP after 1d4 hours") and may then spend Hit Dice; on a long rest with 1 HP and nothing else, for the SRD
/// asks for 1 HP at its start (#587). One still making death saves gains nothing from it (#26); the page's death save still comes. The dead stay dead. A long rest
/// nobody could take only passes the time: it does not count as the last one taken (#341).
///
/// `beside`: the people outside the party who sleep through a long rest with it (`besideParty`; on the road, whoever travels
/// with it) and heal as a person does. No short rest: they have no Hit Dice to spend that a player chose.
///
/// `sleep`: the minutes of a long rest that pass now (`sleepOf`); less when something wakes the party in the night (#338).
/// The recovery is whole all the same, and the end of the eight hours is written ahead of the clock (`World.nightLeft`). A
/// long rest while some of the night is left is the same one taken up again, and Exhaustion does not fall twice.
let restFor (beside: Character list) (sleep: int) (rng: Rng) (world: World) (kind: RestKind) =
    let resumed = World.nightLeft world > 0

    let members =
        world.Party
        |> List.choose world.Characters.TryFind
        |> List.filter (fun character -> character.Life <> Dead && not (DeathSaves.rolling character))

    // Short rest: pools that refill on one, and one use of those that regain one (Rage, Second Wind, Channel
    // Divinity, Wild Shape; #27). Long rest: every pool.
    let refill (character: Character) (kind: RestKind) =
        [ for KeyValue(name, resource) in character.Resources do
              if resource.Current < resource.Max then
                  match kind, resource.Recharge with
                  | ShortRest, OnShortRest
                  | LongRest, (OnShortRest | OnLongRest | OneOnShortRest) ->
                      ResourceSet(character.Id, name, resource.Max)
                  | ShortRest, OneOnShortRest -> ResourceSet(character.Id, name, resource.Current + 1)
                  | _ -> () ]

    // An hour or more of rest ends lying down: a Prone member who is awake gets up (a downed one wakes first; a
    // knocked-out one stays down). The SRD leaves a woken creature Prone; standing costs only movement (#88).
    let standUp (character: Character) =
        [ if
              character.Conditions.ContainsKey Prone
              && not (character.Life = Alive && character.Conditions.ContainsKey Unconscious)
          then
              ConditionRemoved(character.Id, Prone) ]

    // The clock moves after the recovery, against the world it leaves, so a condition the recovery already
    // ended (a downed PC's Unconscious) is not removed a second time by expiry (#82).
    let thenTime minutes recovery = recovery @ advanceTime (Evolve.fold world recovery) minutes

    match kind with
    | ShortRest ->
        [ for character in members do
              let hp, dice =
                  spendHitDice
                      rng
                      character
                      (if character.Life = Down then 1 else character.Hp.Current)
                      character.HitDice.Current

              if dice <> character.HitDice.Current then
                  HitDiceSet(character.Id, dice)

              if hp <> character.Hp.Current then
                  yield! heal character (hp - character.Hp.Current)

              yield! refill character ShortRest
              yield! arcaneRecovery character
              yield! standUp character ]
        |> thenTime 60
    | LongRest ->
        // SRD 5.2.1 Long Rest: "To start a Long Rest, you must have at least 1 Hit Point" (#587).
        let fallen, resting = members |> List.partition (fun character -> character.Hp.Current < 1)

        [ for character in fallen do
              yield! heal character 1
              yield! standUp character

          for character in resting do
              if character.Hp.Current < character.Hp.Max then
                  yield! heal character (character.Hp.Max - character.Hp.Current)

              if character.HitDice.Current < character.HitDice.Max then
                  HitDiceSet(character.Id, character.HitDice.Max)

              yield! refill character LongRest
              yield! Spellcasting.prepareAnew character
              yield! standUp character

              if character.Exhaustion > 0 && not resumed then
                  ExhaustionSet(character.Id, character.Exhaustion - 1)

          for person in beside do
              if person.Hp.Current < person.Hp.Max then
                  yield! heal person (person.Hp.Max - person.Hp.Current)

              if person.Exhaustion > 0 && not resumed then
                  ExhaustionSet(person.Id, person.Exhaustion - 1) ]
        |> thenTime sleep
        |> fun events -> if resting.IsEmpty then events else events @ [ LongRestEnded(restedAt world) ]

let rest (rng: Rng) (world: World) (kind: RestKind) = restFor (besideParty world) (sleepOf world) rng world kind

/// How long before another long rest may start the party can go to bed all the same. Only in the evening or at night: by day it
/// would be a second bed, and cost the whole day.
let private earlyBed = 6 * 60

/// "11 hours", "1 hour 30 minutes", "1 minute".
let private duration (minutes: int) =
    let part count unit = if count = 1 then $"1 {unit}" else $"{count} {unit}s"

    [ if minutes / 60 > 0 then
          part (minutes / 60) "hour"
      if minutes % 60 > 0 then
          part (minutes % 60) "minute" ]
    |> String.concat " "

/// Why a rest of this kind cannot start now: a long rest too long before 16 hours have passed since the last one ended (#158, SRD).
/// A short rest is always allowed.
let restRefusal (world: World) (kind: RestKind) =
    let left = untilNext world

    let isBedtime =
        let hour = World.minutes world.Clock % 1440 / 60
        hour >= 18 || hour < 5

    let early = if isBedtime then earlyBed else 0

    if kind = LongRest && World.nightLeft world = 0 && left > early then
        Some $"the party cannot take another long rest yet ({duration left} left)"
    else
        None
