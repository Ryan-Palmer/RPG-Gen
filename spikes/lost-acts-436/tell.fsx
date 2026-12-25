// Runs only with the acts note's code (commit 3f26ab5f): the note was taken out on 25 Dec. unseen.json is unread.
// #436: every line of a set is played once up to the beat by the code play uses, then the page is told from that beat with the
// acts note and without it, so the two arms differ by nothing else. The pages it plays on from are in the ignored runs folder.
//   dotnet fsi spikes/lost-acts-436/tell.fsx check <set.json>                     (the start pages load; which lines get the note)
//   dotnet fsi spikes/lost-acts-436/tell.fsx play <set.json> <part>/<parts> <repeats> <label> [<another wording's file>]
//   dotnet fsi spikes/lost-acts-436/tell.fsx sheets <out folder> <arm>,<arm> <run>[,<run>...]   (sheet-1.md ... for the readers; key.jsonl stays unread)
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/FSharp.Control.TaskSeq.dll"
#load "../refs.fsx"

open System
open System.IO
open System.Net.Http
open System.Text.Json
open System.Threading
open FSharp.Control
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

type Item =
    { Id: string
      /// acts, evening, trap, or one (one act in many words).
      Kind: string
      From: Runner.SavedStart
      Input: string }

type Told =
    { Id: string
      Kind: string
      Repeat: int
      Input: string
      Plan: string list
      Beat: string
      /// The arm's name and its page.
      Pages: Map<string, string>
      Seconds: Map<string, float> }

let orFail result =
    match result with
    | Ok value -> value
    | Error error -> failwith error

let repo = Path.GetFullPath(Path.Combine(__SOURCE_DIRECTORY__, "..", ".."))
let runs = RunsRoot.folder repo
let itemsOf (path: string) = File.ReadAllText path |> Json.deserialize<Item list> |> orFail

let startOf (item: Item) =
    let scenario: Runner.Scenario =
        { Name = item.From.Scenario
          Opening = ""
          Setup = []
          Player = Runner.Scripted []
          From = Some item.From }

    Runner.startPages repo scenario

let headerOf (item: Item) (repeat: int) : StoryHeader =
    { LogVersion = Store.currentLogVersion
      Id = $"{item.Id}-{repeat}"
      Title = ""
      Seed = Rng.scenarioSeed item.Id repeat
      Created = DateTimeOffset.UnixEpoch
      Parent = None
      Style = None
      Difficulty = None
      Follows = None }

/// The Narrator's request, as the turn sent it.
let narratorRequest (folder: string) =
    Directory.GetFiles(folder, "*.json")
    |> Array.toList
    |> List.choose (fun path ->
        let entry = File.ReadAllText path |> Json.deserialize<Cassette.Entry> |> orFail
        use request = JsonDocument.Parse entry.Request

        match request.RootElement.TryGetProperty "messages" with
        | true, messages ->
            let last = messages[messages.GetArrayLength() - 1].GetProperty("content")

            if last.ValueKind = JsonValueKind.String && last.GetString().Contains "WHAT HAPPENS (the beat):" then
                Some(last.GetString())
            else
                None
        | _ -> None)
    |> List.tryLast

let tell (engine: Shared.Engine) (request: string) =
    task {
        let! parts = Llm.stream engine.Narrator request CancellationToken.None |> TaskSeq.toListAsync

        return
            parts |> List.choose (function Llm.Delta(text, _) -> Some text | _ -> None) |> String.concat "" |> _.Trim(),
            parts |> List.tryPick (function Llm.Finished seconds -> Some seconds | _ -> None) |> Option.defaultValue 0.0
    }

