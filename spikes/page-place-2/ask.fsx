/// Where does the page leave the party? The app's own gate and question (PagePlace, PagePlaceStep) on saved pages.
/// Needs the code of commit d4d18655d (PagePlace, PagePlaceStep): the question is parked and its code is not in the app.
///   dotnet fsi spikes/page-place-2/ask.fsx list <evening folders root | runs folder> <out.tsv, holds the lines: keep it in .run>   no model
///   dotnet fsi spikes/page-place-2/ask.fsx run <root> <keys.tsv: run story page> <out.jsonl>   NEEDS THE GPU: only through .run/gpu.sh
#load "../story-bugs/saved.fsx"
#load "../log-behind/drawn.fsx"
open System
open System.IO
open System.Threading
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let args = fsi.CommandLineArgs |> Array.tail
let clean (text: string) = text.Replace('\t', ' ').Replace('\r', ' ').Replace('\n', ' ')

type Item = { Key: string; Pages: Page list; After: World }

/// The page as the plot step first sees it: nothing is behind it yet.
let asFirst (page: Page) = { page with Arced = None; Plotted = None; Asides = None; Counter = None }

let itemsOf run story (pages: Page list) (wanted: string -> bool) =
    [ for index in 1 .. pages.Length - 1 do
          let key = $"{run}\t{story}\t{pages[index].Number}"
          if wanted key then
              let upTo = List.take index pages @ [ asFirst pages[index] ]
              { Key = key; Pages = upTo; After = Evolve.ofPages upTo } ]

/// "whole": the 20 stories of log-behind-2.md. Else evenings played on the server (each a folder with stories/), or saved runs.
let items (root: string) wanted =
    if root = "whole" then
        Drawn.whole |> Seq.indexed |> Seq.collect (fun (index, (_, pages)) -> itemsOf $"S{index + 1:D2}" "1" pages wanted)
    elif root.TrimEnd([| (char 47); (char 92) |]).EndsWith "evening-stories" then
        [ for evening in Directory.GetDirectories root |> Array.sort do
              let stories = Path.Combine(evening, "stories")
              for folder in (if Directory.Exists stories then Directory.GetDirectories stories else [||]) do
                  let name = Path.GetFileName evening
                  match Store.load (Store.StoriesRoot stories) (Path.GetFileName folder) with
                  | Ok story -> yield! itemsOf name "1" story.Pages wanted
                  | Error why -> eprintfn "%s: %s" name why ] |> Seq.ofList
    else
        Saved.stories root
        |> Seq.filter (fun (run, _) -> [ "heldout"; "n0"; "going-blind"; "sheet-2" ] |> List.forall (run.Contains >> not))
        |> Seq.collect (fun (run, story) ->
            let whole = story.Pages |> List.indexed |> List.takeWhile (fun (index, page) -> index = page.Number) |> List.map snd
            itemsOf run $"{story.Scenario}/{story.Seed}" whole wanted)

let nameOf world = function
    | PagePlace.At place -> Id.location place
    | other -> string other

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
        let moved = match sure with Some(PagePlace.At place) -> not (PagePlace.moves item.Pages place).IsEmpty | _ -> false
        File.AppendAllText(args[3], Json.serialize {| key = item.Key; log = Id.location item.After.PartyLocation; sure = sure |> Option.map (nameOf item.After); moved = moved; odds = named; seconds = watch.Elapsed.TotalSeconds |} + "\n")
    printfn "done %A, %d items in %.0f s" mode all.Length clock.Elapsed.TotalSeconds
