/// The slips that code mends in the Resolver's answer (docs/design/rehearsal-small.md), through a whole turn with a stand-in model.
module RPGGen.Engine.Tests.AnswerSlipsTurnTests

open System.Net
open System.Net.Http
open System.Threading
open System.Threading.Tasks
open Expecto
open RPGGen.Core
open RPGGen.Engine

/// No side question is answered.
type private Silent() =
    inherit HttpMessageHandler()
    override _.SendAsync(_, _) = Task.FromResult(new HttpResponseMessage(HttpStatusCode.BadRequest))

let private setup = Setup.opening Samples.compass |> Result.defaultWith (failwithf "opening: %A")
let private start = Evolve.fold Evolve.empty setup

let private goesIn: PlannedAction =
    { Actor = CharacterId "mira"
      Intent = "Mira goes through the archway into the market"
      Kind = NoRoll "an open way" }

let private market =
    CreateLocation
        { Name = "The Market Square"
          Description = "Stalls under wet canvas."
          Visual = "stalls in the mist"
          ConnectTo = Some(Place "here")
          WayThere = "through the archway"
          WayBack = "through the archway"
          PartyEntersNow = true }

let private seller =
    CreateCharacter
        { Name = "Barnaby"
          Pronouns = Some Pronouns.He
          Concept = "a merchant"
          Visual = "a stout man behind a stall"
          Description = ""
          StatBlock = None
          Attitude = Friendly
          Place = Place(Id.location start.PartyLocation)
          Carrying = [ "barnaby-healer-kit" ] }

[<Tests>]
let tests =
    testList
        "slips in the answer, in a turn"
        [ testTask "the seller stands in the market that the page goes into, and his kit has a name" {
              let http = new HttpClient(new Silent())

              let engine =
                  { Shared.create http Llm.defaults with
                      Notebook = false
                      Interpreter = DrawnInTests.agent "interpreter" (Json.serialize { Actions = [ goesIn ] })
                      Resolver =
                          DrawnInTests.agent
                              "resolver"
                              (Json.serialize
                                  { ResolveTests.resolution with
                                      Beat = "They go through the archway. Barnaby stands at a stall."
                                      Reply = None
                                      Ops = [ market; seller ] })
                      Narrator = DrawnInTests.agent "narrator" "Barnaby stood at his stall in the market." }

              let opening =
                  { NotebookPromptTests.blank 0 with
                      Events = setup
                      Narration = "The rain falls." }

              let! played =
                  Pipeline.turn
                      engine
                      PipelineTests.header
                      [ opening ]
                      "We go through the archway into the market."
                      ignore
                      CancellationToken.None

              let world = Evolve.ofPages [ opening; Expect.wantOk played "played" ]
              let barnaby = world.Characters.Values |> Seq.find (fun one -> one.Name = "Barnaby")
              Expect.notEqual world.PartyLocation start.PartyLocation "the party went in"
              Expect.equal barnaby.Location world.PartyLocation "he is there"

              Expect.isTrue
                  (world.Items.Values |> Seq.exists (fun one -> one.Name = "barnaby healer kit"))
                  "no id for a name"
          } ]
