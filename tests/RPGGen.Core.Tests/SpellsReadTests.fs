/// Hiding won before a fight, why two dice are rolled, and a sweep over every spell (docs/design/plain-casts.md section 11).
module RPGGen.Core.Tests.SpellsReadTests

open Expecto
open RPGGen.Core
open RPGGen.Core.Tests.Fixture

let private miraId, bramId, wolfId = CharacterId "mira", CharacterId "bram", CharacterId "wolf"

let private rolled total : D20 =
    { Faces = [ total ]
      Kept = total
      Modifier = 0
      Total = total
      Advantage = Normal }

/// Mira hides behind a pine, and wins or not.
let private hides won : Page =
    { NotebookTests.blank with
        Rolls = [ Checked(miraId, SkillCheck Stealth, 10, rolled 16, won) ] }

let private bow (current: World) =
    { (current.Items.Values |> Seq.find _.Kind.IsWeapon) with
        Id = ItemId "mira-shortbow"
        Name = "Shortbow"
        Kind = Weapon "shortbow"
        Holder = HeldBy miraId }

let private armed =
    let bow = bow world

    Evolve.fold
        { world with
            Items = world.Items.Add(bow.Id, bow) }
        [ AttitudeChanged(wolfId, Hostile) ]

let private shoots: PlannedAction =
    { Actor = miraId
      Intent = "Mira shoots the wolf from her hiding place"
      Kind = Attack(wolfId, Some(ItemId "mira-shortbow")) }

let private playFrom hidden zone =
    Combat.playRoundFrom hidden None [] RulingAnswers.none None 7UL 4 armed [ wolfId, zone ] [] [ shoots ]
    |> Option.get

let private ofMira (play: RoundPlay) =
    play.Outcome.Rolls
    |> List.pick (function
        | Attacked(who, _, _, roll, _, _, _, _) when who = miraId -> Some roll.Advantage
        | _ -> None)

let private why who (events: Event list) =
    events
    |> List.tryPick (function
        | TwoDice(one, why) when one = who -> Some why
        | _ -> None)

