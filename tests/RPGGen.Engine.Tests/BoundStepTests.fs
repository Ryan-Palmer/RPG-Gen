/// Somebody whom the party ties up (docs/design/bound.md) in whole turns, with a fake model: the question answers, and the log
/// and the later pages know it.
module RPGGen.Engine.Tests.BoundStepTests

open System.Collections.Concurrent
open System.Net.Http
open System.Threading
open System.Threading.Tasks
open Expecto
open RPGGen.Core
open RPGGen.Engine

/// Answers the question about ropes with the letter of the option that holds `chosen`, and no other question at all.
type private Reader(chosen: string) =
    inherit HttpMessageHandler()
    let asked = ConcurrentQueue<string>()
    member _.Asked = List.ofSeq asked

    override _.SendAsync(request, ct) =
        task {
            let! body =
                match request.Content with
                | null -> Task.FromResult ""
                | content -> content.ReadAsStringAsync ct

            if not (body.Contains "When the page ends, how do things stand with") then
                return raise (HttpRequestException "no other question is answered")
            else
                asked.Enqueue body

                let letter =
                    body.Split "\\n"
                    |> Array.pick (fun line -> if line.Contains $": {chosen}" then Some(line.Substring(0, 1)) else None)

                let reply =
                    Json.serialize
                        {| id = "bound"
                           ``object`` = "chat.completion"
                           created = 0
                           model = Llm.defaults.Model
                           choices =
                            [ {| index = 0
                                 finish_reason = "stop"
                                 message =
                                  {| role = "assistant"
                                     content = letter |}
                                 logprobs =
                                  {| content =
                                      [ {| token = letter
                                           logprob = 0.0
                                           top_logprobs = [ {| token = letter; logprob = 0.0 |} ] |} ] |} |} ] |}

                return
                    new HttpResponseMessage(
                        Content = new StringContent(reply, System.Text.Encoding.UTF8, "application/json")
                    )
        }

let private rook = CharacterId "rook"

let private opening =
    let events = Setup.opening Samples.compass |> Result.defaultWith (failwithf "opening: %A")
    let world = Evolve.fold Evolve.empty events

    let made =
        Decide.applyOps
            (Decide.unchecked (Rng.seeded 1UL))
            world
            [ CreateLocation
                  { Name = "Toll House"
                    Description = "a stone house on the coast road"
                    Visual = "low stone house"
                    ConnectTo = Some(Place "here")
                    WayThere = "a short walk up the shore path"
                    WayBack = "down to the beach"
                    PartyEntersNow = false }
              CreateCharacter
                  { Name = "Rook"
                    Pronouns = Some Pronouns.He
                    Concept = "a bandit"
                    Visual = "a thin man in a patched coat"
                    Description = "Beaten and sullen."
                    StatBlock = Some "bandit"
                    Attitude = Indifferent
                    Place = Place "here"
                    Carrying = [] } ]
        |> fun (_, events, _) -> events

    { NotebookPromptTests.blank 0 with
        Narration = "Rook the bandit sits in the mud, beaten."
        Events = events @ made @ [ FoesPaid [ rook ] ] }

/// One page more: `beat` is the Resolver's, `chosen` how the option that the model picks begins.
let private turn (pages: Page list) (chosen: string) (input: string) (beat: string) ops =
    task {
        let reader = new Reader(chosen)

        let planned: Interpretation =
            { Actions =
                [ { Actor = (Evolve.ofPages pages).Party.Head
                    Intent = input
                    Kind = NoRoll "rope" } ] }

        let resolution =
            { ResolveTests.resolution with
                Beat = beat
                Ops = ops }

        let agent client name = Llm.agent client name "" 0.0f
        let answering text = CampaignTurnTests.answering (ConcurrentQueue()) text

        let engine =
            { Shared.create (new HttpClient(reader)) Llm.defaults with
                Interpreter = agent (answering (Json.serialize planned)) "interpreter"
                Resolver = agent (answering (Json.serialize resolution)) "resolver"
                Narrator = agent (new NarrationTests.StubChat([ beat ])) "narrator" }

        let! outcome = Pipeline.turn engine PipelineTests.header pages input ignore CancellationToken.None
        let page: Page = Expect.wantOk outcome "played"
        return pages @ [ page ], reader.Asked
    }

