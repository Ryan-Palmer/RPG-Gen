// #335 offline (no model): can an act end on the page that tells its arrival's event? Replays each story of the whole-
// story run through the real arc step with a model that answers YES to every question.
// Usage, after `dotnet build RPGGen.slnx`: dotnet fsi spikes/arrival-335/telling.fsx <arm's .jsonl>
#load "../refs.fsx"
open System.IO
open System.Text.Json
open System.Threading
open System.Threading.Tasks
open RPGGen.Core
open RPGGen.Engine

type Row = { Start: int; Turn: int; Page: Page option }

let calls: ArcStep.Calls =
    let none = Task.FromResult(Error "not asked for here")

    { Ask = fun _ _ _ -> Task.FromResult true
      Writer =
        { Places = fun _ _ -> Task.FromResult(Error "no")
          Spine = fun _ _ -> Task.FromResult(Error "no")
          Detail = fun _ _ _ -> Task.FromResult(Error "no")
          Routes = fun _ _ _ _ -> Task.FromResult(Error "no")
          Revise = fun _ _ _ -> Task.FromResult(Error "no")
          Hooks = None
          Odds = fun _ _ _ _ -> Task.FromResult []
          Noted = ignore } }

let step (pages: Page list) =
    let events, _ = (ArcStep.before calls pages CancellationToken.None).GetAwaiter().GetResult()
    events

let ends (events: Event list) =
    events |> List.exists (fun event -> event.IsActEnded)

let rows =
    File.ReadAllLines fsi.CommandLineArgs[1]
    |> Array.toList
    |> List.map (fun line -> JsonSerializer.Deserialize<Row>(line, Json.options))

for start, rows in rows |> List.groupBy _.Start do
    let pages = rows |> List.choose _.Page |> List.sortBy _.Number

    let opened =
        pages
        |> List.tryFind (fun page -> defaultArg page.Arced [] |> List.exists (fun event -> event.IsBeatOpened))

    match opened with
    | None -> printfn "story %d: the turning point never opened" start
    | Some opened ->
        // The saved run's own endings are taken out from the telling page on, and each step's result is recorded.
        let upTo number =
            pages
            |> List.filter (fun page -> page.Number <= number)
            |> List.map (fun page ->
                if page.Number > opened.Number then
                    { page with Arced = None }
                else
                    page)

        let telling = upTo (opened.Number + 1)
        let first = step telling

        let replied =
            List.truncate (telling.Length - 1) telling
            @ [ { (List.last telling) with
                    Arced = Some first } ]
            @ (upTo (opened.Number + 2) |> List.skip telling.Length)

        printfn
            "story %d: opened on page %d; ends on the telling page %d: %b; on the next: %b"
            start
            opened.Number
            (opened.Number + 1)
            (ends first)
            (ends (step replied))