[<Tests>]
let tests =
    testList
        "spells and hiding, read again"
        [ test "a hiding won on the page before the fight is still one as it begins" {
              Expect.equal (Combat.hidBefore [ hides true ] armed) [ miraId ] "she hid"
              Expect.isEmpty (Combat.hidBefore [ hides false ] armed) "she was seen"
              Expect.isEmpty (Combat.hidBefore [ hides true; NotebookTests.blank ] armed) "a page ago"

              Expect.isEmpty (Combat.hidBefore [ { hides true with Round = Some 1 } ] armed) "a fight has its own edges"

              let rests =
                  { hides true with
                      Actions = [ { shoots with Kind = TakeRest LongRest } ] }

              Expect.isEmpty (Combat.hidBefore [ rests ] armed) "a night later"

              let sneaks: Page =
                  { NotebookTests.blank with
                      Actions =
                          [ { shoots with
                                Kind = Contest(SkillCheck Stealth, wolfId, SkillCheck Perception) } ]
                      Rolls = [ Contested(miraId, rolled 16, wolfId, rolled 9, true) ] }

              Expect.equal (Combat.hidBefore [ sneaks ] armed) [ miraId ] "against the wolf's eyes"

              for zone in [ Close; Near ] do
                  let hidden = playFrom [ miraId ] zone
                  Expect.equal (ofMira hidden) Advantage $"{zone}: a foe who cannot see her does not hamper the shot"
                  Expect.equal (why miraId hidden.Outcome.Events) (Some "from hiding") "and the dice say why"
                  let after = Evolve.fold armed hidden.Outcome.Events
                  Expect.isEmpty (Invariants.check after after) "whole"

                  let edges = after.Combat |> Option.bind _.Edges |> Option.defaultValue []
                  Expect.isFalse (edges |> List.exists (fun edge -> edge.Kind = EdgeKind.Hidden)) "for one blow"
          }

          test "a shot with a foe close is rolled with the lower of two dice, and says so" {
              let seen = playFrom [] Close
              Expect.equal (ofMira seen) Disadvantage "SRD 5.2.1: ranged attacks in close combat"
              Expect.equal (why miraId seen.Outcome.Events) (Some "an enemy is too close for a clear shot") "why"
              let far = playFrom [] Near
              Expect.equal (ofMira far) Normal "from a distance"
              Expect.isNone (why miraId far.Outcome.Events) "one die, no words"
          }

          test "a spell is let go by the one who says so: of two casters, not both" {
              let world = MagicTests.worldOf "bard" 5

              let holding who spell =
                  ConcentrationStarted(
                      who,
                      { Spell = spell
                        Until = None
                        EndsAfterRound = None
                        Holds = [] }
                  )

              let named =
                  { world with
                      Characters =
                          world.Characters.Change(miraId, Option.map (fun hero -> { hero with Name = "Sister Mira" })) }

              let both = Evolve.fold named [ holding MagicTests.cass "bless"; holding miraId "hold-person" ]

              let freed line =
                  Spellcasting.letGo both both line
                  |> List.choose (function
                      | ConcentrationEnded(who, _, _) -> Some who
                      | _ -> None)

              for line, expected in
                  [ "I drop the spell.", []
                    "I let go of Hold Person.", [ miraId ]
                    "Cass drops the spell.", [ MagicTests.cass ]
                    "Mira drops the spell.", [ miraId ]
                    "Sister Mira drops the spell.", [ miraId ]
                    "Cass drops the spell, and Mira drops the spell.", [ MagicTests.cass; miraId ]
                    "Cass shouts, and the hag then drops the spell.", []
                    "Cass shouts at the hag, then the hag drops the spell.", []
                    "Cass shouts and the hag then drops the spell.", []
                    "Cass steps back then drops the spell.", [ MagicTests.cass ] ] do
                  Expect.equal (List.sort (freed line)) (List.sort expected) line

              // Two of one family: the shared name is nobody's.
              let family =
                  { both with
                      Characters =
                          both.Characters.Change(bramId, Option.map (fun hero -> { hero with Name = "Bram Mira" })) }

              Expect.isEmpty (Spellcasting.letGo family family "Bram Mira steps back and drops the spell.") "not Mira"
              Expect.isNonEmpty (Spellcasting.letGo family family "Sister Mira steps back and drops the spell.") "Mira"

              let alone = Evolve.fold named [ holding miraId "hold-person" ]
              Expect.isNonEmpty (Spellcasting.letGo alone alone "I drop the spell.") "the only one who holds a spell"
          }

          test "a second spell that is held ends the first, and all that it did" {
              let holding = Spells.spells |> List.filter _.Concentration

              let all =
                  Evolve.fold
                      (MagicTests.worldOf "sorcerer" 5)
                      [ SpellsSet(MagicTests.cass, holding |> List.map _.Key |> Set.ofList)
                        ResourceGranted(
                            MagicTests.cass,
                            Spellcasting.slotPool 3,
                            { Current = 9
                              Max = 9
                              Recharge = OnLongRest }
                        ) ]

              let slots (current: World) =
                  current.Characters[MagicTests.cass].Resources
                  |> Map.toList
                  |> List.filter (fst >> Spellcasting.isSlotPool)
                  |> List.sumBy (snd >> _.Current)

              let act (spell: Spells.SpellData) : PlannedAction =
                  let onFoe = Spells.harms spell || not (Spells.isBoon spell) || Spells.curses.Contains spell.Key

                  { Actor = MagicTests.cass
                    Intent = $"Cass casts {spell.Name}"
                    Kind =
                      Cast(
                          SpellId spell.Key,
                          if spell.Targets = Spells.SelfOnly then []
                          elif onFoe then [ wolfId ]
                          else [ bramId ]
                      ) }

              let inFight (before: World) order =
                  Combat.playRoundWith None 7UL 4 before [ wolfId, Near ] [] [ order ]
                  |> Option.map (fun play -> play.Outcome.Rolls, Evolve.fold before play.Outcome.Events)

              let calm before order =
                  let outcome = Mechanics.run (Rng.seeded 5UL) before [ order ]
                  Some(outcome.Rolls, outcome.World)

              let isRefused rolls =
                  rolls
                  |> List.exists (function
                      | Refused(who, _) -> who = MagicTests.cass
                      | _ -> false)

              // A smite is cast by the blow that hits: a miss costs nothing.
              let isMissed rolls =
                  rolls
                  |> List.exists (function
                      | Attacked(who, _, blow, _, _, _, _, _) -> who = MagicTests.cass && blow.Contains "not spent"
                      | _ -> false)

              let casts name isFight play =
                  [ for place, first in List.indexed holding do
                        match play all (act first) with
                        | Some(rolls, once: World) when
                            not (isRefused rolls)
                            && once.Characters[MagicTests.cass].Concentration
                               |> Option.exists (fun held -> held.Spell = first.Key)
                            ->
                            // Each with an eighth of the others: every pair was right on 31 December.
                            for second in
                                holding
                                |> List.indexed
                                |> List.filter (fun (other, _) -> (place + other) % 8 = 0)
                                |> List.map snd do
                                match (if second.Key = first.Key then None else play once (act second)) with
                                | Some(rolls, (twice: World)) when not (isRefused rolls) && not (isMissed rolls) ->
                                    let left = Spelled(first.Key, MagicTests.cass)

                                    if twice.Characters.Values |> Seq.exists (Active.has left) then
                                        $"{name}: {first.Key} still lies there beside {second.Key}"

                                    if
                                        twice.Characters[MagicTests.cass].Concentration
                                        |> Option.exists (fun held -> held.Spell = first.Key)
                                    then
                                        $"{name}: {first.Key} still held beside {second.Key}"

                                    let isFree (spell: Spells.SpellData) =
                                        spell.Level = 0 || not isFight && Spells.rituals.Contains spell.Key

                                    let cost = [ first; second ] |> List.filter (isFree >> not) |> List.length

                                    if slots all - slots twice <> cost then
                                        $"{name}: {first.Key} and {second.Key}: {slots all - slots twice} slots for {cost}"

                                    if not (Invariants.check twice twice).IsEmpty then
                                        $"{name}: {first.Key} and {second.Key}: %A{Invariants.check twice twice}"
                                | _ -> ()
                        | _ -> () ]

              let faults = casts "calm" false calm @ casts "fight" true inFight
              Expect.isEmpty faults (faults |> List.truncate 40 |> String.concat "\n")
          }

          test "a curse and a blow of one hero in one round are both played: the curse is a Bonus Action" {
              let warlock =
                  Evolve.fold
                      (MagicTests.worldOf "warlock" 3)
                      [ SpellsSet(MagicTests.cass, set [ "hex"; "hunters-mark" ]) ]

              let orders: PlannedAction list =
                  [ { Actor = MagicTests.cass
                      Intent = "Cass casts Hex on the wolf"
                      Kind = Cast(SpellId "hex", [ wolfId ]) }
                    { Actor = MagicTests.cass
                      Intent = "Cass strikes the wolf"
                      Kind = Attack(wolfId, None) } ]

              let play = Combat.playRoundWith None 7UL 4 warlock [ wolfId, Close ] [] orders |> Option.get

              Expect.isFalse
                  (play.Outcome.Rolls
                   |> List.exists (function
                       | Refused(who, _) -> who = MagicTests.cass
                       | _ -> false))
                  "neither is refused"

              Expect.isTrue
                  (play.Outcome.Rolls
                   |> List.exists (function
                       | Attacked(who, _, _, _, _, _, _, _) -> who = MagicTests.cass
                       | _ -> false))
                  "the blow"

              Expect.isTrue (play.Outcome.Events |> List.exists _.IsConcentrationStarted) "the curse"
          }

          test "every spell of every class: one slot at most, one Concentration, and an end to all it does" {
              let present = [ [ "bram" ]; [ "cass" ]; [ "wolf" ]; []; [ "bram"; "mira"; "wolf" ] ]

              let faults =
                  [ for entry in Spells.casting do
                        let level5 = MagicTests.worldOf entry.Class 5

                        let all =
                            Evolve.fold
                                level5
                                [ SpellsSet(MagicTests.cass, Spells.spells |> List.map _.Key |> Set.ofList) ]

                        let slots (current: World) =
                            current.Characters[MagicTests.cass].Resources
                            |> Map.toList
                            |> List.filter (fst >> Spellcasting.isSlotPool)
                            |> List.sumBy (snd >> _.Current)

                        for spell in Spells.spells do
                            for targets in present do
                                let act: PlannedAction =
                                    { Actor = MagicTests.cass
                                      Intent = $"Cass casts {spell.Name}"
                                      Kind = Cast(SpellId spell.Key, List.map CharacterId targets) }

                                let once = Mechanics.run (Rng.seeded 5UL) all [ act ]
                                let name = $"{entry.Class} {spell.Key} {targets}"
                                let spent = slots all - slots once.World
                                let refused = once.Rolls |> List.exists _.IsRefused

                                let isFree =
                                    spell.Level = 0
                                    || Spells.rituals.Contains spell.Key
                                    || (Mechanics.freeUse all.Characters[MagicTests.cass] spell.Key).IsSome

                                if refused && spent <> 0 then
                                    $"{name}: refused, and a slot gone"

                                if not refused && spent <> (if isFree then 0 else 1) then
                                    $"{name}: {spent} slots"

                                if not (Invariants.check once.World once.World).IsEmpty then
                                    $"{name}: %A{Invariants.check once.World once.World}"

                                // Eight hours on, and then sixteen more: nothing of a spell is left on anybody.
                                let later = Evolve.fold once.World (Clock.advanceTime once.World (24 * 60 + 11))

                                for person in later.Characters.Values do
                                    if person.Concentration.IsSome then
                                        $"{name}: held for ever"

                                    for held in Active.all person do
                                        if held.Feature.IsSpelled then
                                            $"{name}: on {person.Name} for ever" ]

              // A fight has no ten minutes for a ritual: it costs a slot there, or is refused.
              let druid = Evolve.fold (MagicTests.worldOf "druid" 5) [ SpellsSet(MagicTests.cass, Spells.rituals) ]

              let slots (current: World) =
                  current.Characters[MagicTests.cass].Resources
                  |> Map.toList
                  |> List.filter (fst >> Spellcasting.isSlotPool)
                  |> List.sumBy (snd >> _.Current)

              for ritual in Spells.rituals do
                  let act: PlannedAction =
                      { Actor = MagicTests.cass
                        Intent = "Cass casts it"
                        Kind = Cast(SpellId ritual, []) }

                  let play = Combat.playRoundWith None 7UL 4 druid [ wolfId, Near ] [] [ act ] |> Option.get
                  let refused = play.Outcome.Rolls |> List.exists _.IsRefused
                  let after = Evolve.fold druid play.Outcome.Events
                  Expect.equal (slots druid - slots after) (if refused then 0 else 1) $"{ritual} in a fight"
                  Expect.equal after.Clock druid.Clock $"{ritual}: no ten minutes in a fight"

              Expect.isEmpty faults (faults |> List.truncate 40 |> String.concat "\n")
          } ]
