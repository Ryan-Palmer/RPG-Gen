/// Where does the page leave the party? The app's own gate and question (PagePlace, PagePlaceStep) on saved pages.
/// Needs the code of commit d9b12106c (PagePlace, PagePlaceStep): the question is parked and its code is not in the app.
///   dotnet fsi spikes/page-place-2/ask.fsx list <evening folders root | runs folder> <out.tsv, holds the lines: keep it in .run>   no model
///   dotnet fsi spikes/page-place-2/ask.fsx run <root> <keys.tsv: run story page> <out.jsonl>   NEEDS THE GPU: only through .run/gpu.sh
#load "items.fsx"
open System
open System.IO
open System.Threading
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval
open Items

let args = fsi.CommandLineArgs |> Array.tail

match args[0] with
| "list" ->
    let all = items args[1] (fun _ -> true) |> Seq.cache
    let asked =
        all |> Seq.choose (fun item ->
            match PagePlace.choices item.Pages with
            | [] -> None
            | listed ->
                let last = List.last item.Pages
                let before = Evolve.ofPages (List.take (item.Pages.Length - 1) item.Pages)
                Some(String.concat "\t" [ item.Key; Id.location before.PartyLocation; listed |> List.map (nameOf item.After) |> String.concat ","; clean last.Input; clean last.Narration ]))
        |> Array.ofSeq
    File.WriteAllLines(args[2], asked)
    printfn "%d pages, asked on %d" (Seq.length all) asked.Length
| _ ->
    let keys = File.ReadAllLines args[2] |> Array.map (fun line -> line.Split '\t' |> Array.truncate 3 |> String.concat "\t") |> Set.ofArray
    for count in 4 .. 7 do AnswerWords.check (PagePlace.letters count)
    let engine = Shared.create (Cassette.httpClient Cassette.Live) Llm.defaults
    let mode = (ModelGuard.detect "the page's place").Result
    let clock = Diagnostics.Stopwatch.StartNew()
    let all = items args[1] keys.Contains |> List.ofSeq
    printfn "%d of %d found" all.Length keys.Count
    for item in all do
        let watch = Diagnostics.Stopwatch.StartNew()
        let answers = (PagePlaceStep.ask (PagePlaceStep.asker engine) item.Pages CancellationToken.None).Result
        let named =
            [ for order, odds in answers ->
                  List.zip (PagePlace.letters order.Length) order
                  |> List.map (fun (letter, choice) -> nameOf item.After choice, odds |> Option.bind (Map.tryFind letter) |> Option.defaultValue 0.0)
                  |> Map.ofList ]
        let sure = PagePlace.answered answers
        let goal = PagePlace.asked item.Pages
        let step = sure.IsSome && goal.IsSome && sure = Option.map PagePlace.At goal
        let moved = match sure with Some(PagePlace.At place) -> not (PagePlace.moves item.Pages place).IsEmpty | _ -> false
        File.AppendAllText(args[3], Json.serialize {| key = item.Key; log = Id.location item.After.PartyLocation; sure = sure |> Option.map (nameOf item.After); moved = moved; goal = goal |> Option.map Id.location; step = step; odds = named; seconds = watch.Elapsed.TotalSeconds |} + "\n")
    printfn "done %A, %d items in %.0f s" mode all.Length clock.Elapsed.TotalSeconds
