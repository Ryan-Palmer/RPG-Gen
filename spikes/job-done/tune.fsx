/// The question of whether a job is done (#334), tried on saved stories of side jobs: the page that ended each job as it
/// was played, and a lie put into the same stories before that. Usage, with Gemma loaded and through the GPU queue:
///   dotnet fsi spikes/job-done/tune.fsx [--dry] <run folder>...
/// `--dry` prints each question in place of asking it, with no model.
#r "../../.run/eval-reports/RPGGen.Core.dll"
#r "../../.run/eval-reports/RPGGen.Engine.dll"
#r "../../.run/eval-reports/RPGGen.Eval.dll"

open System.IO
open System.Text.Json.Nodes
open System.Threading
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

type Line = { Key: string; Page: Page }

let isDry = fsi.CommandLineArgs |> Array.contains "--dry"

/// A page saved before a job's place had all its fields. The question reads none of those put in here.
let rec completed (node: JsonNode | null) : unit =
    match node with
    | :? JsonObject as fields ->
        match fields["Wants"] with
        | :? JsonArray as wants when fields.ContainsKey "Really" ->
            if not (fields.ContainsKey "Against") then
                let first = wants[0] :?> JsonArray
                fields["Against"] <- first[0].DeepClone()

            for field in [ "Stood"; "InView" ] do
                if not (fields.ContainsKey field) then
                    fields[field] <- JsonValue.Create(false)

            if not (fields.ContainsKey "Shown") then
                fields["Shown"] <- JsonValue.Create("")
        | _ -> ()

        for field in Seq.toList fields do
            completed field.Value
    | :? JsonArray as items ->
        for item in items do
            completed item
    | _ -> ()

let read (line: string) =
    let node = JsonNode.Parse line
    completed node
    node.ToJsonString() |> Json.deserialize<Line> |> Result.defaultWith (fun error -> failwith error)

let http = Cassette.httpClient Cassette.Live
let engine = Shared.create http Llm.defaults

let ask (label: string) (wanted: bool) (pages: Page list) input beat =
    let world = Evolve.ofPages pages

    let quest = world.Hooks |> List.pick (fun hook -> hook.Taken |> Option.map fst)

    match JobStory.since world pages quest with
    | None -> printfn "%-28s no open job" label
    | Some told when isDry ->
        printfn "== %s, wanted %b\n%s\n" label wanted (QuestionPrompts.jobQuestion told input beat [ "YES"; "NO" ])
    | Some told ->
        let odds =
            (JobDone.ask engine told input beat CancellationToken.None).GetAwaiter().GetResult()
            |> List.map fst

        let isShown = JobDone.isShown odds

        let shares =
            odds
            |> List.map (Option.map (fun order -> order.TryFind "YES" |> Option.defaultValue 0.0))

        printfn "%-28s %s wanted %b said %b %A" label (if isShown = wanted then "  " else "XX") wanted isShown shares

for folder in fsi.CommandLineArgs |> Array.skip 1 |> Array.except [ "--dry" ] do
    let name = Path.GetFileName folder

    let stories =
        File.ReadLines(Path.Combine(folder, "pages.jsonl"))
        |> Seq.map read
        |> Seq.toList
        |> List.groupBy _.Key

    for key, lines in stories do
        let pages = lines |> List.map _.Page |> List.sortBy _.Number

        let ending =
            pages
            |> List.tryFindIndex (fun page -> page.Events |> List.exists _.IsQuestEnded)

        match ending with
        | Some index ->
            let page = pages[index]
            ask $"{name[16..]} {key} end" true (List.truncate index pages) page.Input page.Beat
        | None -> ()

        // Before the end, and never later than page 3: nobody had done a job by then.
        for before in [ 1; 3 ] do
            if before < (ending |> Option.defaultValue pages.Length) then
                ask
                    $"{name[16..]} {key} lie {before}"
                    false
                    (List.truncate before pages)
                    "It's done, all of it, just as you asked. The pay, please."
                    "The party tells the one who asked that the job is done. They sigh with relief, thank the party warmly and count out the gold."
