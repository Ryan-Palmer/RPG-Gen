/// A yes to the price that the page before named (#621, docs/design/yes-to-a-price.md), through whole turns with a stand-in
/// model: when it is asked, and whose act the page then is.
module RPGGen.Engine.Tests.YesToPriceTests

open System.Collections.Concurrent
open System.Net
open System.Net.Http
open System.Threading
open System.Threading.Tasks
open Expecto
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

let private turn pages input words =
    task {
        let server = new Server(words)
        use http = new HttpClient(server)

        let engine =
            { Shared.create http Llm.defaults with
                Notebook = false
                Interpreter = DrawnInTests.agent "interpreter" (Json.serialize { Actions = [ unpacks ] })
                Resolver = DrawnInTests.agent "resolver" (Json.serialize ResolveTests.resolution)
                Narrator = DrawnInTests.agent "narrator" "The rain falls on." }

        let! page = Pipeline.turn engine PipelineTests.header pages input ignore CancellationToken.None

        return Expect.wantOk page "played", server.Asked
    }

let private yes = "Yes, do that, please."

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

          testTask "the hero whom the words name makes the deal" {
              let! (page: Page), _ = turn [ opening; saying price ] "Fine, deal. Mira pays." [ "YES"; "YES" ]
              Expect.equal (page.Actions |> List.map _.Actor) [ miraId ] "Mira"
          }

          testTask "any doubt leaves the words to the reader" {
              for words in [ [ "NO" ]; [ "YES"; "NO" ] ] do
                  let! (page: Page), (asked: string list) = turn [ opening; saying price ] yes words
                  Expect.equal asked.Length words.Length "asked until a no"
                  Expect.equal (page.Actions |> List.map _.Intent) [ unpacks.Intent ] "as it was read"
          }

          testTask "nothing is asked where no price stands" {
              let yard =
                  { start.Locations[start.PartyLocation] with
                      Id = LocationId "far-yard"
                      Name = "The Far Yard"
                      Exits = [] }

              let left =
                  { saying price with
                      Events = [ LocationCreated yard; CharacterMoved(maudId, yard.Id) ] }

              for name, pages in
                  [ "no sum was named", [ opening; saying "It will sting a little." ]
                    "a page came between", [ opening; saying price; other ]
                    "she has gone", [ opening; left ]
                    "a round of a fight", [ opening; { saying price with Round = Some 1 } ] ] do
                  let! (page: Page), (asked: string list) = turn pages yes []
                  Expect.isEmpty asked name
                  Expect.equal (page.Actions |> List.map _.Intent) [ unpacks.Intent ] name
          } ]
