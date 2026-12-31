/// A blow that finds nobody in the log, at a monster that the page tells of (docs/design/real-monsters.md, section 6), through
/// a whole turn.
module RPGGen.Engine.Tests.WhomStepTests

open System.Collections.Concurrent
open System.Net.Http
open System.Threading
open System.Threading.Tasks
open Expecto
open RPGGen.Core
open RPGGen.Engine

let private setup = Setup.opening Samples.compass |> Result.defaultWith (failwithf "opening: %A")
let private start = Evolve.fold Evolve.empty setup
let private miraId = CharacterId "mira"
let private guardId = CharacterId "skeleton-guard"

/// Answers the question "Whom is the blow at?" with the option that begins with these words, and no other question.
type private Whom(chosen: string) =
    inherit HttpMessageHandler()
    let asked = ConcurrentQueue<string>()
    member _.Asked = List.ofSeq asked

    override _.SendAsync(request, ct) =
        task {
            let! body =
                match request.Content with
                | null -> Task.FromResult ""
                | content -> content.ReadAsStringAsync ct

            if not (body.Contains "Whom is the blow at?") then
                return raise (HttpRequestException "no other question is answered")
            else
                asked.Enqueue body

                let letter =
                    body.Split "\\n"
                    |> Array.pick (fun line -> if line.Contains $": {chosen}" then Some(line.Substring(0, 1)) else None)

                let reply =
                    Json.serialize
                        {| id = "whom"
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

let private stair: Location =
    { start.Locations[start.PartyLocation] with
        Id = LocationId "stair-below"
        Name = "The Stair Below"
        Exits = [] }

let private guard =
    { start.Characters[miraId] with
        Id = guardId
        Name = "Skeleton Guard"
        Kind = NonPlayer
        Attitude = Hostile
        Concept = "a skeleton"
        Location = stair.Id }

let private tam =
    { guard with
        Id = CharacterId "old-tam"
        Name = "Old Tam"
        Attitude = Indifferent
        Concept = "a fisherman"
        Location = start.PartyLocation }

let private page number events narration =
    { NotebookPromptTests.blank number with
        Events = events
        Narration = narration }

let private pages =
    [ page
          0
          (setup
           @ [ LocationCreated stair
               ExitAdded(
                   start.PartyLocation,
                   { Label = "down the stair"
                     To = stair.Id
                     Tags = Set.empty }
               )
               CharacterCreated guard
               CharacterCreated tam ])
          "A heap of bones and rust stands up from the wet sand. The heap of bones comes at Mira with its jaw open." ]

/// Mira strikes at the only person whom the Interpreter could pick, who is no foe.
let private stab: PlannedAction =
    { Actor = miraId
      Intent = "Mira stabs the heap of bones"
      Kind = Attack(CharacterId "old-tam", None) }

let private turnOf (input: string) isRound (chosen: string) (actions: PlannedAction list) =
    task {
        let handler = new Whom(chosen)
        use http = new HttpClient(handler)

        let resolution: RoundResolution =
            { Turns = []
              Reply = None
              Ops = []
              Illustration = { Shot = "Mira strikes"; Mood = "grim" }
              Summary = "Mira struck." }

        // A page with no round is answered in another shape.
        let plain: Resolution =
            { Beat = "Mira strikes."
              Reply = None
              Time = Moments 6
              Ops = []
              Illustration = resolution.Illustration
              Summary = resolution.Summary }

        let resolved = if isRound then Json.serialize resolution else Json.serialize plain


        let engine =
            { Shared.create http Llm.defaults with
                Notebook = false
                Interpreter = DrawnInTests.agent "interpreter" (Json.serialize { Actions = actions })
                WhomNamer = DrawnInTests.agent "whomnamer" """{"Name":"the heap of bones","Pronouns":"It"}"""
                Resolver = DrawnInTests.agent "resolver" resolved
                Narrator = DrawnInTests.agent "narrator" "Steel rings on bone." }

        let! page = Pipeline.turn engine PipelineTests.header pages input ignore CancellationToken.None

        return Expect.wantOk page "played", handler.Asked.Length
    }

let private turn isRound = turnOf "stab the heap of bones" isRound

let private struck (page: Page) =
    page.Rolls
    |> List.choose (function
        | Attacked(attacker, target, _, _, _, _, _, _) when attacker = miraId -> Some target
        | _ -> None)

[<Tests>]
let tests =
    testList
        "a blow at a monster that only the page has"
        [ testTask "a foe near by comes in, and the page is a round" {
              let! (written: Page), asked = turn true "Skeleton Guard: the page" [ stab ]
              Expect.equal asked 2 "one question, in two orders"
              Expect.equal written.Events.Head (CharacterMoved(guardId, start.PartyLocation)) "stored, and first"
              Expect.equal written.Round (Some 1) "a round page"
              Expect.equal (struck written) [ guardId ] "the blow is rolled at it"
              Expect.equal (written.Timings["whomasked"], written.Timings["whomknown"]) (1.0, 1.0) "counted"
              let after = Evolve.ofPages (pages @ [ written ])
              Expect.equal after.Characters[guardId].Location after.PartyLocation "replayed, it is with the party"
          }

          testTask "one that nobody made is made, with the page's words, and is struck" {
              let! (written: Page), _ = turn true "a beast, a monster" [ stab ]

              match written.Events.Head with
              | CharacterCreated foe ->
                  Expect.equal (foe.Name, foe.Attitude) ("Heap of Bones", Hostile) "named from the page"
                  Expect.stringContains foe.Visual "stands up from the wet sand" "its look is the page's"
                  Expect.equal (struck written) [ foe.Id ] "the blow is rolled at it"
              | other -> failtestf "%A" other

              Expect.equal written.Timings["whomnew"] 1.0 "counted"
          }

          testTask "another hero's check on the page where one is made is played" {
              let! (written: Page), _ =
                  turn
                      true
                      "a beast, a monster"
                      [ stab
                        { Actor = CharacterId "bram"
                          Intent = "Bram vaults over the crates"
                          Kind = Check("the crates", SkillCheck Acrobatics, Medium, Normal, None) } ]

              Expect.isTrue written.Events.Head.IsCharacterCreated "made"
          }

          testTask "a thing stays a thing: nobody comes" {
              let! (written: Page), asked = turn false "no enemy who is with them now" [ stab ]
              Expect.equal asked 1 "the first order settles it"

              Expect.isFalse
                  (written.Events |> List.exists (fun event -> event.IsCharacterCreated || event.IsCharacterMoved))
                  "nobody"

              Expect.equal (written.Timings["whomknown"], written.Timings["whomnew"]) (0.0, 0.0) "nothing"
          }

          testTask "a blow at somebody who is named is not asked about" {
              let! _, asked =
                  turnOf
                      "Mira stabs Old Tam"
                      false
                      "Skeleton Guard"
                      [ (let named = "Mira stabs Old Tam" in { stab with Intent = named }) ]

              Expect.equal asked 0 "not asked"
          } ]
