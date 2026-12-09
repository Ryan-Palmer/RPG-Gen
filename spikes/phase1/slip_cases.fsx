// Spike (9 Dec, issue #4): bludgeoning Damage the Resolver asked for in saved pre-Fall dev story runs (never heldout),
// as cases for the slip side question (docs/PROGRESS.md, try 2 gate). Before the Fall op existed, slips and real
// falls both came as Damage, so these runs hold both kinds. Each case: the run, scenario, seed, page, the player's
// input, the beat, the hurt character and the Damage reason (shown for labelling only; the question never sees it).
// Writes one JSON object per line, for labelling by hand (add "Label": "SLIP", "KEEP" or "UNCLEAR").
// Build first (dotnet build RPGGen.slnx), then:
//   dotnet fsi spikes/phase1/slip_cases.fsx <out.jsonl> <run folder> [<run folder> ...]
#load "../refs.fsx"

open System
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
      Input: string
      Beat: string
      Name: string
      Reason: string
      Amount: int }

/// "old-tam" -> "Old Tam" (ids are slugs of display names).
let displayName (id: string) =
    id.Split('-') |> Array.map (fun word -> string (Char.ToUpper word[0]) + word.Substring 1) |> String.concat " "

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
            | Damaged(who, amount, Bludgeoning, reason, _) ->
                Some
                    { Run = Path.GetFileName run
                      Scenario = saved.Scenario
                      Seed = saved.Seed
                      Page = saved.Page.Number
                      Input = saved.Page.Input
                      Beat = saved.Page.Beat
                      Name = displayName (Id.character who)
                      Reason = reason
                      Amount = amount }
            | _ -> None))
    |> Seq.toList

let cases = runs |> List.collect casesOf

File.WriteAllLines(output, cases |> List.map (fun case -> JsonSerializer.Serialize case))
printfn $"{cases.Length} bludgeoning Damage events from {runs.Length} runs -> {output}"
