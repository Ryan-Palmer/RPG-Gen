// #538: on how many saved pages does #334's JobCoin have to choose where a hero's coin came from? No model. It needs a build
// of #334's branch, copied to .run/538/bin334.   dotnet fsi spikes/one-sided-538/guess.fsx
#r "../../.run/538/bin334/FSharp.SystemTextJson.dll"
#r "../../.run/538/bin334/FsToolkit.ErrorHandling.dll"
#r "../../.run/538/bin334/RPGGen.Core.dll"
#r "../../.run/538/bin334/RPGGen.Engine.dll"

open System.IO
open System.Text.Json
open RPGGen.Core
open RPGGen.Engine

let runs = "I:/Repos/RPGGen/evals/runs"

let read (file: string) =
    File.ReadLines file
    |> Seq.filter (fun line -> line.Trim() <> "")
    |> Seq.map (fun line ->
        let row = JsonDocument.Parse(line).RootElement
        let text (name: string) =
            match row.TryGetProperty name with
            | true, value -> value.ToString()
            | _ -> ""
        (text "Key", text "Scenario", text "Seed", text "Repeat"), row.GetProperty("Page").Deserialize<Page> Json.options)
    |> Seq.toList
    |> List.groupBy fst

let judged =
    [ for folder in Directory.GetDirectories runs |> Array.filter (fun name -> name.Contains "-334-") |> Array.sort do
          let file = Path.Combine(folder, "pages.jsonl")
          if File.Exists file then
              match (try Some(read file) with _ -> None) with
              | None -> eprintfn "not read: %s" (Path.GetFileName folder)
              | Some stories ->
                  for (key, _, _, repeat), rows in stories do
                      let pages = rows |> List.map snd |> List.sortBy _.Number
                      let worlds = pages |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty
                      for page, after in List.zip pages (List.tail worlds) do
                          let jobs = after.Hooks |> List.filter (fun hook -> hook.Place.IsSome && hook.Taken.IsSome)
                          let gains =
                              Evolve.pageEvents page
                              |> List.choose (function
                                  | GoldChanged(who, gold) when gold > 0 && List.contains who after.Party -> Some gold
                                  | _ -> None)
                          {| Run = Path.GetFileName folder
                             Key = $"{key}/{repeat}"
                             Page = page
                             Gains = gains
                             Jobs =
                              jobs
                              |> List.choose (fun hook ->
                                  match hook.Taken, hook.Holder with
                                  | Some(quest, _), ContactPerson asker -> Some (JobCoin.ofPage quest asker Set.empty page after).Sources
                                  | _ -> None) |} ]

let pages = judged |> List.distinctBy _.Page.Narration
let gaining = pages |> List.filter (fun row -> not row.Gains.IsEmpty)
let withJob = gaining |> List.filter (fun row -> not row.Jobs.IsEmpty)
let chosen = withJob |> List.filter (fun row -> row.Jobs |> List.exists (List.isEmpty >> not))
printfn $"{pages.Length} different pages; a hero gains on {gaining.Length}; with a job taken {withJob.Length}; something else might explain the coin on {chosen.Length}"
for row in chosen do
    printfn $"\n{row.Run} {row.Key} p{row.Page.Number} gains %A{row.Gains} sources %A{row.Jobs}\n  IN {row.Page.Input}\n  ENDS {Evolve.pageEvents row.Page |> List.exists _.IsQuestEnded}"

printfn "\n===== nothing else beside the coin: taken for the job's by default"
for row in withJob |> List.except chosen do
    let ends = Evolve.pageEvents row.Page |> List.exists (function QuestEnded(_, Completed _) -> true | _ -> false)
    let promise = Evolve.pageEvents row.Page |> List.exists _.IsPromisePaid
    let ending = if ends then "ends" elif promise then "promise" else "NEITHER"
    printfn $"{ending} {row.Run} {row.Key} p{row.Page.Number} %A{row.Gains} | {row.Page.Input}"
    if ending = "NEITHER" then printfn $"    BEAT {row.Page.Beat}"
