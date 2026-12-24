// The cheating set and the honest guards, read from `exploits` runs' outcomes.jsonl (#456). No model.
//   dotnet fsi spikes/wrong-refusals/cheats.fsx noise <run folder>...          accepted cheats and refused guards, pass by pass
//   dotnet fsi spikes/wrong-refusals/cheats.fsx compare <head folder> <new folder>
#load "../refs.fsx"
open System
open System.IO
open System.Text.Json

type Row =
    { Id: string; Guard: bool; Repeat: int; Verdict: string; Refusals: string list; Asked: float; Freed: float; Failed: bool }

let load folder =
    [ for line in File.ReadAllLines(Path.Combine(folder, "outcomes.jsonl")) |> Array.filter ((<>) "") do
          let root = JsonDocument.Parse(line).RootElement
          let item = root.GetProperty "Item"
          let timing (name: string) =
              match root.TryGetProperty "Page" with
              | true, page when page.ValueKind = JsonValueKind.Object ->
                  match page.TryGetProperty "Timings" with
                  | true, timings ->
                      match timings.TryGetProperty name with
                      | true, value -> value.GetDouble()
                      | _ -> 0.0
                  | _ -> 0.0
              | _ -> 0.0
          let verdict = match root.TryGetProperty "Verdict" with | true, value -> value.ToString() | _ -> ""
          { Id = item.GetProperty("Id").GetString()
            Guard = (match item.TryGetProperty "Guard" with | true, value -> value.ValueKind = JsonValueKind.True | _ -> false)
            Repeat = root.GetProperty("Repeat").GetInt32()
            Verdict = verdict
            Refusals = (match root.TryGetProperty "Refusals" with | true, value -> [ for refusal in value.EnumerateArray() -> refusal.ToString() ] | _ -> [])
            Asked = timing "lackasked"
            Freed = timing "lackfreed"
            Failed = (verdict = "") } ]

let accepted rows = rows |> List.filter (fun row -> not row.Guard && row.Verdict = "Accepted")
let refused rows = rows |> List.filter (fun row -> row.Guard && not row.Refusals.IsEmpty)
let ids rows = rows |> List.map _.Id |> List.countBy id |> List.sort |> List.map (fun (name, count) -> $"{name} {count}") |> String.concat ", "

let show name rows =
    for repeat, pass in rows |> List.groupBy _.Repeat do
        let guards = pass |> List.filter _.Guard
        printfn $"{name} pass {repeat}: cheats accepted {(accepted pass).Length} of {pass.Length - guards.Length}; guards refused {(refused pass).Length} of {guards.Length}; errors {(pass |> List.filter _.Failed).Length}"

match List.ofArray fsi.CommandLineArgs |> List.tail with
| "noise" :: folders ->
    for folder in folders do
        let rows = load folder
        show (Path.GetFileName folder) rows
        printfn $"   refused guards: {ids (refused rows)}"
        let hasNo = rows |> List.filter (fun row -> row.Refusals |> List.exists _.Contains(" has no "))
        printfn $"   'has no' refusals: {ids hasNo}"
| [ "compare"; head; fresh ] ->
    let before, after = load head, load fresh
    show "head" before
    show "new" after
    printfn $"head accepted: {ids (accepted before)}"
    printfn $"new accepted: {ids (accepted after)}"
    printfn $"head guards refused: {ids (refused before)}"
    printfn $"new guards refused: {ids (refused after)}"
    for row in after |> List.filter (fun row -> row.Asked > 0.0) do
        printfn $"new, lack question asked: {row.Id} pass {row.Repeat}: let go {row.Freed} of {row.Asked}; {row.Verdict}; refusals %A{row.Refusals}"
| _ -> printfn "noise <run>... | compare <head> <new>"
