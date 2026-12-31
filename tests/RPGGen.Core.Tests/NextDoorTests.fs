/// A blow at a foe that a page made next door brings it in (#541, docs/design/next-door.md): `Combat.drawnIn`.
module RPGGen.Core.Tests.NextDoorTests

open Expecto
open RPGGen.Core
open RPGGen.Core.Tests.Fixture

let private guardId = CharacterId "guard"
let private wolfId = CharacterId "wolf"
let private beach = LocationId "cliff-foot"
let private cave = LocationId "ledge-cave"

/// A skeleton in the cave above, one way off.
let private guard =
    { wolf world with
        Id = guardId
        Name = "Skeleton Guard"
        Attitude = Hostile
        Location = cave }

let private page number events : Page =
    { NotebookTests.blank with
        Number = number
        Events = events }

let private opening = page 0 setupEvents
let private made = page 1 [ CharacterCreated guard ]

let private strike target : PlannedAction =
    { Actor = CharacterId "bram"
      Intent = "Bram swings at the skeleton"
      Kind = Attack(target, None) }

let private drawnBy action pages = Combat.drawnIn 7UL (List.length pages) pages (Evolve.ofPages pages) [ action ]

let private drawn = drawnBy (strike guardId)

[<Tests>]
let tests =
    testList
        "a blow at a foe made next door (#541)"
        [ test "it comes in, and the fight begins with the blow at it" {
              let pages = [ opening; made; page 2 [] ]
              let events = drawn pages
              Expect.equal events [ CharacterMoved(guardId, beach) ] "it comes in"

              let world = Evolve.fold (Evolve.ofPages pages) events
              let foes = Combat.partyAttacks 7UL 3 world [ strike guardId ] |> Combat.startingFoes world
              let round = Combat.playRoundWith None 7UL 3 world foes [] [ strike guardId ]
              let round = Expect.wantSome round "a round is played"

              Expect.isTrue
                  (round.Outcome.Rolls
                   |> List.exists (function
                       | Attacked(CharacterId "bram", target, _, _, _, _, _, _) -> target = guardId
                       | _ -> false))
                  "the blow is rolled"
          }

          test "a spell at it brings it in too" {
              let warlock =
                  { world.Characters[CharacterId "mira"] with
                      Class = Some "warlock"
                      Spells = Some(Set [ "fire-bolt" ]) }

              let caster = setupEvents @ [ CharacterCreated warlock ]

              let bolt: PlannedAction =
                  { Actor = CharacterId "mira"
                    Intent = "Mira throws a fire bolt at the skeleton"
                    Kind = Cast(SpellId "fire-bolt", [ guardId ]) }

              Expect.equal (drawnBy bolt [ page 0 caster; made ]) [ CharacterMoved(guardId, beach) ] "it comes in"
          }

          test "one that was moved, or that the party went away from, stays where it is" {
              Expect.isEmpty (drawn [ opening; made; page 2 [ CharacterMoved(guardId, cave) ] ]) "the foe was moved"

              let went =
                  [ opening
                    page 1 [ CharacterCreated { guard with Location = beach } ]
                    page 2 [ PartyMoved(cave, [ CharacterId "mira"; CharacterId "bram" ]) ] ]

              Expect.isEmpty (drawn went) "the party went on"
          }

          test "one made as the party came here from there comes in" {
              let came =
                  [ page 0 (setupEvents @ [ PartyMoved(cave, [ CharacterId "mira"; CharacterId "bram" ]) ])
                    page 1 [ CharacterCreated guard; PartyMoved(beach, [ CharacterId "mira"; CharacterId "bram" ]) ] ]

              Expect.isNonEmpty (drawn came) "made in the place they left"
          }

          test "not one of the opening, not a calm one, not in a fight, and not for an act that is no blow" {
              Expect.isEmpty (drawn [ page 0 (setupEvents @ [ CharacterCreated guard ]); page 1 [] ]) "the opening's"

              Expect.isEmpty
                  (drawn [ opening; page 1 [ CharacterCreated { guard with Attitude = Indifferent } ] ])
                  "not Hostile"

              let hide =
                  { strike guardId with
                      Kind = Contest(SkillCheck Stealth, guardId, SkillCheck Perception) }

              Expect.isEmpty (drawnBy hide [ opening; made ]) "no blow"

              let wolfThere = Evolve.fold (Evolve.ofPages [ opening; made ]) [ AttitudeChanged(wolfId, Hostile) ]

              let began, _ = Combat.ambush 7UL 2 wolfThere [ StartFight([ wolfId ], false, "the wolf springs") ]

              Expect.isNonEmpty began "a fight begins"
              Expect.isEmpty (drawn [ opening; made; page 2 (AttitudeChanged(wolfId, Hostile) :: began) ]) "in a fight"
          }

          test "a blow that the rules refuse for another reason brings nobody" {
              let down = page 2 [ LifeChanged(CharacterId "bram", Down) ]
              Expect.isEmpty (drawn [ opening; made; down ]) "Bram is down"
          } ]
