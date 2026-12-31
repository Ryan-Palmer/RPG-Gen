/// A band in whole turns (docs/design/gangs.md): it is one until a fight with it begins, by the party's blow or the page's own
/// attack; then several stand there, and the page's words say so.
module RPGGen.Engine.Tests.BandTurnTests

open System.Net.Http
open System.Threading
open Expecto
open RPGGen.Core
open RPGGen.Engine

let private setup = Setup.opening Samples.compass |> Result.defaultWith (failwithf "opening: %A")

let private start = Evolve.fold Evolve.empty setup
let private takers = CharacterId "the-toll-takers"

let private page number events narration =
    { NotebookPromptTests.blank number with
        Events = events
        Narration = narration }

let private coming =
    let _, events, _ =
        Decide.applyOps
            (Decide.unchecked (Rng.seeded 7UL))
            start
            [ CreateCharacter
                  { Name = "The Toll-Takers"
                    Pronouns = None
                    Concept = "a gang who take a toll"
                    Visual = "rough men in leather aprons"
                    Description = "rough men in leather aprons"
                    StatBlock = Some "bandit"
                    Attitude = Hostile
                    Place = Place "here"
                    Carrying = [] } ]

    events

let private pages =
    [ page 0 setup "The rain falls."; page 1 coming "Five men in leather aprons step out of the rain." ]

let private turnFrom (pages: Page list) (input: string) (actions: PlannedAction list) (resolution: string) =
    task {
        use http = new HttpClient(new Cassette.Handler(Cassette.Replay "no-such-folder"))

        let engine =
            { Shared.create http Llm.defaults with
                Notebook = false
                Interpreter = DrawnInTests.agent "interpreter" (Json.serialize { Actions = actions })
                Resolver = DrawnInTests.agent "resolver" resolution
                Narrator = DrawnInTests.agent "narrator" "Steel rings in the rain." }

        let! written = Pipeline.turn engine PipelineTests.header pages input ignore CancellationToken.None
        return Expect.wantOk written "played"
    }

let private turn = turnFrom pages

let private illustration =
    { Shot = "men in the rain"
      Mood = "grim" }

/// What a page must hold on which the band is several.
let private isSeveral (written: Page) =
    let after = Evolve.ofPages (pages @ [ written ])
    let band = Expect.wantSome (List.tryHead after.Bands) "a band"
    Expect.equal band.Leader takers "led by the one who was there"
    Expect.isNonEmpty band.Others "with others"

    let fighters =
        (Expect.wantSome after.Combat "a fight").Order
        |> List.filter (fun one -> one.Side = FoeSide)
        |> List.map _.Id

    Expect.equal (List.sort fighters) (List.sort (World.bandMembers band)) "all of them in it, and nobody twice"
    Expect.stringContains written.Beat "stands with Toll-Taker Leader" "the page is told of them"
    Expect.stringContains written.Beat "hang back, and are soon gone" "and that the rest are gone"