let play (set: string) (part: int, parts: int) (repeats: int) (label: string) (other: string option) =
    task {
        let folder = Directory.CreateDirectory(Path.Combine(runs, RunsRoot.runId label)).FullName
        let! mode = ModelGuard.detect "before the run"
        use live = Cassette.httpClient Cassette.Live
        let teller = Shared.create live Llm.defaults
        let clock = Diagnostics.Stopwatch.StartNew()

        let work =
            [ for repeat in 1..repeats do
                  for index, item in List.indexed (itemsOf set) do
                      if index % parts = part - 1 then repeat, item ]

        for index, (repeat, item) in List.indexed work do
            let calls = Path.Combine(folder, "calls", $"{item.Id}-{repeat}")
            use http = Cassette.httpClient (Cassette.Record calls)
            let engine = { Shared.create http Llm.defaults with Notebook = false }
            let! page = Pipeline.turn engine (headerOf item repeat) (startOf item) item.Input ignore CancellationToken.None

            match page with
            | Error error -> printfn $"{item.Id} {repeat}: no page: {error}"
            | Ok page ->
                let note = Prompts.actsNote item.Input

                match narratorRequest calls with
                | None -> printfn $"{item.Id} {repeat}: no storyteller's request"
                | Some request ->
                    let hasNote = note <> "" && request.EndsWith note
                    let bare = if hasNote then request.Substring(0, request.Length - note.Length) else request

                    // Without a note both arms are the same request, told once: "both" stands for each of them.
                    let arms =
                        if not hasNote then
                            [ "both", request ]
                        else
                            [ "head", bare
                              "new", request
                              yield! other |> Option.map (fun file -> "other", bare + "\n\n" + (File.ReadAllText file).Trim()) |> Option.toList ]

                    let start = index % arms.Length

                    let! told =
                        List.skip start arms @ List.truncate start arms
                        |> TaskSeq.ofList
                        |> TaskSeq.mapAsync (fun (arm, request) ->
                            task {
                                let! text, seconds = tell teller request
                                return arm, text, seconds
                            })
                        |> TaskSeq.toListAsync

                    Jsonl.append
                        (Path.Combine(folder, "told.jsonl"))
                        { Id = item.Id
                          Kind = item.Kind
                          Repeat = repeat
                          Input = item.Input
                          Plan = page.Actions |> List.map (fun action -> $"{Id.character action.Actor}: {action.Intent}")
                          Beat = page.Beat
                          Pages = told |> List.map (fun (arm, text, _) -> arm, text) |> Map.ofList
                          Seconds = told |> List.map (fun (arm, _, seconds) -> arm, seconds) |> Map.ofList }

        printfn $"{clock.Elapsed.TotalMinutes:F1} minutes; {folder}"
        do! ModelGuard.ensure (ModelGuard.live mode) "after the run (its result is not valid)"
    }

let check (set: string) =
    for item in itemsOf set do
        let pages = startOf item
        let noted = if Prompts.actsNote item.Input = "" then "-" else "note"
        printfn $"{item.Id} {item.Kind} {item.From.Scenario} after page {(List.last pages).Number}: {noted}: {item.Input}"

/// A sheet holds every page of one line, so a reader lists its acts once. The arms are mixed and unnamed.
let sheets (out: string) (arms: string list) (from: string list) =
    Directory.CreateDirectory out |> ignore
    let random = Random 436

    let pages =
        [ for run in from do
              for told in Jsonl.read<Told> (Path.Combine(runs, run, "told.jsonl")) |> orFail do
                  for arm in (if told.Pages.ContainsKey "both" then [ "both" ] else arms) -> told, arm ]
        |> List.groupBy (fun (told, _) -> told.Id)
        |> List.randomShuffleWith random
        |> List.map (snd >> List.randomShuffleWith random)

    let numbered = pages |> List.concat |> List.indexed |> List.map (fun (index, page) -> index + 1, page)

    File.WriteAllLines(
        Path.Combine(out, "key.jsonl"),
        [ for number, (told, arm) in numbered ->
              Json.serialize {| Page = number; Id = told.Id; Kind = told.Kind; Repeat = told.Repeat; Arm = arm |} ]
    )

    for sheet, own in numbered |> List.groupBy (fun (_, (told, _)) -> told.Id) |> List.chunkBySize 12 |> List.indexed do
        File.WriteAllText(
            Path.Combine(out, $"sheet-{sheet + 1}.md"),
            String.concat
                "\n\n"
                [ for id, same in own do
                      $"# LINE {id}: {(fst (snd same.Head)).Input}"

                      for number, (told, arm) in same do
                          $"## PAGE {number}\n\nNOTES: {told.Beat}\n\nTEXT: {told.Pages[arm]}" ]
        )

    printfn $"{numbered.Length} pages of {pages.Length} lines"

match fsi.CommandLineArgs |> Array.toList |> List.tail with
| [ "check"; set ] -> check set
| "play" :: set :: part :: repeats :: label :: rest ->
    let parts = part.Split '/'
    (play set (int parts[0], int parts[1]) (int repeats) label (List.tryHead rest)).Wait()
| [ "sheets"; out; arms; from ] -> sheets out (List.ofArray (arms.Split ',')) (List.ofArray (from.Split ','))
| other -> failwith $"unknown: {other}"
