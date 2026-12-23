// #316 round two: saved pages played again as whole turns (`Pipeline.turn`), so the Resolver's beat reaches the
// storyteller. The same script runs against head's build and against the new one: it uses nothing new.
// Usage, after `dotnet build RPGGen.slnx` in the tree the script is in:
//   dotnet fsi spikes/attitude-316/turns.fsx run head|new <cases.jsonl>
//   dotnet fsi spikes/attitude-316/turns.fsx report <head turns> <new turns> <round one head> <round one new> (no model)
// `report` writes into the new run: blind.txt (30 pairs for the behaviour reader) and key.txt (not for them).
#load "shared.fsx"

open System
open System.IO
open System.Net.Http
open System.Text.Json
open System.Text.RegularExpressions
open System.Threading
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval
open Shared

type Case =
    { Id: string
      Kind: string
      Indifferent: string list }

type Row =
    { Id: string
      Kind: string
      Arm: string
      Indifferent: string list
      Beat: string
      Text: string
      Requested: Op list
      Rejected: Rejection list
      Error: string option }

let repoRoot = Path.GetFullPath(Path.Combine(__SOURCE_DIRECTORY__, "..", ".."))
let runs = RunsRoot.folder repoRoot

let read<'T> (file: string) =
    File.ReadAllLines file
    |> Array.toList
    |> List.map (fun line -> JsonSerializer.Deserialize<'T>(line, Json.options))

let run (arm: string) (casesFile: string) =
    let cases = read<Case> casesFile |> List.filter (fun case -> case.Kind = "page")
    let mode = (ModelGuard.detect "before the run").GetAwaiter().GetResult()
    let folder = Path.Combine(runs, RunsRoot.runId $"316-turns-{arm}")
    Directory.CreateDirectory folder |> ignore
    File.WriteAllText(Path.Combine(folder, "settings.json"), Json.serialize (ModelGuard.recorded mode))
    use http = new HttpClient(Timeout = TimeSpan.FromMinutes 3.0)
    let engine = Shared.create http Llm.defaults

    for case in cases do
        (ModelGuard.ensure (ModelGuard.live mode) $"before {case.Id}").GetAwaiter().GetResult()

        let runName, scenario, seed, number =
            match case.Id.Split '/' with
            | [| runName; scenario; seed; number |] -> runName, scenario, int seed, int number
            | _ -> failwith $"an id of another shape: {case.Id}"

        let folderOfRun =
            Directory.EnumerateFiles(runs, "pages.jsonl", SearchOption.AllDirectories)
            |> Seq.map Path.GetDirectoryName
            |> Seq.sort
            |> Seq.find (fun found -> Path.GetFileName found = runName)

        let story =
            readStory (Path.Combine(folderOfRun, "pages.jsonl"))
            |> List.filter (fun line -> line.Scenario = scenario && line.Seed = seed)
            |> List.map _.Page

        let saved = story[number]

        let header: StoryHeader =
            { LogVersion = Store.currentLogVersion
              Id = "attitude-316"
              Title = "attitude 316"
              Seed = 316UL
              Created = DateTimeOffset.UnixEpoch
              Parent = None
              Style = None
              Difficulty = None
              Follows = None }

        let played =
            try
                (Pipeline.turn engine header (List.take number story) saved.Input ignore CancellationToken.None)
                    .GetAwaiter()
                    .GetResult()
            with error ->
                Error error.Message

        let row =
            { Id = case.Id
              Kind = "page"
              Arm = arm
              Indifferent = case.Indifferent
              Beat = ""
              Text = ""
              Requested = []
              Rejected = []
              Error = None }

        let row =
            match played with
            | Ok page ->
                { row with
                    Beat = page.Beat
                    Text = page.Narration
                    Requested = page.Requested
                    Rejected = page.Rejected }
            | Error error -> { row with Error = Some error }

        File.AppendAllLines(Path.Combine(folder, "turns.jsonl"), [ Json.serialize row ])

    printfn $"written: {folder}"

let report (headTurns: string) (newTurns: string) (headOpenings: string) (newOpenings: string) =
    let openings (folder: string) =
        File.ReadAllLines(Path.Combine(folder, "replays.jsonl"))
        |> Array.toList
        |> List.choose (fun line ->
            use document = JsonDocument.Parse line
            let root = document.RootElement
            let text (name: string) = string (root.GetProperty(name).GetString())

            if text "Kind" <> "opening" then
                None
            else
                Some
                    { Id = $"""{text "Id"}#{root.GetProperty("Repeat").GetInt32()}"""
                      Kind = "opening"
                      Arm = text "Arm"
                      Indifferent = [ for name in root.GetProperty("Indifferent").EnumerateArray() -> string (name.GetString()) ]
                      Beat = ""
                      Text = text "Text"
                      Requested = []
                      Rejected = []
                      Error = None })

    let turns (folder: string) = read<Row> (Path.Combine(folder, "turns.jsonl"))
    let results = openings headOpenings @ openings newOpenings @ turns headTurns @ turns newTurns
    let _, anyUse, asLook = words |> List.find (fun (attitude, _, _) -> attitude = Indifferent)

    let count (pattern: Regex) (texts: string list) =
        texts |> List.filter (fun text -> pattern.IsMatch text) |> List.length

    for arm in [ "head"; "new" ] do
        for kind in [ "opening"; "page" ] do
            let rows = results |> List.filter (fun row -> row.Arm = arm && row.Kind = kind)
            let texts = rows |> List.map _.Text
            let beats = rows |> List.map _.Beat
            let errors = rows |> List.filter _.Error.IsSome |> List.length

            printfn
                $"{kind}s {arm}: look {count asLook texts}/{texts.Length}; any use {count anyUse texts}; beats with the word {count anyUse beats}; errors {errors}"

        let rows = results |> List.filter (fun row -> row.Arm = arm)

        for attitude in [ Hostile; Indifferent; Friendly ] do
            let asked =
                rows
                |> List.sumBy (fun row ->
                    row.Requested
                    |> List.filter (function
                        | SetAttitude(_, value) -> value = attitude
                        | _ -> false)
                    |> List.length)

            printfn $"SetAttitude {attitude} asked, {arm}: {asked}"

        let already =
            rows
            |> List.sumBy (fun row ->
                row.Rejected
                |> List.filter (fun rejection -> (string rejection).Contains "is already Indifferent")
                |> List.length)

        printfn $"rejections 'is already Indifferent', {arm}: {already}"

    let random = Random 3162

    let pairs =
        results
        |> List.filter (fun row -> row.Error.IsNone)
        |> List.groupBy _.Id
        |> List.filter (fun (_, rows) -> rows.Length = 2)
        |> List.sortBy fst
        |> List.toArray

    random.Shuffle pairs

    let shown =
        [ for number, (_, rows) in Array.truncate 30 pairs |> Array.indexed do
              let ordered = rows |> List.sortBy (fun _ -> random.Next())

              for letter, row in List.zip [ "X"; "Y" ] ordered do
                  $"{number + 1}{letter}", row ]

    File.WriteAllLines(
        Path.Combine(newTurns, "blind.txt"),
        [ for key, row in shown do
              let names = String.concat ", " row.Indifferent
              $"######## {key} (the people who have no side: {names})"
              row.Text
              "" ]
    )

    File.WriteAllLines(Path.Combine(newTurns, "key.txt"), [ for key, row in shown -> $"{key} {row.Arm}" ])

match fsi.CommandLineArgs |> Array.toList |> List.tail with
| [ "run"; ("head" | "new" as arm); casesFile ] -> run arm casesFile
| [ "report"; headTurns; newTurns; headOpenings; newOpenings ] -> report headTurns newTurns headOpenings newOpenings
| _ -> failwith "usage: turns.fsx run head|new <cases.jsonl> | report <head> <new> <round one head> <round one new>"
