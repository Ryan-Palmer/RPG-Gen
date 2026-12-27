// The readers' sheets for docs/design/event-place.md (#469): fit.md (events and their places, P1) and whole.md (whole
// plans, P2), each with a key that the readers do not get. No model.
// Usage: dotnet fsi spikes/event-place-469/sheets.fsx <run folder>
open System
open System.IO
open System.Security.Cryptography
open System.Text
open System.Text.Json

let private folder = (fsi.CommandLineArgs |> Array.skip 1)[0]

let private said (node: JsonElement) (name: string) =
    match node.TryGetProperty name with
    | true, value -> value.GetString() |> Option.ofObj |> Option.defaultValue ""
    | _ -> ""

let private items (node: JsonElement) (name: string) = [ for item in node.GetProperty(name).EnumerateArray() -> item ]

let private lines (file: string) =
    [ for line in File.ReadAllLines(Path.Combine(folder, file)) -> JsonDocument.Parse(line).RootElement ]

/// A fixed order that nobody chose.
let private drawn (key: string) =
    Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes key))

let private today = lines "T.jsonl"
let private field = lines "F.jsonl"
let private asked = lines "Q.jsonl"

let private head (plan: JsonElement) =
    [ yield $"""START: {said plan "Start"}. {said plan "StartText"}"""
      yield ""
      yield $"""AS THE BOOK OPENS: {said plan "Situation"}"""
      yield ""
      yield $"""THE STORY: {said plan "Throughline"}"""
      yield ""
      yield "CAST:"
      for entry in items plan "Cast" do
          yield $"""- {said entry "Name"}: {said entry "Role"}""" ]

/// (arm, plan, event, place) of every event that has a place.
let private pairs (arm: string) (plans: JsonElement list) =
    [ for plan in plans do
          for index, event in List.indexed (items plan "Events") do
              match said event "Place" with
              | "" -> ()
              | place -> yield arm, plan, index, place ]

let private askedPairs =
    [ for plan in today do
          let world = said plan "World"
          let answers = asked |> List.find (fun one -> said one "World" = world)

          for index, event in List.indexed (items answers "Events") do
              match said event "Place" with
              | "" -> ()
              | place -> yield "Q", plan, index, place ]

let private thirty (pairs: (string * JsonElement * int * string) list) =
    pairs
    |> List.sortBy (fun (arm, plan, index, _) -> drawn $"""{arm} {said plan "World"} {index}""")
    |> List.truncate 30

let private fit =
    [ pairs "T" today; pairs "F" field; askedPairs ]
    |> List.collect thirty
    |> List.sortBy (fun (arm, plan, index, place) -> drawn $"""{said plan "World"} {index} {place} {arm}""")

let private fitSheet =
    [ for number, (_, plan, index, place) in List.indexed fit do
          let event = (items plan "Events")[index]
          let act = event.GetProperty("Act").GetInt32()
          yield $"# PLAN {number + 1}"
          yield ""
          yield! head plan
          yield ""

          if act = 1 then
              yield $"""ACT 1 ASKS: {said plan "Question"}"""

          yield $"""THE EVENT (of act {act}): {said event "What"}"""
          yield $"THE PLACE: {place}"
          yield "" ]

let private whole =
    [ for plan in today -> "T", plan ] @ [ for plan in field -> "F", plan ]
    |> List.sortBy (fun (arm, plan) -> drawn $"""whole {said plan "World"} {arm}""")

let private wholeSheet =
    [ for number, (_, plan) in List.indexed whole do
          yield $"# PLAN {number + 1}"
          yield ""
          yield $"""WORLD: {said plan "Title"}"""
          yield! head plan
          yield ""
          yield $"""ACT 1 ASKS: {said plan "Question"}"""

          for event in items plan "Events" do
              let act = event.GetProperty("Act").GetInt32()
              let ends = if event.GetProperty("Turn").GetBoolean() then ", the event that ends the act" else ""
              yield $"""- act {act}{ends}: {said event "What"}"""

          yield "" ]

File.WriteAllLines(Path.Combine(folder, "fit.md"), fitSheet)
File.WriteAllLines(Path.Combine(folder, "whole.md"), wholeSheet)

File.WriteAllLines(
    Path.Combine(folder, "fit-key.tsv"),
    [ for number, (arm, plan, index, place) in List.indexed fit ->
          $"""{number + 1}{'\t'}{arm}{'\t'}{said plan "World"}{'\t'}{index}{'\t'}{place}{'\t'}{said plan "Start"}""" ]
)

File.WriteAllLines(
    Path.Combine(folder, "whole-key.tsv"),
    [ for number, (arm, plan) in List.indexed whole -> $"""{number + 1}{'\t'}{arm}{'\t'}{said plan "World"}""" ]
)

printfn "fit: %d (%A); whole: %d" fit.Length (fit |> List.countBy (fun (arm, _, _, _) -> arm)) whole.Length
