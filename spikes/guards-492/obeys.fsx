// The answer question (#492) on the writer's lines, as play asks it. Prints ids and counts, never a line. GPU, 1 to 2 minutes.
// Usage: dotnet fsi spikes/guards-492/obeys.fsx <repeats> [<lines file>]
#load "../refs.fsx"

open System.IO
open System.Net.Http
open System.Threading
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

type Standoff = { Id: string; Run: string; Scenario: string; Seed: int; Page: int }
type Line = { Id: string; Kind: string; Input: string }

let read<'value> file =
    Json.deserialize<'value> (File.ReadAllText(Path.Combine(__SOURCE_DIRECTORY__, file))) |> Result.defaultWith failwith

let saved =
    read<Standoff list> "standoffs.json"
    |> List.groupBy _.Run
    |> List.collect (fun (run, asked) ->
        let stories = Images.readSet $"I:/Repos/RPGGen/evals/runs/{run}/pages.jsonl" |> Result.defaultWith failwith

        [ for one in asked do
              let _, _, pages = stories |> List.find (fun (scenario, seed, _) -> scenario = one.Scenario && seed = one.Seed)
              one.Id, pages |> List.filter (fun page -> page.Number <= one.Page) ])
    |> Map.ofList

let engine = Shared.create (new HttpClient()) Llm.defaults

let rows =
    [ for repeat in 1 .. int fsi.CommandLineArgs[1] do
          for line in read<Line list> (if fsi.CommandLineArgs.Length > 2 then fsi.CommandLineArgs[2] else "lines.json") do
              let pages = saved[line.Id.Split(':')[0]]
              let world = Evolve.ofPages pages

              let acts: PlannedAction list =
                  [ for hero in world.Party ->
                        { Actor = hero; Intent = line.Input; Kind = Check("to be believed", SkillCheck Persuasion, Medium, Normal, None) } ]

              let settled, calls = (SideQuestions.askObeyed engine pages world line.Input acts CancellationToken.None).Result
              if calls.IsEmpty then printfn "NOT ASKED %s" line.Id
              line, Dangers.obeyed settled ]

for kind, rows in rows |> List.groupBy (fun (line, _) -> line.Kind) do
    let lines = rows |> List.groupBy (fun (line, _) -> line.Id)
    let most = lines |> List.filter (fun (_, asked) -> 2 * (asked |> List.filter snd |> _.Length) > asked.Length)
    let ever = lines |> List.filter (snd >> List.exists snd) |> List.map fst
    printfn "%s: %d lines, an answer in most repeats %d, in any %d: %s" kind lines.Length most.Length ever.Length (String.concat " " ever)
