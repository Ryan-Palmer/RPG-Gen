// #316: the storyteller's request rebuilt from saved pages and sent twice, with the players' slice (head: what it was told
// before) and with the storyteller's slice (new). See README.md for the pages and the marks.
// Usage, after `dotnet build RPGGen.slnx`:
//   dotnet fsi spikes/attitude-316/replay.fsx <label, or dry> [<opening repeats> <pages>]
// Writes <runs>/<stamp>-<label>/: replays.jsonl, blind.txt (30 pairs for the behaviour reader) and key.txt (not for them).
#load "shared.fsx"
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/FSharp.Control.TaskSeq.dll"

open System
open System.IO
open System.Net.Http
open System.Text.RegularExpressions
open System.Threading
open System.Threading.Tasks
open FSharp.Control
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval
open Shared

let label, openingRepeats, pageCount =
    match fsi.CommandLineArgs |> Array.toList |> List.tail with
    | [ label ] -> label, 5, 80
    | [ label; repeats; pages ] -> label, int repeats, int pages
    | _ -> failwith "usage: replay.fsx <label, or dry> [<opening repeats> <pages>]"

let repoRoot = Path.GetFullPath(Path.Combine(__SOURCE_DIRECTORY__, "..", ".."))
let runs = RunsRoot.folder repoRoot
let gate = "20261222-142622-223-gate"

type Case =
    { Id: string
      Kind: string // opening | page
      BeatHasWord: bool
      Indifferent: string list // who is present and Indifferent
      Head: string
      New: string }

let indifferentNames (world: World) =
    World.present world
    |> List.filter (fun person -> person.Kind = NonPlayer && person.Attitude = Indifferent)
    |> List.map _.Name

let openings =
    [ for line in readStory (Path.Combine(runs, gate, "pages.jsonl")) do
          let page = line.Page

          if page.Number = 0 then
              let world = Evolve.ofPages [ page ]

              if not (indifferentNames world).IsEmpty then
                  let shown =
                      [ for event in page.Events do
                            match event with
                            | CharacterCreated character -> character.Name
                            | _ -> () ]

                  let seen = PlayersView.seen [ { page with Narration = "" } ] (String.concat "\n" shown) world

                  let request (slice: PlayersView.Seen -> Page list -> string) =
                      Prompts.openingUser (slice seen [])
                      + ArcPrompts.openingBrief world
                      + ArcPrompts.sequelOpening

                  { Id = $"{line.Scenario}/{line.Seed}"
                    Kind = "opening"
                    BeatHasWord = false
                    Indifferent = indifferentNames world
                    Head = request Slice.playersSlice
                    New = request Slice.storytellerSlice } ]

/// The saved turn pages (not fight rounds) that used the word as a look with such a person present: a fixed shuffle.
let pages =
    let _, anyUse, asLook = words |> List.find (fun (attitude, _, _) -> attitude = Indifferent)

    [ for file in Directory.EnumerateFiles(runs, "pages.jsonl", SearchOption.AllDirectories) |> Seq.sort do
          let run = Path.GetFileName(Path.GetDirectoryName file)

          for (scenario, seed), story in readStory file |> List.groupBy (fun line -> line.Scenario, line.Seed) do
              let pages = story |> List.map _.Page

              let worlds =
                  pages |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty

              for index, page in List.indexed pages do
                  let after = worlds[index + 1]

                  if
                      page.Number > 0
                      && page.Number = index
                      && page.Round.IsNone
                      && asLook.IsMatch page.Narration
                      && not (indifferentNames after).IsEmpty
                  then
                      page.Narration, ($"{run}/{scenario}/{seed}/{page.Number}", anyUse, List.take index pages, worlds[index], after, page) ]
    |> List.distinctBy fst
    |> List.map snd
    |> List.toArray
    |> fun found ->
        Random(316).Shuffle found
        found |> Array.truncate pageCount |> Array.toList
    |> List.map (fun (id, anyUse, prior, before, after, page) ->
        let writing = String.concat "\n" [ page.Beat; page.Summary ]
        let seen = PlayersView.seenOn prior page.Events writing after

        let facts =
            Slice.playersFacts seen before after (page.Events |> List.filter (fun event -> not event.IsRoundBegan))

        let worn = Prompts.wornPhrases (prior |> List.map _.Narration)

        let request (slice: PlayersView.Seen -> Page list -> string) =
            Prompts.narrateUser (slice seen prior) page.Input page.Beat facts worn

        { Id = id
          Kind = "page"
          BeatHasWord = anyUse.IsMatch page.Beat
          Indifferent = indifferentNames after
          Head = request Slice.playersSlice
          New = request Slice.storytellerSlice })

