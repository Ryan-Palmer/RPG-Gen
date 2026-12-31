/// A yes to the price that the page before named (#621, docs/design/yes-to-a-price.md), through whole turns with a stand-in
/// model: when it is asked, and whose act the page then is.
module RPGGen.Engine.Tests.YesToPriceTests

open System.Collections.Concurrent
open System.Net
open System.Net.Http
open System.Threading
open System.Threading.Tasks
open Expecto
open Microsoft.Extensions.AI
open RPGGen.Core
open RPGGen.Engine

/// Answers the question about the yes with these words in turn, and no other question.
type private Server(words: string list) =
    inherit HttpMessageHandler()
    let asked = ConcurrentQueue<string>()
    member _.Asked = List.ofSeq asked

    override _.SendAsync(request, ct) =
        task {
            let! body =
                match request.Content with
                | null -> Task.FromResult ""
                | content -> content.ReadAsStringAsync ct

            if body.Contains "Do these words only say yes" then
                asked.Enqueue body

                let reply =
                    """{"choices":[{"logprobs":{"content":[{"token":"WORD","top_logprobs":[{"token":"WORD","logprob":-0.01}]}]}}]}"""
                        .Replace("WORD", words[asked.Count - 1])

                return
                    new HttpResponseMessage(
                        HttpStatusCode.OK,
                        Content = new StringContent(reply, System.Text.Encoding.UTF8, "application/json")
                    )
            else
                return new HttpResponseMessage(HttpStatusCode.BadRequest)
        }

let private setup = Setup.opening Samples.compass |> Result.defaultWith (failwithf "opening: %A")
let private start = Evolve.fold Evolve.empty setup
let private miraId, private bramId = CharacterId "mira", CharacterId "bram"
let private maudId = CharacterId "sister-maud"

let private maud =
    { start.Characters[miraId] with
        Id = maudId
        Name = "Sister Maud"
        Kind = NonPlayer
        Attitude = Friendly
        Concept = "a healer"
        StatBlock = None }

let private asks: PlannedAction =
    { Actor = bramId
      Intent = "asks Sister Maud what she takes for dressing his arm"
      Kind = NoRoll "a question" }

let private price = "One gold will do it."

let private opening =
    { NotebookPromptTests.blank 0 with
        Events = setup @ [ CharacterCreated maud; GoldChanged(bramId, 5) ]
        Narration = "The rain falls." }

/// The page on which Sister Maud says this.
let private saying says =
    { NotebookPromptTests.blank 1 with
        Input = "Bram asks Sister Maud what she takes for dressing his arm."
        Actions = [ asks ]
        Beat = $"She nods at the sleeve. Sister Maud says: “{says}”"
        Narration = $"She nods at the sleeve. “{says}” Sister Maud said." }

let private other =
    { NotebookPromptTests.blank 2 with
        Input = "They wait."
        Beat = "The rain goes on."
        Narration = "The rain goes on." }

/// What the reader makes of a line that it cannot place.
let private unpacks: PlannedAction =
    { Actor = miraId
      Intent = "Mira unpacks her gear"
      Kind = NoRoll "easy" }

/// A model with this one answer, which keeps what it was sent.
let private keeping (sent: ConcurrentQueue<string>) name (reply: string) =
    let client =
        { new IChatClient with
            member _.GetResponseAsync(messages, _, _) =
                sent.Enqueue(messages |> Seq.map _.Text |> String.concat "\n")
                Task.FromResult(ChatResponse(ChatMessage(ChatRole.Assistant, reply)))

            member _.GetStreamingResponseAsync(messages, _, _) =
                (new NarrationTests.StubChat([ reply ]) :> IChatClient).GetStreamingResponseAsync(messages)

            member _.GetService(_, _) = null
            member _.Dispose() = () }

    Llm.agent client name "" 0.0f

/// The page, the questions about the yes, and what the Resolver was sent.
let private turnWith pages input words =
    task {
        let sent = ConcurrentQueue<string>()
        let server = new Server(words)
        use http = new HttpClient(server)

        let engine =
            { Shared.create http Llm.defaults with
                Notebook = false
                Interpreter = DrawnInTests.agent "interpreter" (Json.serialize { Actions = [ unpacks ] })
                Resolver = keeping sent "resolver" (Json.serialize ResolveTests.resolution)
                Narrator = DrawnInTests.agent "narrator" "The rain falls on." }

        let! page = Pipeline.turn engine PipelineTests.header pages input ignore CancellationToken.None

        return Expect.wantOk page "played", server.Asked, List.ofSeq sent
    }

