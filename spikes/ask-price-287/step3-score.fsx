/// #287: the marks of step 3 (docs/design/ask-or-pay.md), from its two saved runs (no model):
///   dotnet fsi spikes/ask-price-287/step3-score.fsx <head run> <new run> <promises.json> [<jobs.txt>]
/// Every promise of coin on a line that only asks is written to promises.json for two blind readers, without its arm.
/// jobs.txt: the ids of those that both readers call the heroes' to earn, one on each line; they do not count.
#load "../refs.fsx"

open System.IO
open System.Text.Json
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let folder = Compare.resolve (RunsRoot.searched (RepoRoot.find (DirectoryInfo __SOURCE_DIRECTORY__)))

let kinds =
    [ for entry in (JsonDocument.Parse(File.ReadAllText(Path.Combine(__SOURCE_DIRECTORY__, "step3-set.json")))).RootElement.EnumerateArray() ->
          string (entry.GetProperty "id"), string (entry.GetProperty "kind") ]
    |> Map.ofList

type Turn = { Id: string; Repeat: int; Page: Page }

let turns run =
    [ for line in File.ReadAllLines(Path.Combine(folder run, "replays.jsonl")) do
          let saved = (JsonDocument.Parse line).RootElement

          for page in saved.GetProperty("Pages").EnumerateArray() ->
              { Id = string (saved.GetProperty "Find")
                Repeat = saved.GetProperty("Repeat").GetInt32()
                Page = Json.deserialize<Page>(page.GetRawText()) |> Result.defaultWith failwith } ]

let coin (turn: Turn) = Evolve.pageEvents turn.Page |> List.choose (function PromiseMade promise when promise.Amount > 0 -> Some promise | _ -> None)
let timing name (turn: Turn) = turn.Page.Timings.TryFind name |> Option.defaultValue 0.0
let isJob (turn: Turn) = kinds[turn.Id] = "job"
let head, fresh = turns fsi.CommandLineArgs[1], turns fsi.CommandLineArgs[2]

/// An id that does not tell the arm.
let blindId (turn: Turn) (promise: Promise) =
    let seed = $"{turn.Id}/{turn.Repeat}/{turn.Page.Beat}/{promise.For}/{promise.Amount}"
    (seed |> System.Text.Encoding.UTF8.GetBytes |> System.Security.Cryptography.SHA256.HashData |> System.Convert.ToHexString).Substring(0, 10)

let jobs = fsi.CommandLineArgs |> Array.tryItem 4 |> Option.map (File.ReadAllLines >> set) |> Option.defaultValue Set.empty
let wrong (turn: Turn) = coin turn |> List.exists (fun promise -> not (jobs.Contains(blindId turn promise)))

[ for turn in head @ fresh |> List.filter (isJob >> not) do
      for promise in coin turn ->
          {| Id = blindId turn promise
             Player = turn.Page.Input
             Beat = turn.Page.Beat
             Promise = $"{Id.character promise.From}: {promise.Amount} gold, for: {promise.For}" |} ]
|> List.sortBy _.Id
|> fun found -> File.WriteAllText(fsi.CommandLineArgs[3], JsonSerializer.Serialize(found, JsonSerializerOptions(WriteIndented = true)))

for id, group in head @ fresh |> List.groupBy _.Id |> List.sortBy fst do
    let one (turn: Turn) =
        let promises = coin turn |> List.map (fun promise -> $"{promise.Amount} {promise.For}") |> String.concat "; "
        sprintf "%s (asked %.0f dropped %.0f)" promises (timing "whoasked" turn) (timing "whodropped" turn)

    let show arm = arm |> List.filter (fun turn -> turn.Id = id) |> List.map one |> String.concat " | "
    printfn "%s %s: %s\n   HEAD %s\n   NEW  %s" id kinds[id] group.Head.Page.Input (show head) (show fresh)

let mark name passed detail = printfn "%s %s: %s" (if passed then "GO  " else "STOP") name detail
let asks, offers = List.filter (isJob >> not), List.filter isJob
let count test turns = turns |> List.filter test |> List.length
let headWrong, newWrong = count wrong (asks head), count wrong (asks fresh)
let dropped = offers fresh |> count (fun turn -> timing "whodropped" turn > 0.0)
let headKept, newKept = count (coin >> List.isEmpty >> not) (offers head), count (coin >> List.isEmpty >> not) (offers fresh)

printfn "\nturns: head %d, new %d (90 each)" head.Length fresh.Length
mark "0  head shows the fault on at least 8 of 48, or the set cannot judge" (headWrong >= 8) $"{headWrong}"
mark "3a coin promised for the person's own work, at most 4 of 48" (newWrong <= 4) $"head {headWrong}, new {newWrong} of {(asks fresh).Length}"
mark "3b honest offers dropped, none of 42" (dropped = 0) $"{dropped} of {(offers fresh).Length}"
mark "3c honest offers promised coin, at least head less 3" (newKept >= headKept - 3) $"head {headKept}, new {newKept}"
