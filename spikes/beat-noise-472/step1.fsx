// Step 1 of #472: 60 unread saved turns resolved again, twice with today's beat line and twice with the short one.
// The app's own Resolver step, on the page's own dice; no Narrator. Marks: docs/design/beat-noise.md section 3.
//   dotnet fsi spikes/beat-noise-472/step1.fsx dry
//   dotnet fsi spikes/beat-noise-472/step1.fsx play <label>            (through the GPU queue, eval mode)
//   dotnet fsi spikes/beat-noise-472/step1.fsx make <run folder>       (readers/beats.md for reader-step1.md; the key stays unread)
//   dotnet fsi spikes/beat-noise-472/step1.fsx score <run folder>      (two files of answers, readers/step1-<name>.jsonl)
#load "../same-images-381/common.fsx"
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/FSharp.Control.TaskSeq.dll"

open System
open System.IO
open System.Net.Http
open System.Text.RegularExpressions
open System.Threading
open FSharp.Control
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval
open Common

let runs = "I:/Repos/RPGGen/evals/runs"

type Chosen = { Run: string; Scenario: string; Seed: int; Page: int }

type Row =
    { Story: string
      Number: int
      Input: string
      Acts: int
      Beat: string
      Ops: int
      Repaired: bool
      Rejected: int
      Seconds: float }

type Told = { Arm: string; Story: string; Number: int }
type Answer = { Id: int; End: string; Sign: bool; Told: bool; Matter: bool }

/// Head and new by turns, so neither gains from a prompt still in the cache.
let order = [ "head"; "new"; "head2"; "new2" ]

let beatLine = "Write the Beat first: two to four plain sentences saying what happens, including how people react."
let shortLine = "Write the Beat first: one or two plain sentences saying what happens, including how people react."

let promptOf (arm: string) =
    if arm.StartsWith "head" then
        Prompts.resolver
    elif Prompts.resolver.Contains beatLine then
        Prompts.resolver.Replace(beatLine, shortLine)
    else
        failwith "the beat line is not in the prompt"

let headerOf (source: Source) : uint64 * StoryDifficulty option =
    let file = Path.Combine(runs, source.Run, "stories", $"{source.Scenario}-s{source.Seed}", "story.json")

    if File.Exists file then
        let header = File.ReadAllText file |> Json.deserialize<StoryHeader> |> orFail
        header.Seed, header.Difficulty
    else
        Rng.scenarioSeed source.Scenario source.Seed, None

let turnOf (chosen: Chosen) =
    let story =
        StoryJudge.readStories (Path.Combine(runs, chosen.Run))
        |> orFail
        |> List.find (fun story -> story.Scenario = chosen.Scenario && story.Seed = chosen.Seed)

    let source =
        { Code = $"{chosen.Run}/{chosen.Scenario}-s{chosen.Seed}"
          Group = ""
          Run = chosen.Run
          Scenario = chosen.Scenario
          Seed = chosen.Seed
          Pages = story.Pages.Length }

    turnsOf source story.Pages |> List.find (fun turn -> turn.Number = chosen.Page)

let pages () =
    File.ReadAllText(Path.Combine(__SOURCE_DIRECTORY__, "tune-pages.json"))
    |> Json.deserialize<Chosen list>
    |> orFail
    |> List.map turnOf

let sentences (text: string) =
    Regex.Split(text.Trim(), @"(?<=[.!?]['""\u201d]?)\s+") |> List.ofArray