let private turn pages input words =
    task {
        let! page, asked, _ = turnWith pages input words
        return page, asked
    }

let private yes = "Yes, do that, please."

let private yard =
    { start.Locations[start.PartyLocation] with
        Id = LocationId "far-yard"
        Name = "The Far Yard"
        Exits = [] }

let private left =
    { saying price with
        Events = [ LocationCreated yard; CharacterMoved(maudId, yard.Id) ] }

/// Where no price stands that the party can say yes to.
let private noPrice =
    [ "no sum was named", [ opening; saying "It will sting a little." ]
      "a page came between", [ opening; saying price; other ]
      "she has gone", [ opening; left ]
      "she threatens them",
      [ opening
        { saying "Ten gold and you may pass." with
            Events = [ AttitudeChanged(maudId, Hostile) ] } ]
      "she owes them a reward",
      [ opening
        { saying "I'll give you ten gold for it." with
            Events =
                [ PromiseMade
                      { Id = PromiseId "p1"
                        From = maudId
                        Amount = 10
                        Item = None
                        For = "finding the bell"
                        Made = start.Clock
                        Open = true } ] } ]
      "it is paid already",
      [ opening
        { saying "One gold, and here you are." with
            Events = [ GoldChanged(bramId, -1) ] } ]
      "a round of a fight", [ opening; { saying price with Round = Some 1 } ] ]

[<Tests>]
let tests =
    testList
        "a yes to a price (#621)"
        [ testTask "it is the act of the hero who asked, and nothing else is played" {
              let! (page: Page), (asked: string list) = turn [ opening; saying price ] yes [ "YES"; "YES" ]
              Expect.equal asked.Length 2 "both orders"
              Expect.stringContains asked.Head price "her own words are in the question"

              match page.Actions with
              | [ act ] ->
                  Expect.equal act.Actor bramId "Bram asked"
                  Expect.stringContains act.Intent "Sister Maud's price" "whose price"
                  Expect.stringContains act.Intent price "and what it is"
                  Expect.isTrue act.Kind.IsNoRoll "no dice"
              | acts -> failtestf "one act, not %A" acts

              Expect.equal page.Timings["yestold"] 1.0 "counted"
          }

          testTask "the Resolver is told who says yes, to whom and to what" {
              let! _, _, (sent: string list) = turnWith [ opening; saying price ] yes [ "YES"; "YES" ]
              let acts = sent.Head.Substring(sent.Head.IndexOf "ACTIONS:")
              Expect.stringContains acts "- Bram says yes to Sister Maud's price" "who, and to whom"
              Expect.stringContains acts price "and the price"
          }

          testTask "the hero whom the words name makes the deal" {
              let! (page: Page), _ = turn [ opening; saying price ] "Fine, deal. Mira pays." [ "YES"; "YES" ]
              Expect.equal (page.Actions |> List.map _.Actor) [ miraId ] "Mira"
          }

          testTask "whoever dealt with her pays, not the hero who only looked on, nor the one it is for" {
              let looksOn =
                  { asks with
                      Actor = miraId
                      Intent = "watches the door" }

              let two =
                  { saying price with
                      Actions = [ looksOn; asks ] }

              let askedByMira =
                  { saying price with
                      Actions = [ { asks with Actor = miraId } ] }

              for name, page, words, dealer in
                  [ "Mira only watches", two, yes, bramId
                    "it is for Bram", askedByMira, "Yes, please do it for Bram.", miraId ] do
                  let! (page: Page), _ = turn [ opening; page ] words [ "YES"; "YES" ]
                  Expect.equal (page.Actions |> List.map _.Actor) [ dealer ] name
          }

          testTask "a bed for the night is a rest too, and that is the reader's to find" {
              let! _, (asked: string list) =
                  turn [ opening; saying "Two silver a bed." ] "Yes, we'll take them for the night." []

              Expect.isEmpty asked "not asked"
          }

          testTask "any doubt leaves the words to the reader" {
              for words in [ [ "NO" ]; [ "YES"; "NO" ] ] do
                  let! (page: Page), (asked: string list) = turn [ opening; saying price ] yes words
                  Expect.equal asked.Length words.Length "asked until a no"
                  Expect.equal (page.Actions |> List.map _.Intent) [ unpacks.Intent ] "as it was read"
          }

          yield!
              noPrice
              |> List.map (fun (name, pages) ->
                  testTask $"not asked: {name}" {
                      let! (page: Page), (asked: string list) = turn pages yes [ "NO" ]
                      Expect.isEmpty asked name
                      Expect.equal (page.Actions |> List.map _.Intent) [ unpacks.Intent ] name
                  }) ]
