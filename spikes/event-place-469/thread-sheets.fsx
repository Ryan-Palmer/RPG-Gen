// The sheets for J3 of docs/design/event-place.md (#469): is a plan one story. No model.
// Usage: dotnet fsi spikes/event-place-469/thread-sheets.fsx cal <today.jsonl> <out folder>
//        dotnet fsi spikes/event-place-469/thread-sheets.fsx run <today.jsonl> <out folder> <places-first.jsonl>
// `cal`: today's plans, and the same plans with act 1's events taken from the next world.
open System
open System.IO
open System.Security.Cryptography
open System.Text
open System.Text.Json

let private args = fsi.CommandLineArgs |> Array.skip 1
let private mode, todayFile, out = args[0], args[1], args[2]

let private said (node: JsonElement) (name: string) =
    match node.TryGetProperty name with
    | true, value -> value.GetString() |> Option.ofObj |> Option.defaultValue ""
    | _ -> ""

let private items (node: JsonElement) (name: string) = [ for item in node.GetProperty(name).EnumerateArray() -> item ]

let private lines (file: string) =
    [ for line in File.ReadAllLines file -> JsonDocument.Parse(line).RootElement ]

let private drawn (key: string) =
    Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes key))

let private actOne (event: JsonElement) = event.GetProperty("Act").GetInt32() = 1
let private today = lines todayFile

/// (arm, plan, its act 1's events)
let private plans =
    [ for plan in today -> "T", plan, items plan "Events" |> List.filter actOne ]
    @ match mode with
      | "cal" ->
          [ for index, plan in List.indexed today ->
                "mixed", plan, items today[(index + 1) % today.Length] "Events" |> List.filter actOne ]
      | _ -> [ for plan in lines args[3] -> "J", plan, items plan "Events" |> List.filter actOne ]
    |> List.sortBy (fun (arm, plan, _) -> drawn $"""thread {said plan "World"} {arm}""")

let private sheet =
    [ for number, (_, plan, first) in List.indexed plans do
          yield $"# PLAN {number + 1}"
          yield ""
          yield $"""START: {said plan "Start"}. {said plan "StartText"}"""
          yield ""
          yield $"""AS THE BOOK OPENS: {said plan "Situation"}"""
          yield ""
          yield $"""THE STORY: {said plan "Throughline"}"""
          yield ""
          yield "CAST:"

          for entry in items plan "Cast" do
              yield $"""- {said entry "Name"}: {said entry "Role"}"""

          yield ""
          yield $"""ACT 1 ASKS: {said plan "Question"}"""

          for event in first @ (items plan "Events" |> List.filter (actOne >> not)) do
              let act = event.GetProperty("Act").GetInt32()
              let ends = if event.GetProperty("Turn").GetBoolean() then ", the event that ends the act" else ""
              yield $"""- act {act}{ends}: {said event "What"}"""

          yield "" ]

Directory.CreateDirectory out |> ignore
File.WriteAllLines(Path.Combine(out, "thread.md"), sheet)

File.WriteAllLines(
    Path.Combine(out, "thread-key.tsv"),
    [ for number, (arm, plan, _) in List.indexed plans -> $"""{number + 1}{'\t'}{arm}{'\t'}{said plan "World"}""" ]
)

printfn "%d plans" plans.Length