let private isBound (pages: Page list) =
    let world = Evolve.ofPages pages
    World.isBound world world.Characters[rook]

[<Tests>]
let tests =
    testList
        "somebody tied up in a turn"
        [ testTask "tied up, then freed" {
              let! (tied: Page list), (asked: string list) =
                  turn [ opening ] "tied up:" "We tie Rook's hands." "They tie Rook's hands behind his back." []

              Expect.isTrue (isBound tied) "tied up"
              Expect.equal asked.Length 2 "both orders"
              Expect.equal (List.last tied).Timings["boundset"] 1.0 "counted"

              let state = Slice.resolversState false (Evolve.ofPages tied) tied
              Expect.stringContains state "tied up, the party's prisoner" "the Resolver reads it"

              let! (freed: Page list), _ = turn tied "loose" "We cut Rook loose." "They cut the ropes off Rook." []
              Expect.isFalse (isBound freed) "free"
          }

          testTask "a typed walk with a hand-over in it, and a move of one let go" {
              let! (tied: Page list), _ =
                  turn [ opening ] "tied up:" "We tie Rook's hands." "They tie Rook's hands." []

              let place = (Evolve.ofPages tied).Locations[(Evolve.ofPages tied).PartyLocation]
              let away = Place(Id.location place.Exits.Head.To)

              let! (freed: Page list), _ =
                  turn
                      tied
                      "loose"
                      "We cut Rook loose."
                      "They cut Rook loose and he runs."
                      [ MoveCharacter(rook, away) ]

              let world = Evolve.ofPages freed
              Expect.isFalse (isBound freed) "free"
              Expect.equal world.Characters[rook].Location place.Exits.Head.To "and off"

              let input = $"We walk to {World.placeName world place.Exits.Head.To} and let Rook go there."
              let! (walked: Page list), (asked: string list) = turn tied "loose" input "They let Rook go." []
              Expect.isNonEmpty asked "asked, though the walk came first"
              Expect.isFalse (isBound walked) "free"
          }

          testTask "tied up on the page that sets out over a road of days: the journey keeps it" {
              let toll = LocationId "toll-house"
              let here = (Evolve.ofPages [ opening ]).PartyLocation

              let far =
                  { opening with
                      Events =
                          opening.Events
                          @ [ WayMeasured
                                  { One = here
                                    Other = toll
                                    Miles = 40
                                    Terrain = Terrain.Open } ] }

              let playing chosen =
                  turn [ far ] chosen "We tie Rook up." "They tie Rook up and set out." [ MoveParty toll ]

              let! (along: Page list), _ = playing "tied up:"
              let after = Evolve.ofPages along
              Expect.isTrue ((List.last along).Events |> List.exists _.IsRoadTaken) "a journey"
              Expect.isTrue (isBound along) "tied up"
              Expect.equal after.Characters[rook].Location after.PartyLocation "led along"

              let! (left: Page list), _ = playing "tied up and left:"
              Expect.isTrue (isBound left) "tied up"
              Expect.equal (Evolve.ofPages left).Characters[rook].Location here "left behind"
          }

          testTask "said and not done, and not sure: nothing changes" {
              let! (pages: Page list), _ =
                  turn [ opening ] "not tied up" "We talk of tying Rook up." "They argue about the rope." []

              Expect.isFalse (isBound pages) "free"
              // No option begins so: the model gives no answer.
              let! (pages: Page list), _ = turn [ opening ] "none such" "We tie Rook up." "They try." []
              Expect.isFalse (isBound pages) "still free"
          }

          testTask "a page about something else asks nothing of a man who stands free" {
              let world = Evolve.ofPages [ opening ]

              let away =
                  { opening with
                      Events = opening.Events @ [ AttitudeChanged(rook, Hostile) ] }

              let name = World.characterName world world.Party.Head
              let! (_: Page list), (asked: string list) = turn [ away ] "tied up:" $"{name} sings." $"{name} sings." []
              Expect.isEmpty asked "not asked"
          } ]
