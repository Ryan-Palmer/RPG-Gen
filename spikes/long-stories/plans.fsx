/// Letters a token in the longest kinds of request, the arc writer's: what LM Studio counted at the endurance run's act breaks against the
/// letters that this build sends for the same pages. And: does what stands beside the Resolver's state grow with the pages?
/// `dotnet fsi spikes/long-stories/plans.fsx <run folder>`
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
                  if ok && prompt.ValueKind = JsonValueKind.Number then
                      entry.GetProperty("Name").GetString(), entry.GetProperty("Page").GetInt32(), float (prompt.GetInt32()) ]
        for name, page, tokens in sent do
            let pages = saved.Pages |> List.filter (fun other -> other.Number <= page)
            let world = Evolve.ofPages pages
            match name, world.Arc with
            | "revise", Some arc ->
                let letters = (ArcPrompts.reviseUser world pages arc (ActBreak 1)).Length + ArcPrompts.arcWriter.Length
                printfn "%s page %d reviser: %d letters, %.0f tokens, %.2f" story page letters tokens (float letters / tokens)
            | "routes", Some arc ->
                let letters = (ArcPrompts.routesUser None world pages arc arc.Beats).Length + ArcPrompts.arcWriter.Length
                printfn "%s page %d routes: %d letters, %.0f tokens, %.2f" story page letters tokens (float letters / tokens)
            | _ -> ()
        let beside =
            [ for name, page, tokens in sent do
                  let before = saved.Pages |> List.filter (fun other -> other.Number < page)
                  if name = "Resolution" && before.Length > 1 then
                      page, tokens - float (Slice.resolversState false (Evolve.ofPages before) before).Length / 3.8 ]
        for low in [ 1; 16; 31; 46 ] do
            let some = beside |> List.filter (fun (page, _) -> page >= low && page < low + 15) |> List.map snd
            printfn "%s pages %d on: beside the state %.0f tokens on average, %.0f at most" story low (List.average some) (List.max some)
