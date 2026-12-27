// The sheet for K5 of docs/design/event-place.md (#469): is act 1's ending told early. No model.
// Usage: dotnet fsi spikes/event-place-469/retold-sheets.fsx <out folder> <arm=plans.jsonl> ...
open System
open System.IO
open System.Security.Cryptography
open System.Text
open System.Text.Json

let private args = fsi.CommandLineArgs |> Array.skip 1
let private out = args[0]

let private said (node: JsonElement) (name: string) =
    node.GetProperty(name).GetString() |> Option.ofObj |> Option.defaultValue ""

let private drawn (key: string) =
    Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes key))

let private plans =
    [ for arg in args |> Array.skip 1 do
          let parts = arg.Split '='

          for line in File.ReadAllLines parts[1] -> parts[0], JsonDocument.Parse(line).RootElement ]
    |> List.sortBy (fun (arm, plan) -> drawn $"""retold {said plan "World"} {arm}""")

let private sheet =
    [ for number, (_, plan) in List.indexed plans do
          let actOne =
              [ for event in plan.GetProperty("Events").EnumerateArray() do
                    if event.GetProperty("Act").GetInt32() = 1 then
                        yield event ]

          let ending, before =
              actOne |> List.partition (fun event -> event.GetProperty("Turn").GetBoolean())

          yield $"# PLAN {number + 1}"
          yield ""
          yield $"""THE STORY: {said plan "Throughline"}"""
          yield ""

          for index, event in List.indexed before do
              yield $"""EVENT {index + 1}: {said event "What"}"""

          for event in ending do
              yield $"""THE ENDING EVENT: {said event "What"}"""

          yield "" ]

Directory.CreateDirectory out |> ignore
File.WriteAllLines(Path.Combine(out, "retold.md"), sheet)

File.WriteAllLines(
    Path.Combine(out, "retold-key.tsv"),
    [ for number, (arm, plan) in List.indexed plans -> $"""{number + 1}{'\t'}{arm}{'\t'}{said plan "World"}""" ]
)

printfn "%d plans" plans.Length
