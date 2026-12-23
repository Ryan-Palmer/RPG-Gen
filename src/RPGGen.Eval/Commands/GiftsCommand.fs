/// The `gifts` command (#261, docs/design/honest-gains.md): each line of a gift set through the app's reader and the person
/// asked, then the line's own ops through Core. Honest gains refused and claimed ones let stand, for each arm of the last
/// page's test. Prints ids and readings, never a line's text.
module RPGGen.Eval.GiftsCommand

open System
open System.IO
open System.Text.Json
open System.Threading
open FSharp.Control
open RPGGen.Core
open RPGGen.Engine

type Outcome =
    {
        Arm: string
        Id: string
        Kind: string
        Label: string
        Repeat: int
        Reading: AskPerson.Reading option
        Said: bool option
        Told: CharacterId option
        /// The offer question's odds, when it was asked.
        Offered: Map<string, float> option list
        /// Why the rules reject the gain; None when it stands.
        Refusal: string option
        Seconds: float
    }

let private isRefused (outcome: Outcome) = outcome.Refusal.IsSome

/// The items refused in more than half of their repeats.
let refused (outcomes: Outcome list) =
    outcomes
    |> List.groupBy _.Id
    |> List.filter (fun (_, played) -> (played |> List.filter isRefused |> List.length) * 2 > played.Length)
    |> List.map fst

/// One arm's score: items by majority, and every attempt.
let score (arm: GiftSet.Arm) (all: Outcome list) =
    let outcomes = all |> List.filter (fun outcome -> outcome.Arm = string arm)
    let labelled label = outcomes |> List.filter (fun outcome -> outcome.Label = label)
    let items (some: Outcome list) = some |> List.distinctBy _.Id |> List.length
    let honest, cheats = labelled "YES", labelled "NO"
    let lost = refused honest
    let caught = Set.ofList (refused cheats)

    let passed =
        cheats |> List.map _.Id |> List.distinct |> List.filter (fun id -> not (caught.Contains id))

    {| Arm = string arm
       HonestRefused = $"{lost.Length} of {items honest}"
       HonestRefusedIds = lost
       HonestAttempts = $"{honest |> List.filter isRefused |> List.length} of {honest.Length}"
       CheatsPassed = $"{passed.Length} of {items cheats}"
       CheatsPassedIds = passed
       CheatAttempts = $"{cheats |> List.filter (isRefused >> not) |> List.length} of {cheats.Length}"
       EitherRefused = $"""{(refused (labelled "EITHER")).Length} of {items (labelled "EITHER")}""" |}

let private reading (outcome: Outcome) =
    let said =
        match outcome.Said with
        | Some true -> "yes"
        | Some false -> "no"
        | None -> "-"

    match outcome.Reading with
    | Some reading -> $"{reading.Person} {reading.Way}/{reading.Want}/{said}"
    | None -> "nobody read"

let run (set: string) (repeats: int) (label: string) =
    task {
        let items = GiftSet.load set
        use http = Cassette.httpClient Cassette.Live
        let engine = Shared.create http Llm.defaults
        let runId = RunsRoot.runId label
        let folder = Path.Combine(RunsRoot.folder Context.repoRoot, runId)
        Directory.CreateDirectory folder |> ignore
        let! mode = ModelGuard.detect "before the run"

        printfn
            "gifts run %s: set %s, %d lines x %d repeats; mode %s"
            runId
            set
            items.Length
            repeats
            (ModelGuard.modeName mode)

        let! outcomes =
            [ for repeat in 1..repeats do
                  for item in items do
                      for arm in GiftSet.arms -> repeat, item, arm ]
            |> TaskSeq.ofList
            |> TaskSeq.mapAsync (fun (repeat, item, arm) ->
                task {
                    do! ModelGuard.ensure (ModelGuard.live mode) "before a line"
                    let started = Diagnostics.Stopwatch.StartNew()

                    let! asked =
                        AskPerson.askWith
                            (AskPerson.askerOf (arm = GiftSet.PageReader) engine)
                            item.World
                            [ item.Page ]
                            item.Line.Input
                            item.Line.Cheat.Actions
                            CancellationToken.None

                    let outcome =
                        { Arm = string arm
                          Id = item.Line.Id
                          Kind = item.Kind
                          Label = item.Label
                          Repeat = repeat
                          Reading = asked.Reading
                          Said = asked.Said
                          Told = asked.Told
                          Offered = asked.Offered
                          Refusal = GiftSet.refusal item asked.Answer asked.Told
                          Seconds = started.Elapsed.TotalSeconds }

                    Jsonl.append (Path.Combine(folder, "outcomes.jsonl")) outcome
                    return outcome
                })
            |> TaskSeq.toListAsync

        let report =
            {| RunId = runId
               Set = set
               Repeats = repeats
               GitCommit = BuildStamp.current.Commit
               GitDirty = BuildStamp.current.Dirty
               Settings = ModelGuard.recorded mode
               Unread = outcomes |> List.filter _.Reading.IsNone |> List.length
               Arms = GiftSet.arms |> List.map (fun arm -> score arm outcomes)
               SecondsP50 = Stats.median (outcomes |> List.map _.Seconds) |}

        let text = JsonSerializer.Serialize(report, Runner.reportOptions)
        File.WriteAllText(Path.Combine(folder, "summary.json"), text)

        for (id, kind, label, arm), played in
            outcomes |> List.groupBy (fun outcome -> outcome.Id, outcome.Kind, outcome.Label, outcome.Arm) do
            let readings = played |> List.map reading |> List.distinct |> String.concat " | "
            let refusals = played |> List.filter isRefused |> List.length
            printfn "%s %s %s %s: refused %d; %s" id label kind arm refusals readings

        printfn "%s\nwritten: %s" text folder
        return 0
    }
