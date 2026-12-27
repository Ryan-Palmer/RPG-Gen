/// A weapon thrown with no fight on (#554, docs/design/thrown-weapons.md), through two whole turns: it lies on the ground
/// after the first, and the second begins with it in hand.
module RPGGen.Engine.Tests.ThrownOffFightTests

open System.Net.Http
open System.Threading
open System.Threading.Tasks
open Expecto
open Microsoft.Extensions.AI
open RPGGen.Core
open RPGGen.Engine

let private setup = Setup.opening Samples.compass |> Result.defaultWith (failwithf "opening: %A")
let private start = Evolve.fold Evolve.empty setup
let private miraId = CharacterId "mira"

let private sword =
    start.Items.Values |> Seq.find (fun item -> item.Name = "Shortsword" && item.Holder = HeldBy miraId)

let private opening =
    { NotebookPromptTests.blank 0 with
        Events = setup
        Narration = "The rain falls." }

let private agent name (reply: string) =
    let client =
        { new IChatClient with
            member _.GetResponseAsync(_, _, _) = Task.FromResult(ChatResponse(ChatMessage(ChatRole.Assistant, reply)))

            member _.GetStreamingResponseAsync(messages, _, _) =
                (new NarrationTests.StubChat([ reply ]) :> IChatClient).GetStreamingResponseAsync(messages)

            member _.GetService(_, _) = null
            member _.Dispose() = () }

    Llm.agent client name "" 0.0f

/// One turn of Mira's; every side question goes unanswered.
let private turn (pages: Page list) (action: PlannedAction) (ops: Op list) =
    task {
        use http = new HttpClient(new Cassette.Handler(Cassette.Replay "no-such-folder"))

        let resolution =
            { ResolveTests.answer ops with
                Beat = "Mira's shortsword flies into the dark." }

        let engine =
            { Shared.create http Llm.defaults with
                Notebook = false
                Interpreter = agent "interpreter" (Json.serialize { Actions = [ action ] })
                Resolver = agent "resolver" (Json.serialize resolution)
                Narrator = agent "narrator" "The steel rings in the dark." }

        let! page =
            Pipeline.turn engine PipelineTests.header pages $"{action.Intent}." ignore CancellationToken.None

        return Expect.wantOk page "played"
    }

[<Tests>]
let tests =
    testList
        "a weapon thrown with no fight on, turn by turn (#554)"
        [ testTask "it is in hand again as the next page begins, by the page's first events" {
              let throwing =
                  { Actor = miraId
                    Intent = "Mira hurls her shortsword at the thing in the dark"
                    Kind = Impossible "nobody is there" }

              let! (first: Page) = turn [ opening ] throwing [ TransferItem(sword.Id, Destination "here") ]
              let after = Evolve.ofPages [ opening; first ]
              Expect.isNone first.Round "no fight"
              Expect.equal after.Items[sword.Id].Holder (InLocation start.PartyLocation) "on the ground"

              let told = Slice.facts start after first.Events |> String.concat "; "
              Expect.stringContains told "Shortsword: now on the ground here" "told as in a fight"

              let looks =
                  { throwing with
                      Intent = "Mira listens at the cave mouth"
                      Kind = NoRoll "ordinary" }

              let! (second: Page) = turn [ opening; first ] looks []

              Expect.equal
                  (List.truncate 2 second.Events)
                  [ ItemTransferred(sword.Id, HeldBy miraId); Equipped(miraId, sword.Id) ]
                  "stored, and first"

              let later = Evolve.ofPages [ opening; first; second ]
              Expect.equal later.Characters[miraId].Equipped start.Characters[miraId].Equipped "ready as before"
          } ]
