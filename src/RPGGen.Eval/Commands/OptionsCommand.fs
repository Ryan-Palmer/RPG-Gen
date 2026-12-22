/// The `options` command (#298, OptionSet): the panel and today's suggested moves on each frozen page, every option then
/// played as a full turn. Prints ids and counts, never an option's words.
module RPGGen.Eval.OptionsCommand

open System.Diagnostics
open System.IO
open System.Text.Json
open System.Threading
open FSharp.Control
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval.OptionSet
open RPGGen.Server

let private items set = OptionSet.load (Path.Combine(Context.repoRoot, "evals", "labelled", set + ".json"))
let private stories folder = Store.StoriesRoot(Path.Combine(Context.repoRoot, "evals", folder))

let private known (story: Store.Story) = Suggest.known (StoryView.ofStory story)

/// `options --check`: what each page can offer (no model). Exit 1 when a page does not load or no hero can act. A hidden
/// name whose words the request holds is only told: it is often a common word (docs/design/options-panel.md).
let check (set: string, folder: string) =
    let bad =
        items set
        |> List.filter (fun item ->
            match storyAt (stories folder) item with
            | Error error ->
                printfn "%s" error
                true
            | Ok story ->
                let players = PlayersView.world story.Pages story.World
                let offer = OptionStep.offer players
                let known = known story
                let seen = PlayersView.seen story.Pages "" story.World
                let told = PlayersView.namesHidden seen (OptionPrompts.writeUser known offer.Named [])

                let kinds =
                    offer.Kinds |> List.map (fun (kind, about) -> $"{kind} {about.Length}") |> String.concat ", "

                printfn
                    "%s: heroes %d; %s%s"
                    (OptionSet.id item)
                    offer.Members.Length
                    kinds
                    (if told then "; a hidden name's word is in the request" else "")

                offer.Members.IsEmpty)

    printfn "%d pages, %d bad" (items set).Length bad.Length
    if bad.IsEmpty then 0 else 1

let private play engine (story: Store.Story) (words: string) =
    task {
        let clock = Stopwatch.StartNew()

        let! result, _ =
            Runner.withRetry (fun () ->
                Pipeline.turn engine story.Header story.Pages words ignore CancellationToken.None)

        return
            result
            |> Result.map (fun page ->
                { Refused = refused page
                  Narration = page.Narration
                  Seconds = clock.Elapsed.TotalSeconds })
    }

let private today engine (story: Store.Story) =
    task {
        let! moves = TableCalls.suggest engine (Suggest.prompt (StoryView.ofStory story)) CancellationToken.None

        return
            moves
            |> Result.map (fun moves -> [ "Bold", moves.Bold; "Careful", moves.Careful; "Strange", moves.Strange ], [])
    }

let private panel engine (story: Store.Story) =
    task {
        let! panel = OptionStep.panel engine story.Header story.Pages (known story) CancellationToken.None

        return
            panel
            |> Result.map (fun panel ->
                panel.Options |> List.map (fun option -> option.Move.Kind, option.Move.Words),
                panel.Tried
                |> List.choose (fun tried ->
                    tried.Problem |> Option.map (fun problem -> $"{tried.Move.Kind}: {tried.Move.Words}", problem)))
    }

/// `options [--set blind] [--write-only] [--arm today|panel] --label L`.
let run (set: string, folder: string) (writeOnly: bool) (arms: Arm list) (label: string) =
    task {
        use http = Cassette.httpClient Cassette.Live
        let engine = Shared.create http Llm.defaults
        let! mode = ModelGuard.detect "before the run"
        let runFolder = Path.Combine(RunsRoot.folder Context.repoRoot, RunsRoot.runId label)
        Directory.CreateDirectory runFolder |> ignore
        printfn "options %s, %d pages: %s" set (items set).Length runFolder

        let! outcomes =
            List.allPairs (items set) arms
            |> TaskSeq.ofList
            |> TaskSeq.mapAsync (fun (item, arm) ->
                task {
                    do! ModelGuard.ensure (ModelGuard.live mode) $"before {OptionSet.id item}"
                    let story = storyAt (stories folder) item |> Result.defaultWith failwith
                    let clock = Stopwatch.StartNew()
                    let! written = if arm = Today then today engine story else panel engine story
                    let seconds = clock.Elapsed.TotalSeconds
                    let options, dropped = Result.defaultValue ([], []) written

                    let! played =
                        options
                        |> TaskSeq.ofList
                        |> TaskSeq.mapAsync (fun (kind, words) ->
                            task {
                                let! played =
                                    if writeOnly then
                                        Tasks.Task.FromResult None
                                    else
                                        task {
                                            let! played = play engine story words
                                            return Some played
                                        }

                                return kind, words, played
                            })
                        |> TaskSeq.toListAsync

                    let failures =
                        [ match written with
                          | Error error -> error
                          | Ok _ -> ()
                          for kind, _, played in played do
                              match played with
                              | Some(Error error) -> $"{kind}: {error}"
                              | _ -> () ]

                    let outcome =
                        { Item = item
                          Arm = arm
                          Options =
                            played
                            |> List.map (fun (kind, words, played) ->
                                { Kind = kind
                                  Words = words
                                  Played = played |> Option.bind Result.toOption })
                          Dropped = dropped
                          Seconds = seconds
                          Error = if failures.IsEmpty then None else Some(String.concat "; " failures) }

                    Jsonl.append (Path.Combine(runFolder, "outcomes.jsonl")) outcome
                    printfn "  %s %A: %d options, %.1f s" (OptionSet.id item) arm options.Length seconds
                    return outcome
                })
            |> TaskSeq.toListAsync

        let summaryOf arm =
            let summary = outcomes |> List.filter (fun outcome -> outcome.Arm = arm) |> OptionSet.summarise

            {| Full = Stats.format summary.Full
               Refused = Stats.format summary.Refused
               Kinds = summary.Kinds |> List.map (fun (kind, count) -> $"{kind} {count}")
               Refusals = summary.Refusals
               SecondsP50 = summary.SecondsP50
               SecondsMax = summary.SecondsMax
               Errors = summary.Errors |}

        let text =
            JsonSerializer.Serialize(
                {| Set = set
                   Settings = ModelGuard.recorded mode
                   Arms =
                    arms
                    |> List.map (fun arm ->
                        {| Arm = string arm
                           Summary = summaryOf arm |}) |},
                Runner.reportOptions
            )

        File.WriteAllText(Path.Combine(runFolder, "summary.json"), text)
        printfn "%s\nwritten: %s" text runFolder
        return 0
    }