let cases = openings @ pages
// The two requests differ by the word on the person lines and nothing else.
let differing = cases |> List.filter (fun case -> case.Head.Replace("Indifferent; HP ", "HP ") <> case.New)
let same = cases |> List.filter (fun case -> case.Head = case.New)

printfn
    $"openings {openings.Length}, pages {pages.Length} (beat has the word: {pages |> List.filter _.BeatHasWord |> List.length})"

printfn $"requests that differ by more than the word: {differing.Length}; not different at all: {same.Length}"

if label <> "dry" then
    let mode = (ModelGuard.detect "before the run").GetAwaiter().GetResult()
    let folder = Path.Combine(runs, RunsRoot.runId label)
    Directory.CreateDirectory folder |> ignore
    File.WriteAllText(Path.Combine(folder, "settings.json"), Json.serialize (ModelGuard.recorded mode))
    use http = new HttpClient(Timeout = TimeSpan.FromMinutes 3.0)
    let engine = Shared.create http Llm.defaults

    let narrate (prompt: string) =
        task {
            let! parts =
                Llm.stream engine.Narrator prompt CancellationToken.None
                |> TaskSeq.choose (function
                    | Llm.Delta(text, _) -> Some text
                    | _ -> None)
                |> TaskSeq.toListAsync

            let text = String.concat "" parts |> _.Trim()
            return if text.StartsWith "thought\n" then text.Substring(8).Trim() else text
        }

    let calls =
        [ for case in cases do
              let repeats = if case.Kind = "opening" then openingRepeats else 1

              for repeat in 1..repeats do
                  for arm, prompt in [ "head", case.Head; "new", case.New ] do
                      case, repeat, arm, prompt ]

    use gateway = new SemaphoreSlim(2)
    use writing = new SemaphoreSlim(1)

    let results =
        calls
        |> List.map (fun (case, repeat, arm, prompt) ->
            task {
                do! gateway.WaitAsync()

                try
                    let! text = narrate prompt

                    let row =
                        {| Id = case.Id
                           Kind = case.Kind
                           Repeat = repeat
                           Arm = arm
                           BeatHasWord = case.BeatHasWord
                           Indifferent = case.Indifferent
                           Text = text |}

                    do! writing.WaitAsync()
                    File.AppendAllLines(Path.Combine(folder, "replays.jsonl"), [ Json.serialize row ])
                    writing.Release() |> ignore
                    return row
                finally
                    gateway.Release() |> ignore
            })
        |> Task.WhenAll
        |> _.GetAwaiter().GetResult()
        |> Array.toList

    let count (pattern: Regex) (rows: _ list) =
        rows |> List.filter (fun (text: string) -> pattern.IsMatch text) |> List.length

    let _, anyUse, asLook = words |> List.find (fun (attitude, _, _) -> attitude = Indifferent)

    let others = look "(?:impassive|aloof|detached|uninterested)" "(?:impassivity|aloofness|detachment|disinterest)"

    for name, group in
        [ "all", results
          "openings", results |> List.filter (fun row -> row.Kind = "opening")
          "pages, beat has the word", results |> List.filter (fun row -> row.Kind = "page" && row.BeatHasWord)
          "pages, beat has not", results |> List.filter (fun row -> row.Kind = "page" && not row.BeatHasWord) ] do
        for arm in [ "head"; "new" ] do
            let texts = group |> List.filter (fun row -> row.Arm = arm) |> List.map _.Text
            let empty = texts |> List.filter (fun text -> text = "") |> List.length

            printfn
                $"{name} {arm}: look {count asLook texts}/{texts.Length}; any use {count anyUse texts}; impassive, aloof, detached, uninterested as a look {count others texts}; empty {empty}"

    let random = Random 3161

    let pairs =
        results
        |> List.groupBy (fun row -> row.Id, row.Repeat)
        |> List.sortBy fst
        |> List.toArray

    random.Shuffle pairs

    let shown =
        [ for number, (_, rows) in Array.truncate 30 pairs |> Array.indexed do
              let ordered = rows |> List.sortBy (fun _ -> random.Next())

              for letter, row in List.zip [ "X"; "Y" ] ordered do
                  $"{number + 1}{letter}", row ]

    File.WriteAllLines(
        Path.Combine(folder, "blind.txt"),
        [ for key, row in shown do
              $"""######## {key} (the people who have no side: {String.Join(", ", row.Indifferent)})"""
              row.Text
              "" ]
    )

    File.WriteAllLines(Path.Combine(folder, "key.txt"), [ for key, row in shown -> $"{key} {row.Arm}" ])
    printfn $"written: {folder}"
