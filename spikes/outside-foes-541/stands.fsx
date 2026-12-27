// #541, way 1: does the beat have the foe where a hero is? Asked of the beat alone, 3 tries each. Marks: outside-foes.md.
//   dotnet fsi spikes/outside-foes-541/stands.fsx dry tune|blind
//   dotnet fsi spikes/outside-foes-541/stands.fsx play tune|blind <wording>     (through the GPU queue)
//   dotnet fsi spikes/outside-foes-541/stands.fsx score tune|blind <run folder>
#load "../story-bugs/saved.fsx"
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/FSharp.Control.TaskSeq.dll"

open System
open System.IO
open System.Net.Http
open System.Threading
open FSharp.Control
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let runs = "I:/Repos/RPGGen/evals/runs"
let tries = 3
let threshold = 0.8
let orFail result = result |> Result.defaultWith (fun error -> failwith $"{error}")

type Case = { Set: string; N: int; Run: string; Story: string; Page: int; Foe: string; Stands: string; Beat: string }
type Row = { Set: string; N: int; Try: int; Yes: float list; Sure: bool }

/// The tuning pages, or the 60 blind ones with the 35 of #541's own count left out.
let cases (name: string) =
    let file = if name = "tune" then "spikes/outside-foes-541/tune.tsv" else "spikes/next-door-541/marks.tsv"
    File.ReadAllLines file
    |> Array.toList
    |> List.tail
    |> List.map (fun line ->
        let cells = line.Split '\t'
        let stands, beat = if name = "tune" then cells[6], cells[7] elif cells[6] = cells[7] then cells[6], "" else "not settled", ""
        { Set = cells[0]; N = int cells[1]; Run = cells[2]; Story = cells[3]; Page = int cells[4]; Foe = cells[5]; Stands = stands; Beat = beat })
    |> List.filter (fun case -> case.Set = "tune" || case.Set = "marks" || case.Run.EndsWith "161437-hunt-bot" && case.Page = 6)

let turnsOf =
    let read (run: string) = StoryJudge.readStories $"{runs}/{run}" |> orFail |> List.collect (fun story -> Saved.turns (run, story) |> List.ofSeq)
    let cache = Collections.Concurrent.ConcurrentDictionary<string, Saved.Turn list>()
    fun run -> cache.GetOrAdd(run, read)

let yesNo question yes no (order: string list) =
    let meaning = Map [ "YES", yes; "NO", no ]
    let options = order |> List.map (fun word -> $"{word}: {meaning[word]}.") |> String.concat "\n"
    let words = order |> String.concat " or "
    $"{question}\n{options}\nAnswer with one word: {words}."

type Wording = { Rule: string; Ask: string -> string -> string -> string -> string list -> string }

let wordings =
    Map
        [ "1",
          { Rule =
              "You help run a D&D storybook game. You are told where a creature or person is when a scene ends. One who is only heard, only seen from afar, still on the way, hiding in another place, or gone is not where the heroes are, however dangerous they are."
            Ask =
              fun name look heroes beat order ->
                  $"Scene: {beat}\nCharacter: {name} ({look})\nHeroes: {heroes}\n"
                  + yesNo
                      $"As this scene ends, is {name} where a hero is?"
                      $"{name} is beside a hero, stands before one, or is near enough to strike one or be struck in a step or two"
                      $"{name} is in another place, only heard, only watching from afar, still on the way, or gone; or the scene does not show {name}"
                      order }
          // Wording 1 moved two who stand still and watch from some way off.
          "2",
          { Rule =
              "You help run a D&D storybook game. You are told where a creature or person is when a scene ends. One who stands or waits some way off, below, above or at the far end, is not where the heroes are, even when a hero sees them clearly and they watch the heroes. Nor is one who is only heard, still on the way, hiding in another place, or gone. How dangerous they are does not matter."
            Ask =
              fun name look heroes beat order ->
                  $"Scene: {beat}\nCharacter: {name} ({look})\nHeroes: {heroes}\n"
                  + yesNo
                      $"As this scene ends, is {name} within a few steps of a hero?"
                      $"{name} has come up to a hero, blocks their way, attacks them, or stands so near that a sword could reach in a step or two"
                      $"{name} is further off than that, even if seen or watching; or only heard, still on the way, or gone; or the scene does not show {name}"
                      order }
          // Wording 2 let hardly anybody come: 1 again, with one sentence about somebody who only stands and watches.
          "3",
          { Rule =
              "You help run a D&D storybook game. You are told where a creature or person is when a scene ends. One who is only heard, only seen from afar, still on the way, hiding in another place, or gone is not where the heroes are, however dangerous they are. Nor is one who only stands and watches from some way off."
            Ask =
              fun name look heroes beat order ->
                  $"Scene: {beat}\nCharacter: {name} ({look})\nHeroes: {heroes}\n"
                  + yesNo
                      $"As this scene ends, is {name} where a hero is?"
                      $"{name} is beside a hero, stands before one, or is near enough to strike one or be struck in a step or two"
                      $"{name} is in another place, only heard, only watching from some way off, still on the way, or gone; or the scene does not show {name}"
                      order } ]

