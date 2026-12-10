// Spike (10 Dec, #31): the offline numbers behind docs/design/retrieval.md. No model is called.
//   sizes <run>          what the slice holds and has lost at the end of each story of a saved run (section 1)
//   misses <quiz run>..  the continuity quiz's wrong answers from page 8, by kind and truth (section 10)
//   wire                 what the app's embedder (Recall.embedder: the OpenAI client through IEmbeddingGenerator) sends
//                        to /v1/embeddings, and that it reads both a float array and base64 back (section 11). The
//                        server is a stub; whether LM Studio accepts the request is GPU step 0.
// Build first (dotnet build RPGGen.slnx), then:
//   dotnet fsi spikes/phase6/recall_offline.fsx sizes <evals/runs/...-long-chron>
//   dotnet fsi spikes/phase6/recall_offline.fsx misses <evals/runs/...-quiz-chron> <...-quiz-chron-full>
//   dotnet fsi spikes/phase6/recall_offline.fsx wire
#load "../refs.fsx"

open System
open System.IO
open System.Net
open System.Net.Http
open System.Text
open System.Threading
open System.Threading.Tasks
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let arguments = fsi.CommandLineArgs |> Array.toList |> List.tail

let sizes (run: string) =
    let saved =
        File.ReadAllLines(Path.Combine(run, "pages.jsonl"))
        |> Array.filter (fun line -> line.Trim() <> "")
        |> Array.choose (fun line -> Json.deserialize<Runner.SavedPage> line |> Result.toOption)
        |> Array.toList

    for (scenario, seed), lines in saved |> List.groupBy (fun line -> line.Scenario, line.Seed) do
        let pages = lines |> List.map _.Page |> List.sortBy _.Number
        let world = Evolve.ofPages pages
        let slice = Prompts.stateSlice world pages
        let story = Prompts.storySoFar pages |> String.concat "\n"
        let factCharacters = world.Facts |> Seq.sumBy (fun pair -> pair.Key.Length + pair.Value.Length + 5)
        let entries = pages |> List.choose _.Chronicle |> List.length

        let chronicled =
            Prompts.latestChronicle pages
            |> Option.map (fun (page, _) -> page.Number)
            |> Option.defaultValue -1

        printfn
            "%s s%d: %d pages; slice %d characters; story so far %d; facts %d (%d characters); lore %d; chronicle entries %d (latest on page %d); candidates %d; mean beat %.0f, mean summary %.0f characters"
            scenario
            seed
            pages.Length
            slice.Length
            story.Length
            world.Facts.Count
            factCharacters
            world.Lore.Length
            entries
            chronicled
            (Recall.candidates slice world pages).Length
            (pages |> List.averageBy (fun page -> float page.Beat.Length))
            (pages |> List.averageBy (fun page -> float page.Summary.Length))

let misses (runs: string list) =
    for run in runs do
        let asked =
            File.ReadAllLines(Path.Combine(run, "quiz.jsonl"))
            |> Array.choose (fun line -> Json.deserialize<Quiz.Asked> line |> Result.toOption)
            |> Array.toList

        let wrong (one: Quiz.Asked) = one.Score |> Option.exists (fun score -> score <= 0.5)
        let late = asked |> List.filter (fun one -> one.Checkpoint >= 8)

        printfn
            "%s: %d questions, %d from page 8, %d of them wrong"
            (Path.GetFileName run)
            asked.Length
            late.Length
            (late |> List.filter wrong |> List.length)

        for (kind, truthIsNo), some in late |> List.groupBy (fun one -> one.Kind, one.Truth = "NO") |> List.sortBy fst do
            let label = if truthIsNo then kind + " (NO)" else kind
            printfn "  %s: %d asked, %d wrong" label some.Length (some |> List.filter wrong |> List.length)

        for (scenario, seed, question), some in
            late |> List.filter wrong |> List.groupBy (fun one -> one.Scenario, one.Seed, one.Question) do
            printfn "  wrong: %s s%d %s at %A" scenario seed question (some |> List.map _.Checkpoint)

/// A stand-in for LM Studio that prints each request and answers with `reply`.
type Stub(reply: string) =
    inherit HttpMessageHandler()

    override _.SendAsync(request, ct) =
        task {
            let! body =
                match request.Content with
                | null -> Task.FromResult ""
                | content -> content.ReadAsStringAsync ct

            printfn "  request: %s %O" request.Method.Method request.RequestUri
            printfn "  body:    %s" body

            return
                new HttpResponseMessage(HttpStatusCode.OK, Content = new StringContent(reply, Encoding.UTF8, "application/json"))
        }

let wire () =
    let first = [| 0.5f; 0.25f; -1.0f |]
    let second = [| 0.125f; 0.75f; 2.0f |]

    let reply (write: float32 array -> string) =
        $"""{{"object":"list","data":[{{"object":"embedding","embedding":{write first},"index":0}},{{"object":"embedding","embedding":{write second},"index":1}}],"model":"{Recall.model}","usage":{{"prompt_tokens":3,"total_tokens":3}}}}"""

    let asFloats (vector: float32 array) =
        "[" + String.Join(",", vector |> Array.map (fun value -> value.ToString Globalization.CultureInfo.InvariantCulture)) + "]"

    let asBase64 (vector: float32 array) = "\"" + Recall.encode vector + "\""

    for name, write in [ "a float array", asFloats; "base64", asBase64 ] do
        printfn "the server answers with %s:" name
        use http = new HttpClient(new Stub(reply write))
        let embedder = Recall.embedder http Llm.defaults Recall.model

        let texts =
            [ Recall.queryPrefix + "We ask the ferryman about the bell"
              Recall.documentPrefix + "Old Tam spoke of a drowned bell." ]

        match (Recall.embed embedder texts CancellationToken.None).Result with
        | Ok vectors -> printfn "  read:    %A (as sent: %b)" vectors (vectors = [ first; second ])
        | Error error -> printfn "  FAILED:  %s" error

match arguments with
| "sizes" :: run :: _ -> sizes run
| "misses" :: runs when not runs.IsEmpty -> misses runs
| [ "wire" ] -> wire ()
| _ -> eprintfn "usage: recall_offline.fsx sizes <run> | misses <quiz run>... | wire"
