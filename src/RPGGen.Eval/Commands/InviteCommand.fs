/// The `invite` command (#224, InviteSet): whether play reads a typed ask to join as one, through its own Interpreter,
/// reader and question; or, with `--pages`, the full pages, to be read by hand.
module RPGGen.Eval.InviteCommand

open System.IO
open System.Text.Json
open System.Threading
open FSharp.Control
open RPGGen.Core
open RPGGen.Engine

let private labelled name = Path.Combine(Context.repoRoot, "evals", "labelled", name + ".json")

let private start (kind: string) (label: string) =
    let folder = Path.Combine(RunsRoot.folder Context.repoRoot, RunsRoot.runId label)
    Directory.CreateDirectory folder |> ignore
    printfn "%s: %s" kind folder
    folder

let private report (folder: string) (summary: obj) =
    let text = JsonSerializer.Serialize(summary, Runner.reportOptions)
    File.WriteAllText(Path.Combine(folder, "summary.json"), text)
    printfn "%s\nwritten: %s" text folder

let run (set: string) (repeats: int) (label: string) =
    task {
        let items = InviteSet.load (labelled set)
        use http = Cassette.httpClient Cassette.Live
        let engine = Shared.create http Llm.defaults
        let! mode = ModelGuard.detect "before the run"
        let folder = start $"invite {set}, {items.Length} lines x {repeats}" label
        let pages = [ InviteSet.quay.Value ]
        let world = Evolve.ofPages pages

        let! answers =
            [ for repeat in 1..repeats do
                  for item in items -> repeat, item ]
            |> TaskSeq.ofList
            |> TaskSeq.mapAsync (fun (repeat, item) ->
                task {
                    do! ModelGuard.ensure (ModelGuard.live mode) $"before {item.Id}"
                    let ct = CancellationToken.None

                    let! interpreted, _, _ =
                        Interpret.interpret engine world (Interpret.view world pages) item.Input ct

                    let actions =
                        match interpreted with
                        | Ok(actions, _) -> actions
                        | Error error -> failwith $"{item.Id}: {error}"

                    let! outcome = JoinStep.ofWords engine world pages (Shared.PlayerTurn.first item.Input) actions ct
                    let read = InviteSet.readOf item outcome.Asking

                    Jsonl.append
                        (Path.Combine(folder, "outcomes.jsonl"))
                        {| Item = item
                           Repeat = repeat
                           Read = read
                           Actions = actions
                           Reading = outcome.Asked.Reading
                           Odds = outcome.Invited
                           Seconds =
                            outcome.Calls |> List.filter (fun call -> call.Agent = "joincheck") |> List.sumBy _.Seconds |}

                    return item, read
                })
            |> TaskSeq.toListAsync

        let summary = InviteSet.summarise answers

        report
            folder
            {| Set = set
               Repeats = repeats
               Settings = ModelGuard.recorded mode
               Asks = Stats.format summary.Asks
               FalseAsks = Stats.format summary.FalseAsks
               Doubted = Stats.format summary.Doubted
               Unread = summary.Unread
               Wrong = summary.Wrong |}

        return 0
    }

/// The full pages. `reading.md` is for the person who reads them: it does not say what came of the ask.
let pages (set: string option) (label: string) =
    task {
        let turns =
            match set with
            | Some set ->
                InviteSet.load (labelled set)
                |> List.filter (fun item -> item.Label <> InviteSet.Other)
                |> List.map InviteSet.ofItem
            | None -> RecruitSet.load (labelled "recruit-people") |> InviteSet.ofPeople 24 |> List.map fst

        use http = Cassette.httpClient Cassette.Live
        let engine = Shared.create http Llm.defaults
        let! mode = ModelGuard.detect "before the run"
        let folder = start $"{turns.Length} pages" label

        let! played =
            turns
            |> TaskSeq.ofList
            |> TaskSeq.mapAsync (fun turn ->
                task {
                    do! ModelGuard.ensure (ModelGuard.live mode) $"before {turn.Id}"

                    let! result, _ =
                        Runner.withRetry (fun () ->
                            Pipeline.turn engine turn.Header [ turn.Before ] turn.Input ignore CancellationToken.None)

                    match result with
                    | Error error ->
                        printfn "%s: %s" turn.Id error
                        return None
                    | Ok page ->
                        Jsonl.append (Path.Combine(folder, "outcomes.jsonl")) {| Id = turn.Id; Page = page |}

                        File.AppendAllText(
                            Path.Combine(folder, "reading.md"),
                            $"## {turn.Id}: {turn.Name}\n\nThe player: {turn.Input}\n\n{page.Narration}\n\n(Summary: {page.Summary})\n\n"
                        )

                        return Some page
                })
            |> TaskSeq.toListAsync

        let done' = played |> List.choose id
        let count name = done' |> List.sumBy (fun page -> page.Timings[name])

        report
            folder
            {| Settings = ModelGuard.recorded mode
               Pages = done'.Length
               Failed = turns.Length - done'.Length
               Joined = count "joinyes"
               Refused = count "joinno"
               Outside = count "joinoutside"
               JoinSeconds = done' |> List.map (fun page -> page.Timings["joincheck"]) |> List.sort |}

        return (if done'.Length = turns.Length then 0 else 1)
    }
