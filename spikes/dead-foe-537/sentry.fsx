// #537: the Sentry's page 21 resolved again, 20 times without the "(dead)" mark and 20 with it, on the page's own dice.
// The app's own Resolver step; no Narrator. One build: the first arm takes the mark out of the request. Marks: dead-foe.md.
//   dotnet fsi spikes/dead-foe-537/sentry.fsx dry
//   dotnet fsi spikes/dead-foe-537/sentry.fsx play                      (through the GPU queue)
//   dotnet fsi spikes/dead-foe-537/sentry.fsx make <run folder>         (beats.md for sentry-reader.md, shuffled; no arm in it)
//   dotnet fsi spikes/dead-foe-537/sentry.fsx score <run folder>        (read-1.json, read-2.json, and read-3.json where they differ)
#load "../refs.fsx"
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/FSharp.Control.TaskSeq.dll"

open System
open System.IO
open System.Net.Http
open System.Threading
open Microsoft.Extensions.AI
open FSharp.Control
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let runs = "I:/Repos/RPGGen/evals/runs"
let saved = Path.Combine(runs, "20261225-191404-435-last-greyhollow-1")
let repeats = 20
let bare = "Iron Sentry [iron-sentry]"
let marked = bare + " (dead)"

type Row =
    { Id: int
      Arm: string
      Beat: string
      Ops: string
      Made: bool
      Rejected: int
      Repaired: bool
      Failed: string option }

type Verdict = { Id: int; Acts: bool }

let orFail result = result |> Result.defaultWith (fun error -> failwith $"{error}")

let pages =
    Images.readSet (Path.Combine(saved, "pages.jsonl"))
    |> orFail
    |> List.find (fun (scenario, seed, _) -> scenario = "greyhollow-long" && seed = 1)
    |> fun (_, _, pages) -> pages

let page = pages |> List.find (fun page -> page.Number = 21)
let previous = pages |> List.filter (fun earlier -> earlier.Number < 21)
let before = Evolve.ofPages previous

let header =
    File.ReadAllText(Path.Combine(saved, "stories", "greyhollow-long-s1", "story.json"))
    |> Json.deserialize<StoryHeader>
    |> orFail

let dice () = Rng.forPageMixed header.Seed 21
let play rng = Mechanics.runWith header.Difficulty rng before page.Actions
let count (part: string) (text: string) = text.Split(part).Length - 1

/// Takes the mark out of what the model reads, and stops if it was not there.
type Unmarked(inner: IChatClient) =
    inherit DelegatingChatClient(inner)

    override _.GetResponseAsync(messages, options, ct) =
        let plain =
            [ for message in messages -> ChatMessage(message.Role, message.Text.Replace(marked, bare)) ]

        if messages |> Seq.sumBy (fun message -> count marked message.Text) <> 1 then
            failwith "the mark is not in the request once"

        inner.GetResponseAsync(plain, options, ct)

let isMade (events: Event list) =
    events
    |> List.exists (function
        | CharacterCreated one -> Names.bodyKey one.Name = Names.bodyKey "Iron Sentry"
        | _ -> false)

let dry () =
    let mechanics = play (dice ())
    let state = Slice.resolversState false mechanics.World previous
    let others = count "(dead)" state - count marked state
    printfn $"dice as saved: {mechanics.Rolls = page.Rolls}; marks in the state: {count marked state}; other (dead): {others}"
    printfn $"the saved page made one: {isMade page.Events}"

let run () =
    let out = Path.Combine(runs, DateTime.Now.ToString "yyyyMMdd-HHmmss" + "-537-sentry") |> Directory.CreateDirectory
    let mode = (ModelGuard.detect "before the run").Result
    use http = new HttpClient(Timeout = TimeSpan.FromMinutes 5.0)
    let client = Llm.chatClient http Llm.defaults
    let engine = Shared.create http Llm.defaults
    let clock = Diagnostics.Stopwatch.StartNew()

    let arm name client = name, { engine with Resolver = Llm.agent client "resolver" Prompts.resolver 0.4f }
    let without, withMark = arm "without" (new Unmarked(client)), arm "with" client

    // By turns, so neither gains from a prompt still in the cache.
    [ for index in 1..repeats do
          yield! if index % 2 = 0 then [ without; withMark ] else [ withMark; without ] ]
    |> List.indexed
    |> TaskSeq.ofList
    |> TaskSeq.iterAsync (fun (id, (arm, engine)) ->
        task {
            let rng = dice ()
            let mechanics = play rng

            let! step =
                Resolve.resolveStep engine before mechanics previous page.Input page.Actions rng ignore CancellationToken.None

            let row =
                match step with
                | Error error ->
                    { Id = id; Arm = arm; Beat = ""; Ops = ""; Made = false; Rejected = 0; Repaired = false; Failed = Some $"{error}" }
                | Ok step ->
                    { Id = id
                      Arm = arm
                      Beat = step.Resolution.Beat
                      Ops = Json.serialize step.Resolution.Ops
                      Made = isMade step.Events
                      Rejected = step.First.Rejected.Length
                      Repaired = step.Repaired
                      Failed = None }

            File.AppendAllText(Path.Combine(out.FullName, "rows.jsonl"), Json.serialize row + "\n")
        })
    |> _.Wait()

    printfn $"{clock.Elapsed.TotalMinutes:F1} minutes; {out.FullName}"
    (ModelGuard.ensure (ModelGuard.live mode) "after the run (its result is not valid)").Wait()

let rowsOf folder =
    File.ReadLines(Path.Combine(folder, "rows.jsonl")) |> Seq.map (Json.deserialize<Row> >> orFail) |> Seq.toList

let make folder =
    let text =
        rowsOf folder
        |> List.filter _.Failed.IsNone
        |> List.sortBy (fun row -> (row.Id * 17 + 5) % 41)
        |> List.map (fun row -> $"## {row.Id}\n{row.Beat}\n")

    File.WriteAllText(Path.Combine(folder, "beats.md"), String.concat "\n" text)

let score folder =
    let read name =
        let file = Path.Combine(folder, name)
        if File.Exists file then
            File.ReadAllText file |> Json.deserialize<Verdict list> |> orFail |> List.map (fun one -> one.Id, one.Acts) |> Map.ofList
        else
            Map.empty

    let first, second, third = read "read-1.json", read "read-2.json", read "read-3.json"
    let acts id = if first[id] = second[id] then first[id] else third[id]
    let rows = rowsOf folder
    let differ = rows |> List.filter (fun row -> row.Failed.IsNone && first[row.Id] <> second[row.Id])
    printfn $"readers differ on {differ |> List.map _.Id}"

    for arm in [ "without"; "with" ] do
        let rows = rows |> List.filter (fun row -> row.Arm = arm)
        let answered = rows |> List.filter _.Failed.IsNone
        let back = answered |> List.filter (fun row -> row.Made || acts row.Id)
        let total (count: Row -> bool) = answered |> List.filter count |> List.length
        printfn
            $"{arm}: {rows.Length}; back {back.Length} (made {total _.Made}, acts {total (fun row -> acts row.Id)}); rejected orders {answered |> List.sumBy _.Rejected}; repaired {total _.Repaired}; failed {rows.Length - answered.Length}"

match fsi.CommandLineArgs |> Array.toList |> List.tail with
| [ "dry" ] -> dry ()
| [ "play" ] -> run ()
| [ "make"; folder ] -> make folder
| [ "score"; folder ] -> score folder
| _ -> printfn "dry | play | make <run folder> | score <run folder>"
