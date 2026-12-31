// Pages since 23 December on which every look failed and yet a clue was counted as found (#382): what gave it? No model.
// dotnet fsi spikes/read-travel/lost-clues.fsx <out.txt> [how many]
#load "../refs.fsx"
open System
open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let out = fsi.CommandLineArgs[1]
let most = if fsi.CommandLineArgs.Length > 2 then int fsi.CommandLineArgs[2] else 40

let found (world: World) =
    [ for secret in world.Notebook.Secrets do
          for clue in secret.Clues do
              if clue.FoundOn.IsSome then secret.Truth, clue.Text, clue.FoundOn.Value ]

let ofStory (name: string, pages: Page list) =
    let befores = Evolve.empty :: Pacing.worldsOf pages |> List.truncate pages.Length
    let afters = Pacing.worldsOf pages

    List.zip3 pages befores afters
    |> List.choose (fun (page, before, _) ->
        if page.Number > 0 && page.Round.IsNone && Denials.foundNothing before page.Rolls then
            let gained =
                page.Plotted
                |> Option.map (fun notebook -> found { before with Notebook = notebook } |> List.filter (fun (_, _, on) -> on = page.Number))
                |> Option.defaultValue []
            // The page before, for what the players had read already.
            let last = pages |> List.tryFindBack (fun one -> one.Number = page.Number - 1) |> Option.map _.Narration |> Option.defaultValue ""
            Some(name, (before, last), page, gained)
        else None)

let all =
    Directory.GetDirectories "I:/Repos/RPGGen/evals/runs"
    |> Array.filter (fun run -> not (run.Contains "blind") && String.CompareOrdinal(Path.GetFileName run, "20261224-13") >= 0 && File.Exists(Path.Combine(run, "pages.jsonl")))
    |> Array.Parallel.collect (fun run ->
        try
            File.ReadLines(Path.Combine(run, "pages.jsonl"))
            |> Seq.choose (Json.deserialize<Scorecard.SavedPage> >> Result.toOption)
            |> Seq.toList
            |> List.groupBy (fun saved -> saved.Scenario, saved.Seed)
            |> List.collect (fun ((scenario, seed), saved) ->
                let pages = saved |> List.map _.Page |> List.sortBy _.Number
                if pages.Head.Number = 0 then ofStory ($"{Path.GetFileName run}/{scenario}-{seed}", pages) else [])
            |> List.toArray
        with _ -> [||])
    |> Array.distinctBy (fun (_, _, page, _) -> page.Input, page.Narration)

let hits = all |> Array.filter (fun (_, _, _, gained) -> not gained.IsEmpty)
printfn "%d lost-look pages, %d with a clue found" all.Length hits.Length

for day, pages in all |> Array.groupBy (fun (name, _, _, _) -> name[..7]) |> Array.sortBy fst do
    let copied (page: Page, gained: (string * string * int) list) =
        gained |> List.exists (fun (_, clue, _) -> page.Events |> List.exists (fun event -> (string event).Replace("\n", " ").Contains(clue[.. min 30 (clue.Length - 1)])))
    let hits = pages |> Array.filter (fun (_, _, _, gained) -> not gained.IsEmpty)
    let earned =
        hits |> Array.filter (fun (_, _, page, _) ->
            page.Plotted |> Option.exists (_.Secrets >> List.exists (fun secret -> secret.EarnedOn = Some page.Number)))
    printfn "%s: %d lost-look pages, %d with a clue, %d of them copied into the log, %d earn a secret" day pages.Length hits.Length (hits |> Array.filter (fun (_, _, page, gained) -> copied (page, gained)) |> Array.length) earned.Length

let rng = Random 382
// From 27 December every run has #382 (in v2 since 24 December, 15:57).
let drawn = hits |> Array.filter (fun (name, _, _, _) -> name[..7] >= "20261227") |> Array.sortBy (fun (name, _, page, _) -> name, page.Number) |> Array.randomShuffleWith rng |> Array.truncate most

let text =
    drawn
    |> Array.mapi (fun index (name, (before, last), page, gained) ->
        let events = page.Events |> List.filter (fun event -> not (event.IsTimeAdvanced || event.IsDcSet)) |> List.map (fun event -> (string event).ReplaceLineEndings(" ")) |> List.map (fun line -> line[.. min 150 (line.Length - 1)])
        let clues = gained |> List.map (fun (_, clue, _) -> clue) |> String.concat " || "
        let rolls = (Slice.rolls before page.Rolls).ReplaceLineEndings " "
        let told = String.concat "; " events
        $"### {index + 1}. {name} p{page.Number}\nINPUT: {page.Input}\nROLLS: {rolls}\nCLUE: {clues}\nEVENTS: {told}\nBEFORE: {last.ReplaceLineEndings(string ' ')}\nPAGE: {page.Narration.ReplaceLineEndings(string ' ')}\n")
    |> String.concat "\n"

File.WriteAllText(out, text)
