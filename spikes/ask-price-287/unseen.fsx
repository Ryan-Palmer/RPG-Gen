/// #287: promises of coin that the question was never asked about, for the test on saved promises (docs/design/ask-or-pay.md). No model.
///   dotnet fsi spikes/ask-price-287/unseen.fsx <folder of runs> <promises.tsv> <unseen.json>   (both files hold page text: never commit them)
/// The rule: runs stamped after the last of step1-set.tsv, but for step 2's; any page saved in any of their files; coin only; a player's line
/// that is not in step1-set.tsv; no page that ends a quest; the same promise on the same page once. The newest stamp is `until`.
#load "../refs.fsx"

open System.IO
open System.Text.Json
open RPGGen.Core
open RPGGen.Engine

let runs, promises, target = fsi.CommandLineArgs[1], fsi.CommandLineArgs[2], fsi.CommandLineArgs[3]
let after, until = "20261224-235530", "20261225-075710"
let table (file: string) = File.ReadAllLines file |> Array.toList |> List.map (fun line -> line.Split '\t')
let saved = table promises

let asked =
    table (Path.Combine(__SOURCE_DIRECTORY__, "step1-set.tsv"))
    |> List.filter (fun row -> row[0] = "who")
    |> List.map (fun row -> (saved |> List.find (fun other -> other[1] = row[3] && other[2] = row[4]))[7])
    |> set

/// Every page in a saved line, wherever it stands.
let rec pages (element: JsonElement) : Page list =
    match element.ValueKind with
    | JsonValueKind.Object when fst (element.TryGetProperty "Beat") && fst (element.TryGetProperty "Requested") ->
        Json.deserialize<Page>(element.GetRawText()) |> Result.toOption |> Option.toList
    | JsonValueKind.Object -> [ for property in element.EnumerateObject() do yield! pages property.Value ]
    | JsonValueKind.Array -> [ for item in element.EnumerateArray() do yield! pages item ]
    | _ -> []

let clean (text: string) = System.Text.RegularExpressions.Regex.Replace(text, @"\s+", " ").Trim()
let stamp (folder: string) = (Path.GetFileName folder).PadRight(15).Substring(0, 15)

let found =
    [ for run in Directory.GetDirectories runs |> Array.sort do
          if stamp run >= after && stamp run <= until && not ((Path.GetFileName run).Contains "490-step2") then
              for file in Directory.GetFiles(run, "*.jsonl", SearchOption.AllDirectories) do
                  for line in File.ReadLines file |> Seq.filter _.Contains("PromiseMade") do
                      for page in (try pages (JsonDocument.Parse line).RootElement with :? JsonException -> []) do
                          let events = Evolve.pageEvents page

                          if not (events |> List.exists _.IsQuestEnded) then
                              for event in events do
                                  match event with
                                  | PromiseMade promise when promise.Amount > 0 && promise.Item.IsNone && not (asked.Contains(clean page.Input)) ->
                                      {| Run = Path.GetFileName run
                                         Page = page.Number
                                         Who = Id.character promise.From
                                         Input = clean page.Input
                                         Beat = clean page.Beat
                                         Reason = clean promise.For |}
                                  | _ -> () ]
    |> List.distinctBy (fun row -> row.Input, row.Beat, row.Reason)
    // Mixed, so that an id tells nothing of the run.
    |> List.sortBy (fun row -> $"{row.Reason}{row.Beat}" |> System.Text.Encoding.UTF8.GetBytes |> System.Security.Cryptography.SHA256.HashData |> System.Convert.ToHexString)
    |> List.mapi (fun index row -> {| row with Id = $"P%02d{index + 1}" |})

File.WriteAllText(target, JsonSerializer.Serialize(found, JsonSerializerOptions(WriteIndented = true)))
printfn "%d promises on %d lines" found.Length (found |> List.distinctBy _.Input).Length
for run, group in found |> List.groupBy _.Run do printfn "  %s: %d" run group.Length
