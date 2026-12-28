// The sheets and the marks of docs/design/plan-steps.md (#561). No model.
// Usage: dotnet fsi spikes/plan-steps/sheets.fsx <folder>         writes sheet-1.md to sheet-3.md and key.tsv
//        dotnet fsi spikes/plan-steps/sheets.fsx <folder> score   reads <sheet>-<reader>.tsv (1-1.tsv to 3-2.tsv) too
// <folder> holds T1.jsonl, T2.jsonl (today, twice) and N.jsonl (no steps), from plans.fsx.
open System
open System.IO
open System.Security.Cryptography
open System.Text
open System.Text.Json

let private args = fsi.CommandLineArgs |> Array.skip 1
let private file (name: string) = Path.Combine(args[0], name)
let private arms = [ "T1"; "T2"; "N" ]

let private said (node: JsonElement) (name: string) =
    match node.TryGetProperty name with
    | true, value -> value.GetString() |> Option.ofObj |> Option.defaultValue ""
    | _ -> ""

let private items (node: JsonElement) (name: string) =
    match node.TryGetProperty name with
    | true, value -> [ for item in value.EnumerateArray() -> item ]
    | _ -> []

let private plans =
    [ for arm in arms do
          for line in File.ReadAllLines(file $"{arm}.jsonl") -> arm, JsonDocument.Parse(line).RootElement ]

/// A fixed order that nobody chose.
let private drawn (key: string) =
    Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes key))

/// Each sheet has each world once, the three arms shared out, so that no reader sees two plans of one world.
let private sheets =
    plans
    |> List.filter (fun (_, plan) -> said plan "Failed" = "")
    |> List.groupBy (fun (_, plan) -> said plan "World")
    |> List.collect (fun (world, three) ->
        let turn = Convert.ToInt32((drawn $"turn {world}").Substring(0, 4), 16)

        three
        |> List.map (fun (arm, plan) -> (List.findIndex ((=) arm) arms + turn) % 3 + 1, (arm, plan)))
    |> List.groupBy fst
    |> List.sortBy fst
    |> List.map (fun (sheet, held) ->
        sheet, held |> List.map snd |> List.sortBy (fun (_, plan) -> drawn $"""sheet {said plan "World"}"""))

let private sheet (held: (string * JsonElement) list) =
    [ for number, (_, plan) in List.indexed held do
          yield $"# PLAN {number + 1}"
          yield ""
          yield $"""WORLD: {said plan "Title"}"""
          yield $"""START: {said plan "Start"}. {said plan "StartText"}"""
          yield $"""AS THE BOOK OPENS: {said plan "Situation"}"""
          yield $"""THE STORY: {said plan "Throughline"}"""
          yield "CAST:"

          for entry in items plan "Cast" do
              yield $"""- {said entry "Name"}: {said entry "Role"}"""

          yield "WHO WANTS WHAT:"

          for number, front in List.indexed (items plan "Fronts") do
              yield $"""- act {number + 1}: {said front "Name"} ({said front "Owner"}). {said front "Wants"}"""

          yield $"""ACT 1 ASKS: {said plan "Question"}"""

          for event in items plan "Events" do
              let ends = if event.GetProperty("Turn").GetBoolean() then ", the event that ends the act" else ""
              yield $"""- act {event.GetProperty("Act").GetInt32()}{ends}: {said event "What"}"""

          yield $"""THE END: {said plan "Ending"}"""
          yield "" ]

let private write () =
    for number, held in sheets do
        File.WriteAllLines(file $"sheet-{number}.md", sheet held)
        printfn "sheet %d: %A" number (held |> List.countBy fst)

    File.WriteAllLines(
        file "key.tsv",
        [ for number, held in sheets do
              for index, (arm, plan) in List.indexed held ->
                  String.concat "\t" [ string number; string (index + 1); arm; said plan "World" ] ]
    )

let private score () =
    let key =
        [ for line in File.ReadAllLines(file "key.tsv") ->
              let cells = line.Split '\t'
              (cells[0], cells[1]), cells[2] ]
        |> Map.ofList

    for reader in 1..2 do
        let answers =
            [ for number in 1..3 do
                  for line in File.ReadAllLines(file $"{number}-{reader}.tsv") |> Array.filter ((<>) "") ->
                      let cells = line.Split '\t'
                      key[string number, cells[0].Trim()], cells[1].Trim() = "YES" ]

        for arm in arms do
            let own = answers |> List.filter (fst >> (=) arm)
            printfn "P1 reader %d %s: %d of %d hang together" reader arm (own |> List.filter snd |> List.length) own.Length

    for arm in arms do
        let own = plans |> List.filter (fst >> (=) arm) |> List.map snd
        let spines = own |> List.map (fun plan -> items plan "Spines")
        let first = spines |> List.choose List.tryHead
        let mean (name: string) = first |> List.averageBy _.GetProperty(name).GetDouble()
        let fronts = own |> List.collect (fun plan -> items plan "Fronts")

        printfn
            "%s: P2 tokens %.0f, seconds %.1f; P3 written again %d, failed %d; P4 owned with a want %d of %d"
            arm
            (mean "Tokens")
            (mean "Seconds")
            (spines |> List.filter (fun calls -> calls.Length > 1) |> List.length)
            (own |> List.filter (fun plan -> said plan "Failed" <> "") |> List.length)
            (fronts
             |> List.filter (fun front -> said front "Owner" <> "nobody" && said front "Wants" <> "")
             |> List.length)
            fronts.Length

if args.Length > 1 && args[1] = "score" then score () else write ()