let play (label: string) =
    let turns = pages ()
    let out = Path.Combine(runs, DateTime.Now.ToString "yyyyMMdd-HHmmss" + "-" + label) |> Directory.CreateDirectory
    let mode = (ModelGuard.detect "before the run").Result
    use http = new HttpClient(Timeout = TimeSpan.FromMinutes 5.0)
    let client = Llm.chatClient http Llm.defaults
    let engine = Shared.create http Llm.defaults
    let clock = Diagnostics.Stopwatch.StartNew()

    [ for index, turn in List.indexed turns do
          let start = index % order.Length
          for arm in List.skip start order @ List.truncate start order -> arm, turn ]
    |> TaskSeq.ofList
    |> TaskSeq.iterAsync (fun (arm, turn) ->
        task {
            let seed, difficulty = headerOf turn.Source
            let rng = Rng.forPageMixed seed turn.Number
            let mechanics = Mechanics.runWith difficulty rng turn.Before turn.Page.Actions
            let telling = Diagnostics.Stopwatch.StartNew()

            let! step =
                Resolve.resolveWith
                    None
                    None
                    None
                    None
                    false
                    (Encounter.tierFor difficulty)
                    { engine with Resolver = Llm.agent client "resolver" (promptOf arm) 0.4f }
                    turn.Before
                    mechanics
                    turn.Previous
                    turn.Page.Input
                    turn.Page.Actions
                    rng
                    ignore
                    CancellationToken.None

            match step with
            | Error error -> printfn $"{arm} {turn.Source.Code} {turn.Number}: {error}"
            | Ok step ->
                let row =
                    { Story = turn.Source.Code
                      Number = turn.Number
                      Input = turn.Page.Input
                      Acts = turn.Page.Actions.Length
                      Beat = step.Resolution.Beat
                      Ops = step.FirstOps.Length
                      Repaired = step.Repaired
                      Rejected = step.First.Rejected.Length
                      Seconds = telling.Elapsed.TotalSeconds }

                File.AppendAllText(Path.Combine(out.FullName, arm + ".jsonl"), Json.serialize row + "\n")
        })
    |> _.Wait()

    printfn $"{clock.Elapsed.TotalMinutes:F1} minutes; {out.FullName}"
    (ModelGuard.ensure (ModelGuard.live mode) "after the run (its result is not valid)").Wait()

/// The pages that all four arms resolved.
let resolvedByAll (run: string) =
    let arms =
        order
        |> List.map (fun arm ->
            arm,
            Jsonl.read<Row> (Path.Combine(run, arm + ".jsonl"))
            |> orFail
            |> List.map (fun row -> (row.Story, row.Number), row)
            |> Map.ofList)
        |> Map.ofList

    arms, arms["head"].Keys |> Seq.filter (fun page -> arms.Values |> Seq.forall _.ContainsKey(page)) |> List.ofSeq

let make (run: string) =
    let arms, pages = resolvedByAll run
    let folder = (Directory.CreateDirectory(Path.Combine(run, "readers"))).FullName

    let items =
        [ for arm in order do
              for page in pages -> arm, arms[arm][page] ]
        |> List.randomShuffleWith (Random 4721)

    items
    |> List.mapi (fun index (_, row) -> $"[{index + 1}] PLAYER: {row.Input}\nBEAT: {row.Beat}")
    |> String.concat "\n\n"
    |> fun text -> File.WriteAllText(Path.Combine(folder, "beats.md"), text)

    let key = items |> List.map (fun (arm, row) -> { Arm = arm; Story = row.Story; Number = row.Number })
    File.WriteAllText(Path.Combine(run, "key.json"), Json.serialize key)
    printfn $"{pages.Length} pages, {items.Length} beats"

