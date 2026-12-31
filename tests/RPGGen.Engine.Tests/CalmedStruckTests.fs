/// A blow at a creature that only the encounter budget made Indifferent (#529, docs/design/striker-529.md), through a whole
/// turn: the page is a round page, the creature is Hostile after it, and the timings count it.
module RPGGen.Engine.Tests.CalmedStruckTests

open System.Net.Http
open System.Threading
open Expecto
open RPGGen.Core
open RPGGen.Engine

let private setup = Setup.opening Samples.compass |> Result.defaultWith (failwithf "opening: %A")
let private start = Evolve.fold Evolve.empty setup
let private miraId = CharacterId "mira"
let private bruteId = CharacterId "brine-brute"

let private brute =
    { start.Characters[miraId] with
        Id = bruteId
        Name = "Brine Brute"
        Kind = NonPlayer
        Attitude = Indifferent
        Concept = "an ogre"
        StatBlock = Some "ogre" }

let private asked =
    CreateCharacter
        { Name = brute.Name
          Pronouns = None
          Concept = "an ogre"
          Visual = "a huge grey thing"
          Description = "It wades ashore."
          StatBlock = Some "ogre"
          Attitude = Hostile
          Place = Place "here"
          Carrying = [] }

/// The story with the page that made the brute; `isCalmed`: the budget refused it as Hostile first.
let private pages isCalmed =
    [ { NotebookPromptTests.blank 0 with
          Events = setup
          Narration = "The rain falls." }
      { NotebookPromptTests.blank 1 with
          Events = [ CharacterCreated brute ]
          FirstRejected =
              if isCalmed then
                  let over =
                      Encounter.over Low start { brute with Attitude = Hostile }
                      |> Option.defaultWith (fun () -> failwith "an ogre fits the budget")

                  Some
                      [ { Op = asked
                          Errors = Encounter.refusal false (Encounter.Created(brute.Name, "ogre")) over } ]
              else
                  None
          Narration = "A huge grey thing wades out of the surf and swings at Mira." } ]

let private stab: PlannedAction =
    { Actor = miraId
      Intent = "Mira lunges at the creature's flank"
      Kind = Attack(bruteId, None) }

/// Mira's blow as a whole turn after these pages; every side question goes unanswered, so the Interpreter's target stands.
let private turnAfter isCalmed earlier =
    task {
        use http = new HttpClient(new Cassette.Handler(Cassette.Replay "no-such-folder"))

        let resolution: RoundResolution =
            { Turns = []
              Reply = None
              Ops = []
              Illustration = { Shot = "Mira strikes"; Mood = "grim" }
              Summary = "Mira struck." }

        let again: Orders.RoundOrders =
            { Orders =
                [ { Actor = MemberId "mira"
                    Intent = stab.Intent
                    Kind = Orders.OrderKind.Attack(TargetId "brine-brute", None) } ]
              Leave = None }

        let engine =
            { Shared.create http Llm.defaults with
                Notebook = false
                Interpreter = DrawnInTests.agent "interpreter" (Json.serialize { Actions = [ stab ] })
                // The next round's orders: the same blow.
                Orders = DrawnInTests.agent "orders" (Json.serialize again)
                // A page with no fight has the plain answer's shape.
                Resolver =
                    DrawnInTests.agent
                        "resolver"
                        (if isCalmed then Json.serialize resolution else Json.serialize ResolveTests.resolution)
                Narrator = DrawnInTests.agent "narrator" "Steel meets grey hide." }

        return!
            Pipeline.turn
                engine
                PipelineTests.header
                earlier
                "Mira lunges at the creature's flank."
                ignore
                CancellationToken.None
    }

let private turn isCalmed = turnAfter isCalmed (pages isCalmed)

[<Tests>]
let tests =
    testList
        "a blow at a creature that the budget made Indifferent (#529)"
        [ testTask "the page is a round, the blow is rolled, and the creature is Hostile" {
              let! written = turn true
              let written: Page = Expect.wantOk written "played"
              Expect.equal written.Round (Some 1) "a round page"
              Expect.equal written.Timings["calmedstruck"] 1.0 "counted"

              Expect.isTrue
                  (written.Rolls
                   |> List.exists (function
                       | Attacked(attacker, target, _, _, _, _, _, _) -> attacker = miraId && target = bruteId
                       | _ -> false))
                  "the blow is rolled"

              let after = Evolve.ofPages (pages true @ [ written ])
              Expect.equal after.Characters[bruteId].Attitude Hostile "replayed, it is an enemy"
          }

          testTask "the fight goes on with it, and the budget refuses nothing" {
              let! first = turn true
              let first: Page = Expect.wantOk first "played"
              let earlier = pages true @ [ first ]
              Expect.isSome (Evolve.ofPages earlier).Combat "the fight is on after the first round"

              let! second = turnAfter true earlier
              let second: Page = Expect.wantOk second "played"
              Expect.equal second.Round (Some 2) "the second round"
              Expect.isEmpty second.Rejected "nothing refused"
              Expect.isNone second.FirstRejected "nor in a first answer"
              Expect.equal second.Timings["calmedstruck"] 0.0 "the rule has nothing to do: it is Hostile"

              let after = Evolve.ofPages (earlier @ [ second ])
              Expect.equal after.Characters[bruteId].Attitude Hostile "still an enemy"
          }

          testTask "one that the storyteller made Indifferent is refused as before" {
              let! written = turn false
              let written: Page = Expect.wantOk written "played"
              Expect.isNone written.Round "no fight"
              Expect.equal written.Timings["calmedstruck"] 0.0 "not counted"

              Expect.isTrue
                  (written.Rolls
                   |> List.exists (function
                       | Refused(who, reason) -> who = miraId && reason.Contains "nobody here is its target"
                       | _ -> false))
                  "refused"
          } ]
