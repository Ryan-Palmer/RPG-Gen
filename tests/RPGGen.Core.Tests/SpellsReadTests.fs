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
                    "Cass drops the spell, and Mira drops the spell.", [ MagicTests.cass; miraId ] ] do
                  Expect.equal (List.sort (freed line)) (List.sort expected) line

              let alone = Evolve.fold named [ holding miraId "hold-person" ]
              Expect.isNonEmpty (Spellcasting.letGo alone alone "I drop the spell.") "the only one who holds a spell"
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
