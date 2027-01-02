/// A spell cast on a page is told by its look to the Narrator and the painter's brief (#670), through a whole turn.
module RPGGen.Engine.Tests.SpellLookTests

open System
open System.Collections.Concurrent
open System.Net.Http
open System.Threading
open System.Threading.Tasks
open Expecto
open Microsoft.Extensions.AI
open RPGGen.Core
open RPGGen.Engine

let private bram = CharacterId "bram"
let private setup = Setup.opening Samples.compass |> Result.defaultWith (failwithf "opening: %A")

/// Compass Bay with its Bram as a cleric, trained in the armour he wears.
let private asCaster =
    setup
    |> List.map (function
        | CharacterCreated character when character.Id = bram ->
            CharacterCreated { character with Class = Some "cleric" }
        | event -> event)

let private pages =
    [ { NotebookPromptTests.blank 0 with
          Events = asCaster @ [ SpellsSet(bram, Set [ "mage-hand" ]) ]
          Narration = "The rain falls." } ]

let private does kind : PlannedAction =
    { Actor = bram
      Intent = "Bram lifts the lantern down from the beam"
      Kind = kind }

/// A narrator that keeps what it is asked.
let private overheard (asked: ConcurrentQueue<string>) =
    let inner = DrawnInTests.agent "narrator" "The lantern drifts down."

    let client =
        { new IChatClient with
            member _.GetResponseAsync(_, _, _) = failwith "streamed only"

            member _.GetStreamingResponseAsync(messages, _, _) =
                let messages = List.ofSeq messages
                messages |> List.iter (_.Text >> asked.Enqueue)

                (new NarrationTests.StubChat([ "The lantern drifts down." ]) :> IChatClient)
                    .GetStreamingResponseAsync(messages)

            member _.GetService(_, _) = null
            member _.Dispose() = () }

    Llm.agent client inner.Name "" 0.0f

/// One turn with this act of Bram's: the page, and the Narrator's request.
let private turn (action: PlannedAction) =
    task {
        use http = new HttpClient(new Cassette.Handler(Cassette.Replay "no-such-folder"))
        let asked = ConcurrentQueue<string>()

        let resolution: Resolution =
            { Beat = "Bram lifts the lantern down."
              Reply = None
              Time = Moments 1
              Ops = []
              Illustration =
                { Shot = "Bram and a lantern"
                  Mood = "calm" }
              Summary = "Bram got a lantern." }

        let engine =
            { Shared.create http Llm.defaults with
                Notebook = false
                Interpreter = DrawnInTests.agent "interpreter" (Json.serialize { Actions = [ action ] })
                Resolver = DrawnInTests.agent "resolver" (Json.serialize resolution)
                Narrator = overheard asked }

        let! page =
            Pipeline.turn engine PipelineTests.header pages "Bram lifts the lantern down." ignore CancellationToken.None

        let request = asked |> Seq.filter (fun text -> text.Contains "Tell it.") |> Seq.exactlyOne
        return Expect.wantOk page "played", request
    }

/// What the painter's brief is asked for a page.
let private brief (page: Page) =
    task {
        let asked = ConcurrentQueue<string>()

        let handler =
            { new HttpMessageHandler() with
                member _.SendAsync(request, ct) =
                    task {
                        match request.Content with
                        | null -> ()
                        | content ->
                            let! body = content.ReadAsStringAsync ct
                            asked.Enqueue body

                        return new HttpResponseMessage(Net.HttpStatusCode.InternalServerError)
                    } }

        use http = new HttpClient(handler)
        let world = Evolve.ofPages (pages @ [ page ])

        let! _ =
            SceneStep.describer
                http
                Llm.defaults
                page
                world
                { Shot = "Bram and a lantern"
                  Mood = "" }
                [ world.Characters[bram] ]
                CancellationToken.None

        // The request's own words, as the model reads them.
        use body = Text.Json.JsonDocument.Parse(Seq.head asked)

        return
            body.RootElement.GetProperty("messages").EnumerateArray()
            |> Seq.map (fun message -> message.GetProperty("content").ToString())
            |> String.concat "\n"
    }

let private times (part: string) (text: string) = (text.Length - text.Replace(part, "").Length) / part.Length

let private look = Spells.looks["mage-hand"]

let private line =
    $"Mage Hand looks so: {look} Show it, in words of your own; the player's own words for how it looks come first."

[<Tests>]
let tests =
    testList
        "a spell's look on the page (#670)"
        [ testTask "a cast is told by its look, once, and nothing else of the request changes" {
              let! (page: Page), (cast: string) = turn (does (Cast(SpellId "mage-hand", [])))
              let! (_: Page), (plain: string) = turn (does (NoRoll "easy"))

              Expect.equal (times look cast) 1 "once"
              Expect.isFalse (plain.Contains "looks so") "no spell, no line"
              Expect.equal (cast.Replace("\n\n" + line, "")) plain "the line is all that differs"

              let! (read: string) = brief page
              Expect.equal (times look read) 1 "the painter's brief has it once"
          }

          testTask "a refused cast has no line" {
              let! (page: Page), (request: string) = turn (does (Cast(SpellId "light", [])))

              Expect.isTrue (page.Rolls |> List.exists _.IsRefused) "Bram does not know it"
              Expect.isFalse (request.Contains "looks so") "the Narrator"

              let! (read: string) = brief page
              Expect.isFalse (read.Contains "looks so") "the painter's brief"
          }

          test "a brief with no spell is asked as before" {
              Expect.equal
                  (ScenePrompts.request "Go." "They go." "" "Two walkers" [ "Mira" ])
                  "The player wrote: Go.\n\nThe page:\nThey go.\n\nThe storyteller's idea for the picture: Two walkers\n\nThe people to draw, 1: Mira."
                  "byte for byte"
          } ]
