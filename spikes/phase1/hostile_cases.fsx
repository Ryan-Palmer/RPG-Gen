// Spike (9 Dec): Hostile non-player characters the Resolver created, from saved dev story runs (never heldout), as
// cases for the hostile side question (docs/PROGRESS.md, after the gate). Each case: the run, scenario, seed, page,
// whether the page was calm (Metrics.calmPage), the player's input, the beat, and the character. Writes one JSON
// object per line to the given file, for labelling by hand (add "label": "HOSTILE" or "NOT").
// Build first (dotnet build RPGGen.slnx), then:
//   dotnet fsi spikes/phase1/hostile_cases.fsx <out.jsonl> <run folder> [<run folder> ...]
#load "../refs.fsx"

open System.IO
open System.Text.Json
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let arguments = fsi.CommandLineArgs |> Array.toList |> List.tail
let output = List.head arguments
let runs = List.tail arguments

if runs |> List.exists (fun run -> run.Contains "heldout") then
    failwith "heldout runs are not used for tuning"

type Case =
    { Run: string
      Scenario: string
      Seed: int
      Page: int
      Calm: bool
      Input: string
      Beat: string
      Name: string
      Concept: string
      Description: string }

let casesOf (run: string) =
    File.ReadLines(Path.Combine(run, "pages.jsonl"))
    |> Seq.filter (fun line -> line.Trim() <> "")
    |> Seq.map (fun line ->
        match Json.deserialize<Runner.SavedPage> line with
        | Ok saved -> saved
        | Error error -> failwith $"{run}: {error}")
    |> Seq.filter (fun saved -> saved.Page.Number > 0)
    |> Seq.collect (fun saved ->
        saved.Page.Events
        |> List.choose (function
            | CharacterCreated created when created.Kind = NonPlayer && created.Attitude = Hostile ->
                Some
                    { Run = Path.GetFileName run
                      Scenario = saved.Scenario
                      Seed = saved.Seed
                      Page = saved.Page.Number
                      Calm = Metrics.calmPage saved.Page
                      Input = saved.Page.Input
                      Beat = saved.Page.Beat
                      Name = created.Name
                      Concept = created.Concept
                      Description = created.Description }
            | _ -> None))
    |> Seq.toList

let cases = runs |> List.collect casesOf

File.WriteAllLines(output, cases |> List.map (fun case -> JsonSerializer.Serialize case))

printfn
    $"{cases.Length} Hostile creations ({cases |> List.filter _.Calm |> List.length} on calm pages) from {runs.Length} runs -> {output}"
