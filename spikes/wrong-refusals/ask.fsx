// The lack question (#456) asked of a set, as play asks it. Marks: docs/design/wrong-refusals.md. A blind set is run once.
//   dotnet fsi spikes/wrong-refusals/ask.fsx check <set.jsonl>             no model: counts, and which lines code never asks about
//   dotnet fsi spikes/wrong-refusals/ask.fsx ask <set.jsonl> <out.jsonl>   Gemma, through gpu.sh
#load "../refs.fsx"

open System
open System.IO
open System.Net.Http
open System.Threading
open RPGGen.Core
open RPGGen.Engine

type Line =
    { Id: string; Kind: string; Why: string; Hero: string; Carries: string list; Input: string; Intent: string; Thing: string }

let lines =
    File.ReadAllLines fsi.CommandLineArgs[2]
    |> Array.filter ((<>) "")
    |> Array.map (Json.deserialize<Line> >> Result.defaultWith (fun error -> failwith $"{error}"))
    |> List.ofArray

let anybody = (Evolve.fold Evolve.empty (Setup.opening Samples.compass |> Result.defaultWith (failwithf "%A"))).Characters.Values |> Seq.head
let asked (line: Line) = Objects.asksLack { anybody with Name = line.Hero } line.Thing $"{line.Hero} has no {Objects.bare line.Thing}"

for (kind, why), group in lines |> List.groupBy (fun line -> line.Kind, line.Why) do
    let unasked = group |> List.filter (asked >> not) |> List.map _.Id |> String.concat " "
    let missing = group |> List.filter (fun line -> not (line.Input.Contains(line.Thing, StringComparison.OrdinalIgnoreCase))) |> List.map _.Id |> String.concat " "
    printfn $"{kind} {why}: {group.Length}; refused with no question: {unasked}; thing not in the line: {missing}"

if fsi.CommandLineArgs[1] = "ask" then
    let engine = Shared.create (new HttpClient(Timeout = TimeSpan.FromMinutes 5.0)) Llm.defaults
    let answers =
        [ for line in lines do
              let odds =
                  if asked line then
                      (SideQuestions.askLack engine line.Hero line.Carries line.Intent line.Thing line.Input CancellationToken.None).Result |> List.map fst
                  else
                      []
              let freed = Objects.notLacking odds
              File.AppendAllText(fsi.CommandLineArgs[3], Json.serialize {| Id = line.Id; Kind = line.Kind; Why = line.Why; Odds = odds; Freed = freed |} + "\n")
              line, freed ]
    for (kind, why), group in answers |> List.groupBy (fun (line, _) -> line.Kind, line.Why) do
        let freed = group |> List.filter snd |> List.map (fun (line, _) -> line.Id)
        printfn $"""{kind} {why}: played {freed.Length} of {group.Length}: {String.concat " " freed}"""