[<Tests>]
let tests =
    testList
        "a band in a turn"
        [ testTask "the party strikes at it: the round is played against several" {
              let resolution: RoundResolution =
                  { Turns = []
                    Reply = None
                    Ops = []
                    Illustration = illustration
                    Summary = "Mira struck." }

              let! (written: Page) =
                  turn
                      "Mira stabs the nearest of the men."
                      [ { Actor = CharacterId "mira"
                          Intent = "Mira stabs the nearest of the men"
                          Kind = Attack(takers, None) } ]
                      (Json.serialize resolution)

              Expect.equal written.Round (Some 1) "a round page"
              isSeveral written
              Expect.equal written.Timings["band"] 1.0 "counted"
          }

          testTask "it attacks as the page ends: the fight begins with several" {
              let resolution: Resolution =
                  { Beat = "The men draw their blades."
                    Reply = None
                    Ops = [ StartFight([ takers ], false, "they want the toll") ]
                    Time = Moments 30
                    Illustration = illustration
                    Summary = "The men drew." }

              let! (written: Page) = turn "Mira waits." [] (Json.serialize resolution)
              Expect.isNone written.Round "no round page"
              isSeveral written
          }

          testTask "Burning Hands begin the fight: all who stand there are in the fire" {
              let spec =
                  { Samples.compass with
                      Party = [ Samples.drownedBell.Party[1]; Samples.compass.Party[1] ] }

              let setup = Setup.opening spec |> Result.defaultWith (failwithf "opening: %A")

              let resolution: RoundResolution =
                  { Turns = []
                    Reply = None
                    Ops = []
                    Illustration = illustration
                    Summary = "Fenn burned them." }

              let! (written: Page) =
                  turnFrom
                      [ page 0 setup "The rain falls."; pages[1] ]
                      "Fenn casts Burning Hands at the Toll-Takers."
                      [ { Actor = CharacterId "fenn"
                          Intent = "Fenn casts Burning Hands at the Toll-Takers"
                          Kind = Cast(SpellId "burning-hands", [ takers ]) } ]
                      (Json.serialize resolution)

              let others =
                  written.Events
                  |> List.pick (function
                      | BandGathered band -> Some band.Others
                      | _ -> None)

              let burned =
                  written.Events
                  |> List.choose (function
                      | Damaged(who, _, Fire, _, _) -> Some who
                      | _ -> None)

              Expect.isNonEmpty others "several"
              Expect.containsAll burned (takers :: others) "each is burned"
          }

          testTask "two heroes whose blows the words set apart strike two of them" {
              let resolution: RoundResolution =
                  { Turns = []
                    Reply = None
                    Ops = []
                    Illustration = illustration
                    Summary = "They struck." }

              let blow who intent =
                  { Actor = CharacterId who
                    Intent = intent
                    Kind = Attack(takers, None) }

              let! (written: Page) =
                  turn
                      "Bram strikes at the nearest man, Mira at the one behind him."
                      [ blow "bram" "Bram strikes at the nearest man"
                        blow "mira" "Mira strikes at the man behind him" ]
                      (Json.serialize resolution)

              let targetOf who =
                  written.Actions
                  |> List.pick (fun action ->
                      match action.Kind with
                      | Attack(target, _) when action.Actor = CharacterId who -> Some target
                      | _ -> None)

              isSeveral written
              Expect.equal (targetOf "bram") takers "the nearest"
              Expect.notEqual (targetOf "mira") takers "the one behind"

              // No later check refuses a blow at a foe whom the Interpreter never saw.
              Expect.isTrue
                  (written.Rolls
                   |> List.exists (function
                       | Attacked(who, target, _, _, _, _, _, _) ->
                           who = CharacterId "mira" && target = targetOf "mira"
                       | _ -> false))
                  "and the dice are thrown"
          }

          testTask "a hero strikes one of a band that has given up: the others fight again, and the page is told" {
              let resolution: RoundResolution =
                  { Turns = []
                    Reply = None
                    Ops = []
                    Illustration = illustration
                    Summary = "Mira struck." }

              let met = Evolve.ofPages pages
              let gathered = Bands.gather None 7UL 1 pages "" met [ takers ]
              let members = World.bandMembers (Evolve.fold met gathered).Bands.Head

              let gaveUp =
                  pages
                  @ [ page
                          2
                          (gathered
                           @ FoesPaid members :: (members |> List.map (fun id -> AttitudeChanged(id, Indifferent))))
                          "The men throw down their blades." ]

              let! (written: Page) =
                  turnFrom
                      gaveUp
                      "Mira stabs the Toll-Taker Leader."
                      [ { Actor = CharacterId "mira"
                          Intent = "Mira stabs the Toll-Taker Leader"
                          Kind = Attack(takers, None) } ]
                      (Json.serialize resolution)

              let after = Evolve.ofPages (gaveUp @ [ written ])
              let fight = Expect.wantSome after.Combat "a fight"

              for id in members.Tail do
                  Expect.equal after.Characters[id].Attitude Hostile "an enemy again"
                  Expect.isTrue (fight.Order |> List.exists (fun one -> one.Id = id)) "in the fight"
                  Expect.stringContains written.Beat after.Characters[id].Name "told by name"

              Expect.stringContains written.Beat "fight again" "the page is told"
          }

          testTask "a blow at the fallen leader reaches one who stands, before any check refuses it" {
              let resolution: Resolution =
                  { Beat = "The men draw their blades."
                    Reply = None
                    Ops = [ StartFight([ takers ], false, "they want the toll") ]
                    Time = Moments 30
                    Illustration = illustration
                    Summary = "The men drew." }

              let! (written: Page) = turn "Mira waits." [] (Json.serialize resolution)

              let fought =
                  pages
                  @ [ { written with
                          Events = written.Events @ [ LifeChanged(takers, Dead) ] } ]

              let world = Evolve.ofPages fought

              let blow: PlannedAction =
                  { Actor = CharacterId "mira"
                    Intent = "Mira strikes the nearest raider"
                    Kind = Attack(takers, None) }

              let input = "Mira strikes the nearest raider."

              match Interpret.answerChecks world (Interpret.view world fought) input [ blow ] with
              | [ { Kind = Attack(target, _) } ] -> Expect.contains world.Bands.Head.Others target "one who stands"
              | other -> failtest $"{other}"
          } ]
