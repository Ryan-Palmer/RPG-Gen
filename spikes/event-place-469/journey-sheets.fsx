// The sheets for J1 and J3 of docs/design/event-place.md (#469): events with their places (fit.md) and whole plans
// (thread.md), each with a key that the readers do not get. No model.
// Usage: dotnet fsi spikes/event-place-469/journey-sheets.fsx <today.jsonl> <places-first.jsonl> <asked-J.jsonl> <out>
open System
open System.IO
open System.Security.Cryptography
open System.Text
open System.Text.Json

let private args = fsi.CommandLineArgs |> Array.skip 1
let private out = args[3]

let private said (node: JsonElement) (name: string) =
    match node.TryGetProperty name with
    | true, value -> value.GetString() |> Option.ofObj |> Option.defaultValue ""
    | _ -> ""

let private items (node: JsonElement) (name: string) = [ for item in node.GetProperty(name).EnumerateArray() -> item ]

let private lines (file: string) =
    [ for line in File.ReadAllLines file -> JsonDocument.Parse(line).RootElement ]

let private drawn (key: string) =
    Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes key))

let private actOf (event: JsonElement) = event.GetProperty("Act").GetInt32()
let private today, journey = lines args[0], lines args[1]
let private asked = lines args[2]

/// (arm, plan, event, place). A turning point of J with no place takes the answer asked for afterwards.
let private pairs (arm: string) (plans: JsonElement list) =
    [ for plan in plans do
          let answers =
              match arm with
              | "J" -> items (asked |> List.find (fun one -> said one "World" = said plan "World")) "Events"
              | _ -> []

          for index, event in List.indexed (items plan "Events") do
              // Arm L: an act 1 event's place is its stop's, by the schema, also where the plan's cast had the name as
              // something that is not a place (the writer then found none).
              let stop =
                  if said plan "Arm" = "L" && actOf event = 1 then
                      [ for one in items plan "Way" -> one.GetString() |> Option.ofObj |> Option.defaultValue "" ]
                      |> List.tryItem index
                  else
                      None

              let place =
                  match stop, said event "Place" with
                  | Some held, _ -> held
                  | None, "" when arm = "J" -> said answers[index] "Place"
                  | None, written -> written

              if place <> "" then
                  yield arm, plan, event, place ]

let private fit =
    let ofJourney = pairs "J" journey
    let first, later = ofJourney |> List.partition (fun (_, _, event, _) -> actOf event = 1)

    let twoLater =
        later
        |> List.sortBy (fun (_, plan, event, _) -> drawn $"""later {said plan "World"} {actOf event}""")
        |> List.truncate 2

    printfn "J: act 1 %d, later with a place %d" first.Length later.Length

    first @ twoLater @ pairs "T" today
    |> List.sortBy (fun (arm, plan, event, place) -> drawn $"""{said plan "World"} {said event "What"} {place} {arm}""")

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

let private fitSheet =
    [ for number, (_, plan, event, place) in List.indexed fit do
          yield $"# PLAN {number + 1}"
          yield ""
          yield! head plan
          yield ""

          if actOf event = 1 then
              yield $"""ACT 1 ASKS: {said plan "Question"}"""

          yield $"""THE EVENT (of act {actOf event}): {said event "What"}"""
          yield $"THE PLACE: {place}"
          yield "" ]

let private whole =
    [ for plan in today -> "T", plan ] @ [ for plan in journey -> "J", plan ]
    |> List.sortBy (fun (arm, plan) -> drawn $"""thread {said plan "World"} {arm}""")

let private threadSheet =
    [ for number, (_, plan) in List.indexed whole do
          yield $"# PLAN {number + 1}"
          yield ""
          yield! head plan
          yield ""
          yield $"""ACT 1 ASKS: {said plan "Question"}"""

          for event in items plan "Events" do
              let ends = if event.GetProperty("Turn").GetBoolean() then ", the event that ends the act" else ""
              yield $"""- act {actOf event}{ends}: {said event "What"}"""

          yield "" ]

for folder, name, text in [ "fit", "fit.md", fitSheet; "thread", "thread.md", threadSheet ] do
    Directory.CreateDirectory(Path.Combine(out, folder)) |> ignore
    File.WriteAllLines(Path.Combine(out, folder, name), text)

File.WriteAllLines(
    Path.Combine(out, "fit-key.tsv"),
    [ for number, (arm, plan, event, place) in List.indexed fit ->
          let turn = event.GetProperty("Turn").GetBoolean()
          $"""{number + 1}{'\t'}{arm}{'\t'}{said plan "World"}{'\t'}{actOf event}{'\t'}{turn}{'\t'}{place}{'\t'}{said plan "Start"}""" ]
)

File.WriteAllLines(
    Path.Combine(out, "thread-key.tsv"),
    [ for number, (arm, plan) in List.indexed whole -> $"""{number + 1}{'\t'}{arm}{'\t'}{said plan "World"}""" ]
)

printfn "fit: %d %A; thread: %d" fit.Length (fit |> List.countBy (fun (arm, _, _, _) -> arm)) whole.Length
