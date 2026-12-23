/// The person the party speaks to answers in words (#379, docs/design/people-answer.md): the reply's schema and note, code's
/// check, and the line's way to the page. The calls are stubbed.
module RPGGen.Engine.Tests.ReplyTests

open System.Net.Http
open System.Threading
open System.Threading.Tasks
open Expecto
open Microsoft.Extensions.AI
open RPGGen.Core
open RPGGen.Engine

let private miraId = CharacterId "mira"
let private tamId = CharacterId "tam"

let private setup = Setup.opening Samples.compass |> Result.defaultWith (failwithf "opening: %A")

let private tam =
    let mira = (Evolve.fold Evolve.empty setup).Characters[miraId]

    { mira with
        Id = tamId
        Name = "Tam"
        Kind = NonPlayer
        Concept = "a fisherman"
        Visual = "an old fisherman"
        Description = "He mends a net."
        Pronouns = Some Pronouns.He
        Attitude = Indifferent }

let private page number events narration =
    { NotebookPromptTests.blank number with
        Events = events
        Summary = "They came to the beach."
        Narration = narration }

let private alone = [ page 0 setup "The rain falls." ]
let private met = [ page 0 (setup @ [ CharacterCreated tam ]) "Tam mends a net." ]
let private world = Evolve.ofPages met
let private seen world = PlayersView.seen met "" world

let private reply who says : Reply = { Who = ReplierId who; Says = says }

/// The words `Replies.line` lets through.
let private says world text = Replies.line world (seen world) (Some(reply "tam" text)) |> Option.map _.Says

let private line text : Replies.Line = { Speaker = tam; Says = text }

let private notebook secret agenda =
    Evolve.fold
        world
        [ NotebookUpdated
              { DmNotebook.Empty with
                  Secrets =
                      [ { Truth = secret
                          Clues = []
                          EarnedOn = None } ]
                  Agendas = Map [ tamId, agenda ] } ]

/// Answers with `text`, and keeps every request it was sent.
let private recording (requests: ResizeArray<string>) (text: string) =
    { new IChatClient with
        member _.GetResponseAsync(messages, _, _) =
            requests.Add(messages |> Seq.map _.Text |> String.concat "\n")
            Task.FromResult(ChatResponse(ChatMessage(ChatRole.Assistant, text)))

        member _.GetStreamingResponseAsync(messages, _, _) =
            requests.Add(messages |> Seq.map _.Text |> String.concat "\n")
            (new NarrationTests.StubChat([ text ]) :> IChatClient).GetStreamingResponseAsync(messages)

        member _.GetService(_, _) = null
        member _.Dispose() = () }

/// A turn on `pages`: the page, the text as it streamed, and what the Resolver and the Narrator were asked.
let private turn (pages: Page list) (answer: Reply option) (narration: string) =
    task {
        use http = new HttpClient(new Cassette.Handler(Cassette.Replay "no-such-folder"))
        let resolving, narrating = ResizeArray<string>(), ResizeArray<string>()
        let events = ResizeArray<Shared.TurnEvent>()

        let resolution: Resolution =
            { Beat = "Tam shakes his head."
              Reply = answer
              Time = Moments 6
              Ops = []
              Illustration = { Shot = "Tam sits"; Mood = "grey" }
              Summary = "Mira asked." }

        let actions =
            { Actions =
                [ { Actor = miraId
                    Intent = "ask about the tide"
                    Kind = NoRoll "talking" } ] }

        let agent name client = Llm.agent client name "" 0.0f
        let engine = Shared.create http Llm.defaults

        let engine =
            { engine with
                Notebook = false
                Interpreter = agent "interpreter" (recording (ResizeArray()) (Json.serialize actions))
                Resolver = agent "resolver" (recording resolving (Json.serialize resolution))
                Narrator = agent "narrator" (recording narrating narration) }

        let! page =
            Pipeline.turn
                engine
                PipelineTests.header
                pages
                "Mira asks about the tide."
                events.Add
                CancellationToken.None

        let streamed =
            events
            |> Seq.choose (function
                | Shared.NarrationDelta delta -> Some delta
                | _ -> None)
            |> String.concat ""

        return Expect.wantOk page "played", streamed, List.ofSeq resolving, List.ofSeq narrating
    }