let asked (wording: Wording) (case: Case) =
    let turn = turnsOf case.Run |> List.find (fun turn -> turn.Story = case.Story && turn.Page.Number = case.Page)
    let foe = turn.Page.Events |> List.pick (function CharacterCreated foe when foe.Name = case.Foe -> Some foe | _ -> None)
    let heroes = turn.After.Party |> List.map (fun who -> turn.After.Characters[who].Name) |> String.concat ", "
    wording.Ask foe.Name (foe.Description.TrimEnd '.') heroes turn.Page.Beat

let play name number =
    let wording = wordings[number]
    let out = Path.Combine(runs, DateTime.Now.ToString "yyyyMMdd-HHmmss" + $"-541-stands-{name}-{number}") |> Directory.CreateDirectory
    let mode = (ModelGuard.detect "before the run").Result
    use http = new HttpClient(Timeout = TimeSpan.FromMinutes 5.0)
    let engine = Shared.create http Llm.defaults
    let questions = cases name |> List.map (fun case -> case, asked wording case)
    let clock = Diagnostics.Stopwatch.StartNew()

    [ for number in 1 .. (if name = "tune" then 1 else tries) do for case, question in questions -> number, case, question ]
    |> TaskSeq.ofList
    |> TaskSeq.iterAsync (fun (number, case, question) ->
        task {
            let! odds = Shared.yesNoOdds engine "standscheck" wording.Rule question CancellationToken.None
            let row =
                { Set = case.Set; N = case.N; Try = number
                  Yes = odds |> List.map (Option.bind (Map.tryFind "YES") >> Option.defaultValue -1.0)
                  Sure = Odds.allAtLeast threshold [ "YES"; "NO" ] "YES" odds }
            File.AppendAllText(Path.Combine(out.FullName, "rows.jsonl"), Json.serialize row + "\n")
        })
    |> _.Wait()

    printfn $"{clock.Elapsed.TotalMinutes:F1} minutes; {out.FullName}"
    (ModelGuard.ensure (ModelGuard.live mode) "after the run (its result is not valid)").Wait()

let score name folder =
    let rows = File.ReadLines(Path.Combine(folder, "rows.jsonl")) |> Seq.map (Json.deserialize<Row> >> orFail) |> List.ofSeq
    let all = cases name
    let of' (case: Case) = rows |> List.filter (fun row -> row.Set = case.Set && row.N = case.N)
    let moved (case: Case) = let mine = of' case in 2 * (mine |> List.filter _.Sure |> List.length) > mine.Length

    for (set', stands, beat), group in all |> List.groupBy (fun case -> case.Set, case.Stands, case.Beat) |> List.sort do
        let inside = group |> List.filter moved
        printfn $"{set'} {stands} {beat}: {inside.Length} of {group.Length} moved {inside |> List.map _.N}"

    printfn $"not read: {rows |> List.filter (fun row -> row.Yes |> List.contains -1.0) |> List.length} of {rows.Length} tries"
    for case in all do
        let yes = of' case |> List.map (fun row -> row.Yes |> List.map (fun odds -> odds.ToString "F2") |> String.concat "/") |> String.concat "  "
        printfn $"""  {case.N} {case.Stands} {case.Beat} {(if moved case then "MOVED" else "-")} {yes}"""

match fsi.CommandLineArgs |> Array.toList |> List.tail with
| [ "dry"; name ] ->
    let questions = cases name |> List.map (asked wordings["1"])
    printfn $"{questions.Length} questions"
    if name = "tune" then printfn $"""{questions.Head [ "YES"; "NO" ]}"""
| [ "play"; name; number ] -> play name number
| [ "score"; name; folder ] -> score name folder
| _ -> printfn "dry | play | score"
