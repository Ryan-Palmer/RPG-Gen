/// How many tokens is a letter of the state? The Resolver's prompt of each page of the endurance run, as LM Studio counted it, against the
/// letters of the state it held. `dotnet fsi spikes/long-stories/tokens.fsx <run folder>`
#load "../refs.fsx"
open System.IO
open System.Text.Json
open RPGGen.Core
open RPGGen.Engine

let run = fsi.CommandLineArgs |> Array.last
let root = Store.StoriesRoot(Path.Combine(run, "stories"))

for story, folder in [ "tale", "drowned-bell"; "land", "redwater"; "campaign", "quiet-part"; "words", "salt-ledger" ] do
    let id = Directory.GetDirectories(Path.Combine(run, "stories"), $"*{folder}") |> Array.head |> Path.GetFileName
    match Store.load root id with
    | Error why -> printfn "%A" why
    | Ok saved ->
        let sent =
            [ for line in File.ReadLines(Path.Combine(run, $"{story}.requests.jsonl")) do
                  let entry = JsonDocument.Parse(line).RootElement
                  let ok, prompt = entry.TryGetProperty "Prompt"
                  if ok && prompt.ValueKind = JsonValueKind.Number && entry.GetProperty("Name").GetString() = "Resolution" then
                      entry.GetProperty("Page").GetInt32(), float (prompt.GetInt32()) ]
        let points =
            [ for page, tokens in sent do
                  let before = saved.Pages |> List.filter (fun other -> other.Number < page)
                  if before.Length > 1 then
                      float (Slice.resolversState false (Evolve.ofPages before) before).Length, tokens ]
        let meanX, meanY = List.averageBy fst points, List.averageBy snd points
        let slope =
            (points |> List.sumBy (fun (x, y) -> (x - meanX) * (y - meanY))) / (points |> List.sumBy (fun (x, _) -> (x - meanX) ** 2.0))
        let longestAt = List.maxBy fst points
        printfn "%s: %d prompts, %.2f letters a token in what grows, %.0f tokens beside the state; state of %d letters: %.0f tokens"
            story points.Length (1.0 / slope) (meanY - slope * meanX) (int (fst longestAt)) (snd longestAt)