[<Tests>]
let tests =
    testList
        "the person spoken to answers in words (#379)"
        [ test "the schema asks for a reply only when somebody can answer, from a closed list" {
              let ids = Schema.Ids.ofWorld world
              let without = Schema.forType<Resolution> ids
              let withTam = Schema.forType<Resolution> { ids with Repliers = [ "tam" ] }
              Expect.isFalse (without.Contains "\"Reply\"") "nobody: no field"

              Expect.stringContains
                  withTam
                  "\"Reply\":{\"type\":\"object\",\"properties\":{\"Who\":{\"type\":\"string\",\"enum\":[\"tam\",\"nobody\"]}"
                  "Tam or nobody, never null"

              Expect.isLessThan (withTam.IndexOf "\"Beat\"") (withTam.IndexOf "\"Reply\"") "after the beat"
              Expect.isLessThan (withTam.IndexOf "\"Reply\"") (withTam.IndexOf "\"Ops\"") "before the ops"
          }

          test "code keeps plain words and drops what nobody may say" {
              Expect.equal (says world "“High by noon”") (Some "High by noon.") "no marks, and it ends as speech does"
              Expect.equal (says world " ") None "no words"
              Expect.equal (Replies.line world (seen world) (Some(reply Replies.nobody ""))) None "nobody"
              Expect.equal (Replies.line world (seen world) None) None "not asked for"

              let secret = "the warden sank the grain ship for gold"
              let plotted = notebook secret "keep the strangers away from the old well"
              Expect.equal (says plotted "They say the warden sank the grain ship.") None "a secret's own words"
              Expect.equal (says plotted "I must keep the strangers away from the well.") None "the DM's agenda"
              Expect.isSome (says plotted "Ask the warden about that ship.") "his own words"
          }

          test "a name the players do not know is not said, unless the beat says it" {
              let hidden =
                  Evolve.fold
                      world
                      [ CharacterCreated
                            { tam with
                                Id = CharacterId "ysmay"
                                Name = "Ysmay"
                                Tags = set [ "hidden" ] } ]

              Expect.equal (says hidden "Ysmay did it.") None "hidden"
          }

          test "the line is on the page when its words are quoted, whole or in two" {
              let line = line "High by noon, and gone by dusk."
              let on text = Replies.isOnPage text line
              Expect.isTrue (on "\"High by noon, and gone by dusk,\" said Tam.") "whole"
              Expect.isTrue (on "“High by noon,” said Tam, “and gone by dusk.”") "cut in two"
              Expect.isFalse (on "Tam said it was high by noon, and gone by dusk.") "told, not spoken"
              Expect.isFalse (on "“Leave me be,” said Tam.") "other words"
          }

          testTask "the line joins the beat, and the storyteller is told who speaks" {
              let told = "“High by noon,” said Tam."
              let! (page: Page), _, resolving, narrating = turn met (Some(reply "tam" "High by noon.")) told
              Expect.equal page.Beat "Tam shakes his head. Tam says: “High by noon.”" "the beat"
              Expect.equal page.Narration told "as written"
              Expect.stringContains (List.last resolving) "WHO CAN ANSWER:\n- Tam [tam]" "the Resolver's note"
              Expect.stringContains (List.last narrating) "Tam's words are already written." "the Narrator's"
              Expect.equal (page.Timings["replied"], page.Timings["replyadded"]) (1.0, 0.0) "counted"
          }

          testTask "a line the storyteller left out follows the page, as it streamed" {
              let! (page: Page), streamed, _, _ = turn met (Some(reply "tam" "High by noon.")) "Tam looked up."
              Expect.equal page.Narration "Tam looked up.\n\nTam said, “High by noon.”" "added"
              Expect.equal streamed page.Narration "the reader saw the same"
              Expect.equal page.Timings["replyadded"] 1.0 "counted"
          }

          testTask "with nobody to answer, neither request says a word of it" {
              let! (page: Page), _, (resolving: string list), (narrating: string list) =
                  turn alone None "The rain falls."

              Expect.equal page.Beat "Tam shakes his head." "the beat as written"
              Expect.isFalse ((List.last resolving).Contains "WHO CAN ANSWER") "the Resolver's"
              Expect.isFalse ((List.last narrating).Contains "already written") "the Narrator's"
          } ]
