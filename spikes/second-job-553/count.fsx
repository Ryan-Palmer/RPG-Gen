// A second job told while the party already has one, told or taken (#553). No model.
//   dotnet fsi spikes/second-job-553/count.fsx [from]
// Reads story runs and the runs of #334's trials (lines with a `Key`). One line for each page on which such a party could
// have been told another job: SECOND when it was told, "asked" when the work question ran and nobody told one.
#load "../refs.fsx"
open System.IO
open RPGGen.Core
open RPGGen.Engine

type Keyed = { Key: string; Repeat: int option; Page: Page }

let from = fsi.CommandLineArgs |> Array.tryItem 1 |> Option.defaultValue "20261225"

let stories (folder: string) =
    match RPGGen.Eval.StoryJudge.readStories folder with
    | Ok found when not found.IsEmpty -> found |> List.map (fun story -> $"{story.Scenario}/{story.Seed}", story.Pages)
    | _ ->
        match RPGGen.Eval.Jsonl.read<Keyed> (Path.Combine(folder, "pages.jsonl")) with
        | Ok lines ->
            lines
            |> List.groupBy (fun line -> line.Key, line.Repeat)
            |> List.map (fun ((key, _), lines) -> key, lines |> List.map _.Page |> List.sortBy _.Number)
        | Error _ -> []

let turns =
    Directory.GetDirectories "I:/Repos/RPGGen/evals/runs"
    |> Seq.filter (fun folder -> Path.GetFileName folder >= from && File.Exists(Path.Combine(folder, "pages.jsonl")))
    |> Seq.filter (fun folder -> File.ReadAllText(Path.Combine(folder, "pages.jsonl")).Contains "\"JobTold\"")
    |> Seq.sort
    |> Seq.collect (fun folder -> stories folder |> List.map (fun (key, pages) -> Path.GetFileName folder, key, pages))
    |> Seq.collect (fun (run, key, pages) ->
        let worlds = pages |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty
        List.zip pages (List.truncate pages.Length worlds) |> List.filter (fun (page, _) -> page.Number > 0) |> List.map (fun (page, before) -> run, key, page, before))
    // The hunt played its stages on from the same pages.
    |> Seq.distinctBy (fun (_, _, page, _) -> page.Input, page.Narration)
    |> List.ofSeq

let told (page: Page) = Evolve.pageEvents page |> List.exists _.IsJobTold

printfn "%d turn pages in runs with a told job; %d tell one" turns.Length (turns |> List.filter (fun (_, _, page, _) -> told page) |> List.length)

for run, key, page, before in turns do
    let has =
        before.Hooks |> List.filter (fun hook -> hook.Place |> Option.exists _.Told && (hook.Taken.IsNone || World.isOpenJob before hook))
    if not has.IsEmpty && not (JobOffer.untold before page.Number).IsEmpty then
        let isHere (hook: Hook) = World.present before |> List.exists (fun (one: Character) -> hook.Holder = ContactPerson one.Id)
        let asked = page.Timings.ContainsKey "workcheck"
        let what = if told page then "SECOND" elif asked then "asked" else "-"
        printfn "%s | %s %s p%d | %s asker here %b | %s" what run key page.Number (if has |> List.exists _.Taken.IsSome then "taken," else "open,") (has |> List.exists isHere) page.Input
