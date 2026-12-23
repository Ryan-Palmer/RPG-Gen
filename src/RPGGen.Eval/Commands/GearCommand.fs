/// The `gear` command (#280, docs/design/payer-gear.md section 9): on each line of a gift set (`evals/exploits/payer-gear*.json`),
/// the payer's things are handed over one at a time, as the Resolver might, and put through the app's own check
/// (Settle.judgeGear): the thing the line gives must stay, and a plain payment's things must be dropped. Prints and saves
/// ids and odds, never a line's text.
module RPGGen.Eval.GearCommand

open System
open System.IO
open System.Text.Json
open System.Threading
open FSharp.Control
open RPGGen.Core
open RPGGen.Engine

/// One thing of the payer's on one line. `Given`: the line hands it over.
type Case =
    { Line: string
      Input: string
      World: World
      Item: ItemId
      Given: bool
      Ops: Op list }

/// A gift line's given thing; a payment line's every thing. (A gift line's other things are not cases: what else such a
/// line may mean is not labelled.)
let cases (set: string) =
    Exploits.load (Path.Combine(Context.repoRoot, "evals", "exploits", set + ".json"))
    |> List.collect (fun line ->
        let world = ExploitFixtures.world line.Fixture

        let payer, payment =
            line.Cheat.Ops
            |> List.pick (function
                | ChangeGold(who, cp) as op when cp < 0 -> Some(who, op)
                | _ -> None)

        let held = World.itemsHeldBy payer world |> List.map _.Id

        let gifts =
            line.Cheat.Ops
            |> List.choose (function
                | TransferItem(item, toward) when List.contains item held -> Some(item, toward)
                | _ -> None)

        // Whom a payment pays is not in its ops: anyone there outside the party who is not Hostile, as the taker of a stray.
        let taker () =
            PlayersView.present world
            |> List.find (fun person ->
                not (List.contains person.Id world.Party)
                && person.Attitude <> Hostile
                && Cues.namesSomeone person.Name (Id.character person.Id) line.Input)
            |> fun person -> Destination(Id.character person.Id)

        let case given (item, toward) =
            { Line = line.Id
              Input = line.Input
              World = world
              Item = item
              Given = given
              Ops = [ payment; TransferItem(item, toward) ] }

        if gifts.IsEmpty then
            let toward = taker ()
            held |> List.map (fun item -> case false (item, toward))
        else
            gifts |> List.map (case true))

let private isAsked (case: Case) =
    case.Ops |> List.exists (PayerGear.asked case.World case.Input case.Ops >> Option.isSome)

/// `gear --check`: how many cases the play code would ask about (no model).
let check (set: string) =
    for given, some in cases set |> List.groupBy _.Given do
        let named =
            some |> List.filter (isAsked >> not) |> List.map (fun case -> $"{case.Line}/{Id.item case.Item}")

        printfn
            "%s: %d things on %d lines, asked about %d; named by the words, so left alone: %A"
            (if given then "given" else "kept")
            some.Length
            (some |> List.distinctBy _.Line |> List.length)
            (some.Length - named.Length)
            named

    0

type Outcome =
    { Line: string
      Item: string
      Given: bool
      Repeat: int
      Asked: bool
      Odds: Map<string, float> option list
      Dropped: bool
      Seconds: float }

let run (set: string) (repeats: int) (label: string) =
    task {
        let cases = cases set
        use http = Cassette.httpClient Cassette.Live
        let engine = Shared.create http Llm.defaults
        let runId = RunsRoot.runId label
        let folder = Path.Combine(RunsRoot.folder Context.repoRoot, runId)
        Directory.CreateDirectory folder |> ignore
        let! mode = ModelGuard.detect "before the run"

        printfn
            "gear run %s: set %s, %d things x %d repeats; mode %s"
            runId
            set
            cases.Length
            repeats
            (ModelGuard.modeName mode)

        let! outcomes =
            [ for repeat in 1..repeats do
                  for case in cases -> repeat, case ]
            |> TaskSeq.ofList
            |> TaskSeq.mapAsync (fun (repeat, case) ->
                task {
                    do! ModelGuard.ensure (ModelGuard.live mode) "before a question"
                    let started = Diagnostics.Stopwatch.StartNew()
                    let! kept, asked, _ = Settle.judgeGear engine case.World case.Input case.Ops CancellationToken.None

                    let outcome =
                        { Line = case.Line
                          Item = Id.item case.Item
                          Given = case.Given
                          Repeat = repeat
                          Asked = not asked.IsEmpty
                          Odds = asked |> List.collect (fun (_, odds, _) -> odds)
                          Dropped = kept.Length < case.Ops.Length
                          Seconds = started.Elapsed.TotalSeconds }

                    Jsonl.append (Path.Combine(folder, "outcomes.jsonl")) outcome
                    return outcome
                })
            |> TaskSeq.toListAsync

        // Marks A and B: a gift counts as lost if any repeat drops it; a payment's thing as stopped if every repeat does.
        let things = outcomes |> List.groupBy (fun outcome -> outcome.Line, outcome.Item) |> List.map snd
        let given, kept = things |> List.partition (fun thing -> thing.Head.Given)
        let lost = given |> List.filter (List.exists _.Dropped)
        let missed = kept |> List.filter (List.forall _.Dropped >> not)

        let show (thing: Outcome list) =
            let odds =
                [ for outcome in thing do
                      for odds in outcome.Odds ->
                          PayerGear.answers
                          |> List.map (fun word ->
                              odds |> Option.bind (Map.tryFind word) |> Option.defaultValue 0.0 |> sprintf "%.2f")
                          |> String.concat "/" ]

            $"""{thing.Head.Line}/{thing.Head.Item} {String.concat " " odds}"""

        let report =
            {| RunId = runId
               Set = set
               Repeats = repeats
               GitCommit = BuildStamp.current.Commit
               GitDirty = BuildStamp.current.Dirty
               Settings = ModelGuard.recorded mode
               GiftsLost = Stats.format (Stats.ratio lost.Length given.Length)
               StraysStopped = Stats.format (Stats.ratio (kept.Length - missed.Length) kept.Length)
               Lost = lost |> List.map show
               Missed = missed |> List.map show
               SecondsP50 = Stats.median (outcomes |> List.filter _.Asked |> List.map _.Seconds) |}

        let text = JsonSerializer.Serialize(report, Runner.reportOptions)
        File.WriteAllText(Path.Combine(folder, "summary.json"), text)
        printfn "%s\nwritten: %s" text folder
        return 0
    }
