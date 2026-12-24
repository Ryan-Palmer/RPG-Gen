/// Tactical Mind and Uncanny Metabolism on the page (#197): the Second Wind use a turned check spends, and the Focus
/// a Monk regains as a fight begins, reach the Resolver's and the Narrator's facts. The events come from Core's own
/// paths: a turn (`Mechanics.run`) and a round page (`Combat.playRoundWith`).
module RPGGen.Engine.Tests.FeatureFactsTests

open Expecto
open RPGGen.Core
open RPGGen.Engine

let private bramId = CharacterId "bram"
let private kaiId = CharacterId "kai"
let private wolfId = CharacterId "wolf"

let private quickThinking = "Bram's quick thinking turns the attempt"
let private steadied = "Kai's breath steadies and focus returns"

let private kai: Setup.PcSpec =
    { Name = "Kai"
      Pronouns = None
      Concept = "monk"
      Visual = "monk"
      Description = "monk"
      Class = "monk"
      Abilities =
        { Str = 10
          Dex = 16
          Con = 12
          Int = 10
          Wis = 14
          Cha = 8 }
      Skills = [ Acrobatics; Stealth ]
      Expertise = []
      Gear = []
      GoldGp = 5 }

/// The compass party (Mira, Bram) and Kai the monk, all at level 2, with a Hostile wolf.
let private world =
    let opened =
        match
            Setup.opening
                { Samples.compass with
                    Party = Samples.compass.Party @ [ kai ] }
        with
        | Ok events -> Evolve.fold Evolve.empty events
        | Error errors -> failwithf "%A" errors

    let ctx: Decide.Context =
        { Rng = Rng.fixedRolls [ 4 ]
          AttackedThisPage = Set.empty
          Denials = None
          MayStopFighting = Set.empty
          RoundPage = false
          Budget = Decide.Budget.Unchecked }

    let built, _, rejected =
        Decide.applyOps
            ctx
            opened
            [ CreateCharacter
                  { Name = "Wolf"
                    Pronouns = None
                    Concept = "Wolf"
                    Visual = "Wolf"
                    Description = "Wolf"
                    StatBlock = Some "wolf"
                    Attitude = Hostile
                    Place = Place "here"
                    Carrying = [] } ]

    if not rejected.IsEmpty then
        failwithf "rejected: %A" rejected

    built.Party
    |> List.fold
        (fun (soFar: World) member' ->
            let character = soFar.Characters[member']

            Evolve.fold
                soFar
                (LevelGained(member', 2, character.Hp) :: ClassFeatures.levelUp character 2
                 @ Spellcasting.levelUp character 2))
        built

let private act actor intent kind : PlannedAction =
    { Actor = actor
      Intent = intent
      Kind = kind }

let private climb = Check("a hard climb", SkillCheck Athletics, Medium, Normal, None)

let private hurt amount who (current: World) =
    Evolve.fold current (Harm.damage current.Characters[who] amount Piercing "a test")

let private turn rolls current actions =
    let outcome = Mechanics.run (Rng.fixedRolls rolls) current actions
    Slice.facts current outcome.World outcome.Events

/// Kai has spent every Focus Point, as before a fight.
let private focusSpent (current: World) = Evolve.fold current [ ResourceSet(kaiId, Features.Pools.focusPoints, 0) ]

/// A round page that starts a fight with the wolf, as play's first round does.
let private firstRound current =
    let page =
        Combat.playRoundWith None 11UL 5 current [ wolfId, Near ] [] []
        |> Option.defaultWith (fun () -> failtest "a round is played")

    Slice.facts current page.Outcome.World page.Outcome.Events

let private count line (facts: string list) = facts |> List.filter ((=) line) |> List.length

let private secondWind = UseFeature(FeatureId "second-wind", None)

/// Round 2 of a fight with the wolf, Far off, and Bram first.
let private fight =
    Evolve.fold
        world
        [ FightBegan
              { Round = 2
                Order =
                  [ { Id = bramId
                      Side = PartySide
                      Initiative = 15
                      Zone = None }
                    { Id = wolfId
                      Side = FoeSide
                      Initiative = 10
                      Zone = Some Far } ]
                Timers = []
                StartedOnPage = 3
                Fled = None
                Edges = None } ]

let private roundTwo page current orders =
    Combat.playRoundWith None 11UL page current [] [] orders
    |> Option.defaultWith (fun () -> failtest "a round is played")

/// How many Second Wind uses Bram spent in these events.
let private secondWindSpends (events: Event list) =
    events
    |> List.filter (function
        | ResourceSet(who, pool, _) -> who = bramId && pool = Features.Pools.secondWind
        | _ -> false)
    |> List.length

[<Tests>]
let tests =
    testList
        "features in the facts (#197)"
        [ test "a hero spared by Gentle's mercy is told, with no hit points (#402)" {
              Expect.equal
                  (Slice.facts world world [ MercyBegan; HeroSpared bramId ])
                  [ $"{world.Characters[bramId].Name} is all but felled, and is still in the fight" ]
                  "one fact"
          }

          test "a page that moves the party is told that they are there when it ends; a flight is not (#435)" {
              let place name =
                  { Id = LocationId name
                    Name = name
                    Description = ""
                    Visual = ""
                    Exits = []
                    Tags = Set.empty }

              let moves =
                  [ LocationCreated(place "Mill")
                    LocationCreated(place "Ford")
                    PartyMoved(LocationId "Mill", world.Party)
                    PartyMoved(LocationId "Ford", world.Party) ]

              let told before =
                  Slice.facts before (Evolve.fold before moves) moves |> List.filter _.StartsWith("the party")

              Expect.equal
                  (told world)
                  [ "the party goes to Mill"; $"the party goes to Ford{Slice.thereAtTheEnd}" ]
                  "only the last place"

              let fighting =
                  Evolve.fold
                      world
                      [ FightBegan
                            { Round = 1
                              Order = []
                              Timers = []
                              StartedOnPage = 1
                              Fled = None
                              Edges = None } ]

              Expect.equal (told fighting) [ "the party goes to Mill"; "the party goes to Ford" ] "out of a fight"
          }

          test "a turn's check turned by Tactical Mind is told; one that still fails is not" {
              // d20 5 fails DC 15; the d10's 10 turns it and spends a Second Wind use.
              Expect.contains (turn [ 5; 10 ] world [ act bramId "Bram climbs" climb ]) quickThinking "turned"

              // d20 1 and d10 1 still fail: the use is kept and nothing is told.
              Expect.isFalse
                  (turn [ 1; 1 ] world [ act bramId "Bram climbs" climb ] |> List.contains quickThinking)
                  "still failing"
          }

          test "a turn's contest turned by Tactical Mind is told" {
              let shove = Contest(SkillCheck Athletics, wolfId, SkillCheck Athletics)
              // Bram's d20 2 loses to the wolf's 12; the d10's 10 wins it.
              let facts = turn [ 2; 12; 10 ] world [ act bramId "Bram shoves the wolf" shove ]
              Expect.contains facts quickThinking "the contest turned"
          }

          test "a Second Wind used for itself is a heal, not quick thinking; a rest's refill is neither" {
              let facts = turn [ 4 ] (hurt 9 bramId world) [ act bramId "Bram draws on his second wind" secondWind ]

              Expect.contains facts "Bram recovers some strength" "the heal"
              Expect.isFalse (facts |> List.contains quickThinking) "no quick thinking"

              let spent = Evolve.fold world [ ResourceSet(bramId, Features.Pools.secondWind, 0) ]
              let rest = Mechanics.run (Rng.fixedRolls [ 4 ]) spent [ act bramId "rest" (TakeRest ShortRest) ]

              Expect.isTrue
                  (rest.Events
                   |> List.exists (function
                       | ResourceSet(who, pool, _) -> who = bramId && pool = Features.Pools.secondWind
                       | _ -> false))
                  "the rest refills a use"

              Expect.isFalse
                  (Slice.facts spent rest.World rest.Events |> List.contains quickThinking)
                  "a refill is not told"
          }

          test "a round page's check turned by Tactical Mind is told" {
              // A round's dice come from the page's seeded streams: find a page whose climb Tactical Mind turns.
              let told =
                  [ 1..200 ]
                  |> List.tryPick (fun page ->
                      let played = roundTwo page fight [ act bramId "Bram climbs" climb ]

                      if secondWindSpends played.Outcome.Events = 1 then
                          Some(Slice.facts fight played.Outcome.World played.Outcome.Events)
                      else
                          None)

              let facts = Expect.wantSome told "some page's climb is turned"
              Expect.equal (count quickThinking facts) 1 "told once"
          }

          test "a round's Second Wind beside an attack is a heal, not quick thinking" {
              let hurtFight = hurt 9 bramId fight

              let played =
                  roundTwo
                      4
                      hurtFight
                      [ act bramId "Bram draws on his second wind" secondWind
                        act bramId "Bram strikes the wolf" (Attack(wolfId, None)) ]

              Expect.equal (secondWindSpends played.Outcome.Events) 1 "the Second Wind is used"
              let facts = Slice.facts hurtFight played.Outcome.World played.Outcome.Events
              Expect.contains facts "Bram recovers some strength" "the heal"
              Expect.equal (count quickThinking facts) 0 "no quick thinking"
          }

          test "a round's Second Wind and a climb Tactical Mind turns are told apart" {
              let hurtFight = hurt 9 bramId fight

              let orders = [ act bramId "Bram draws on his second wind" secondWind; act bramId "Bram climbs" climb ]

              // Bram starts with two uses: one heals, the other turns the climb on some page.
              let told =
                  [ 1..200 ]
                  |> List.tryPick (fun page ->
                      let played = roundTwo page hurtFight orders

                      if secondWindSpends played.Outcome.Events = 2 then
                          Some(Slice.facts hurtFight played.Outcome.World played.Outcome.Events)
                      else
                          None)

              let facts = Expect.wantSome told "some page's climb is turned after the Second Wind"
              Expect.contains facts "Bram recovers some strength" "the heal"
              Expect.equal (count quickThinking facts) 1 "and the turned climb, once"
          }

          test "Uncanny Metabolism as a fight begins tells the Focus regained and the heal" {
              let facts = firstRound (hurt 5 kaiId (focusSpent world))
              Expect.equal (count steadied facts) 1 "the Focus, once"
              Expect.contains facts "Kai recovers some strength" "and the heal"
          }

          test "Uncanny Metabolism at full HP tells the Focus alone; with no Focus spent it is not used" {
              let full = firstRound (focusSpent world)
              Expect.equal (count steadied full) 1 "the Focus"
              Expect.isFalse (full |> List.contains "Kai recovers some strength") "nothing heals"

              Expect.isFalse (firstRound world |> List.contains steadied) "no Focus spent: not used"
          }

          test "a Long Rest's refill of Uncanny Metabolism is not told" {
              let used = Evolve.fold world [ ResourceSet(kaiId, Features.Pools.uncannyMetabolism, 0) ]
              let rest = Mechanics.run (Rng.fixedRolls [ 4 ]) used [ act kaiId "rest" (TakeRest LongRest) ]
              Expect.isFalse (Slice.facts used rest.World rest.Events |> List.contains steadied) "a refill"
          } ]