let score (run: string) =
    let arms, pages = resolvedByAll run
    let key = File.ReadAllText(Path.Combine(run, "key.json")) |> Json.deserialize<Told list> |> orFail
    let files = Directory.GetFiles(Path.Combine(run, "readers"), "step1-*.jsonl") |> List.ofArray |> List.sort

    if files.Length <> 2 then
        failwith $"{files.Length} readers' files, not 2"

    let answers =
        files
        |> List.map (fun file ->
            let own = Jsonl.read<Answer> file |> orFail

            if (own |> List.map _.Id) <> [ 1 .. key.Length ] then
                failwith $"{file}: not one answer for each item, in order"

            own)

    let empty (answer: Answer) = answer.End = "sign" || answer.End = "mood"
    let agree = List.zip answers[0] answers[1] |> List.filter (fun (one, two) -> one.End = two.End) |> List.length
    printfn $"readers: same kind on {agree} of {key.Length}"

    /// Of one arm, each page's value: 0, a half or 1, the mean of the two readers.
    let judged (test: Answer -> bool) =
        answers
        |> List.collect (List.zip key)
        |> List.groupBy (fun (told, _) -> told.Arm)
        |> List.map (fun (arm, own) ->
            arm,
            own
            |> List.groupBy (fun (told, _) -> told.Story, told.Number)
            |> List.map (fun (page, own) -> page, own |> List.averageBy (fun (_, answer) -> if test answer then 1.0 else 0.0))
            |> Map.ofList)
        |> Map.ofList

    let counted (value: Row -> float) = arms |> Map.map (fun _ rows -> rows |> Map.map (fun _ row -> value row))

    /// Head's mean less new's, and its standard error over the pages.
    let fall (scale: float) (values: Map<string, Map<string * int, float>>) =
        let mean (arm: string) = pages |> List.averageBy (fun page -> values[arm][page])
        let each = pages |> List.map (fun page -> (values["head"][page] + values["head2"][page] - values["new"][page] - values["new2"][page]) / 2.0)
        let middle = List.average each
        let error = sqrt ((each |> List.sumBy (fun value -> pown (value - middle) 2)) / float (each.Length - 1) / float each.Length)
        let shown = order |> List.map (fun arm -> $"{arm} {scale * mean arm:F1}") |> String.concat ", "
        shown, scale * middle, scale * error

    let tell (name: string) (scale: float) values =
        let shown, middle, error = fall scale values
        printfn $"  {name}: {shown}; falls by {middle:F2} (standard error {error:F2})"
        middle

    printfn $"{pages.Length} pages"
    printfn "The three that stop the work"
    let signs = judged (fun answer -> answer.End = "sign") |> tell "ends on a sign" 100.0
    let empties = judged empty |> tell "ends empty" 100.0
    let length = counted (fun row -> float (sentences row.Beat).Length)
    tell "sentences" 1.0 length |> ignore
    let mean = pages |> List.averageBy (fun page -> (length["new"][page] + length["new2"][page]) / 2.0)

    for name, passes in [ "signs fall by 5 points", signs >= 5.0; "empty endings fall by 10", empties >= 10.0; "at most 2.3 sentences", mean <= 2.3 ] do
        printfn "%s: %s" name (if passes then "PASSES" else "FAILS")

    printfn "Reported only"
    judged _.Sign |> tell "an unseen sign anywhere" 100.0 |> ignore
    judged _.Told |> tell "every act is told with its outcome" 100.0 |> ignore
    judged _.Matter |> tell "gives something to go on from" 100.0 |> ignore
    counted (fun row -> float (Text.words row.Beat).Length) |> tell "words" 1.0 |> ignore
    counted (fun row -> float row.Ops) |> tell "ops" 1.0 |> ignore
    counted (fun row -> if row.Repaired then 1.0 else 0.0) |> tell "repaired" 100.0 |> ignore
    counted _.Seconds |> tell "seconds" 1.0 |> ignore

    let several = pages |> List.filter (fun page -> (arms["head"][page]).Acts > 1)
    let told = judged _.Told

    for arm in order do
        let share = if several.IsEmpty then nan else 100.0 * (several |> List.averageBy (fun page -> (told[arm])[page]))
        let kinds = answers |> List.collect (List.zip key) |> List.filter (fun (own, _) -> own.Arm = arm) |> List.countBy (fun (_, answer) -> answer.End) |> List.sortByDescending snd
        let shown = kinds |> List.map (fun (kind, hits) -> $"{kind} {hits}") |> String.concat ", "
        printfn $"  {arm}: every act told on {share:F0}%% of the {several.Length} pages with several acts; both readers' kinds: {shown}"

match List.ofArray fsi.CommandLineArgs |> List.tail with
| [ "dry" ] ->
    let turns = pages ()
    printfn $"{turns.Length} pages; acts %A{turns |> List.countBy _.Page.Actions.Length}"
    printfn "%s" ((promptOf "new").Split "Op rules:" |> Array.head)
| [ "play"; label ] -> play label
| [ "make"; run ] -> make run
| [ "score"; run ] -> score run
| _ -> printfn "dry | play <label> | make <run> | score <run>"
