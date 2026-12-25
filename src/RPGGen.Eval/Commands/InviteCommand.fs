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
        let pages = [ InviteSet.sceneOf set ]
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

                    // Play asks this once the player has said they mean it.
                    let! food =
                        task {
                            if item.Food.IsSome && item.Label = InviteSet.Ask then
                                let! food = CompanionStep.askFood engine (Slice.name world item.Who) item.Input ct
                                return Some(CompanionCheck.isYes food.Odds, food.Odds)
                            else
                                return None
                        }

                    Jsonl.append
                        (Path.Combine(folder, "outcomes.jsonl"))
                        {| Item = item
                           Repeat = repeat
                           Read = read
                           Actions = actions
                           Reading = outcome.Asked.Reading
                           Odds = outcome.Invited
                           Food = food
                           Seconds =
                            outcome.Calls |> List.filter (fun call -> call.Agent = "joincheck") |> List.sumBy _.Seconds |}

                    return (item, read), food |> Option.map (fun (food, _) -> item, food)
                })
            |> TaskSeq.toListAsync

        let summary = InviteSet.summarise (List.map fst answers)
        let food, wrongFood = InviteSet.summariseFood (List.choose snd answers)

        report
            folder
            {| Set = set
               Repeats = repeats
               Settings = ModelGuard.recorded mode
               Asks = Stats.format summary.Asks
               FalseAsks = Stats.format summary.FalseAsks
               Doubted = Stats.format summary.Doubted
               Unread = summary.Unread
               Wrong = summary.Wrong
               Food = Stats.format food
               WrongFood = wrongFood |}

        return 0
    }

/// A page for each ask and claim of a set.
let pagesOf (set: string) =
    InviteSet.load (labelled set)
    |> List.filter (fun item -> item.Label <> InviteSet.Other)
    |> List.map InviteSet.ofItem

/// Pages of real people asked by the command.
let peoplesPages () = RecruitSet.load (labelled "recruit-people") |> InviteSet.ofPeople 24 |> List.map fst

/// The full pages. `reading.md` is for the person who reads them: it does not say what came of the ask. So it has no ids and
/// no summaries, which tell it, and its pages are in the order of their first words. `reading-key.txt` has the ids.
let pages (turns: InviteSet.Turn list) (label: string) =
    task {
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
                        return Some(turn, page)
                })
            |> TaskSeq.toListAsync

        let read = played |> List.choose id |> List.sortBy (fun (_, page) -> page.Narration)

        let write (file: string) (line: int -> InviteSet.Turn * Page -> string) =
            File.WriteAllText(
                Path.Combine(folder, file),
                read |> List.mapi (fun index -> line (index + 1)) |> String.concat ""
            )

        write "reading.md" (fun number (turn, page) ->
            $"## Page {number}: {turn.Name}\n\nThe player: {turn.Input}\n\n{page.Narration}\n\n")

        write "reading-key.txt" (fun number (turn, _) -> $"{number} {turn.Id}\n")

        let done' = read |> List.map snd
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
