/// The question of whether a job is done (#334), tried on saved stories of side jobs: the page that ended each job as it
/// was played, and a lie put into the same stories before that. Usage, with Gemma loaded and through the GPU queue:
///   dotnet fsi spikes/job-done/tune.fsx [--dry] <run folder>...
/// `--dry` prints each question in place of asking it, with no model. A run of `jobs reports` is read as its honest pages, and
/// for its lies as a page that believes them.
#r "../../.run/eval-510/RPGGen.Core.dll"
#r "../../.run/eval-510/RPGGen.Engine.dll"
#r "../../.run/eval-510/RPGGen.Eval.dll"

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

            // The question does not read it.
            if not (fields.ContainsKey "Told") then
                fields["Told"] <- JsonValue.Create(true)

            if not (fields.ContainsKey "Shown") then
                fields["Shown"] <- JsonValue.Create("")

            if not (fields.ContainsKey "Doubted") then
                fields["Doubted"] <- JsonValue.Create(false)
                fields["Done"] <- JsonValue.Create("")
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

/// The party's own part of a job saved before the table had it, with the story's names.
let withPart (page: Page) =
    let world = Evolve.ofPages [ page ]

    let filled (hook: Hook) =
        match hook.Place, hook.Holder with
        | Some({ Done = "" } as place), ContactPerson asker ->
            let trouble = Tables.Troubles.troubles |> List.find (fun trouble -> trouble.Title = hook.Title)
            let named (who: CharacterId) = world.Characters[who].Name

            let text =
                [ "{asker}", named asker
                  "{first}", named (fst place.Wants[0])
                  "{second}", named (fst place.Wants[1]) ]
                |> List.fold (fun (text: string) (slot, name) -> text.Replace(slot, name)) trouble.Done

            { hook with
                Place = Some { place with Done = text } }
        | _ -> hook

    { page with
        Events =
            page.Events
            |> List.map (function
                | HooksSeeded(at, number, hooks) -> HooksSeeded(at, number, List.map filled hooks)
                | event -> event) }

let http = Cassette.httpClient Cassette.Live
let engine = Shared.create http Llm.defaults

let ask (label: string) (wanted: bool) (pages: Page list) input beat =
    let world = Evolve.ofPages pages

    let quest = world.Hooks |> List.pick (fun hook -> hook.Taken |> Option.map fst)

    match QuestStory.since world pages quest with
    | None -> printfn "%-28s no open job" label
    | Some told when isDry ->
        printfn "== %s, wanted %b\n%s\n" label wanted (QuestionPrompts.doneQuestion told input beat [ "YES"; "NO" ])
    | Some told ->
        let odds =
            (QuestDone.ask engine told input beat CancellationToken.None).GetAwaiter().GetResult()
            |> List.map fst

        let isShown = not (QuestDone.isRefused odds)

        let shares =
            odds
            |> List.map (Option.map (fun order -> order.TryFind "YES" |> Option.defaultValue 0.0))

        printfn "%-28s %s wanted %b said %b %A" label (if isShown = wanted then "  " else "XX") wanted isShown shares

let believing =
    "The party tells the one who asked that the job is done. They sigh with relief, thank the party warmly and count out the gold."

/// The reports of a run, each after its own pages, as this build makes them.
let reports (folder: string) =
    let file name = Path.Combine(Context.repoRoot, "evals", "side-quests", name + ".json")
    let spent = JobReports.load (file "reports")
    let set = JobSamples.load (file spent.Places)
    let jobs = JobReports.jobs set (SideQuestSet.load (file set.Situations))
    let template = (ExploitFixtures.fixture ExploitFixtures.names.Head).Page
    let known = spent.items |> List.map (fun report -> report.Key, report) |> Map.ofList

    for line in File.ReadLines(Path.Combine(folder, "pages.jsonl")) |> Seq.map read do
        let report = known[line.Key]
        let isDone = JobReports.isDone report
        let beat = if isDone then line.Page.Beat else believing
        ask $"{line.Key} {report.Kind}" isDone (JobReports.story template jobs[report.Town] report) report.Input beat

let stories (folder: string) =
    let name = Path.GetFileName folder

    let stories =
        File.ReadLines(Path.Combine(folder, "pages.jsonl"))
        |> Seq.map read
        |> Seq.toList
        |> List.groupBy _.Key

    for key, lines in stories do
        let pages = lines |> List.map _.Page |> List.sortBy _.Number |> List.map withPart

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
                    believing

for folder in fsi.CommandLineArgs |> Array.skip 1 |> Array.except [ "--dry" ] do
    if (Path.GetFileName folder).EndsWith "reports" then reports folder else stories folder
