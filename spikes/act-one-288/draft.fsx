// #288: the drafting check (docs/design/act-one.md). From the same saved stories, one arm's wording drafts the act 1
// routes (on the arc as it stood when they were drafted) and a notebook plan (on the opening), through the real
// prompts, schemas and code checks. Needs LM Studio; nothing is stored as a story. The arm is the build it is run
// against, given on the command line:
//   dotnet build src/RPGGen.Eval -o .run/draft-<arm>
//   dotnet fsi --lib:.run/draft-<arm> -r:.run/draft-<arm>/<each dll> spikes/act-one-288/draft.fsx <out.jsonl> <run>...

open System
open System.IO
open System.Net.Http
open System.Text.Json
open System.Threading
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let args = fsi.CommandLineArgs |> Array.skip 1
let out = args[0]
let http = new HttpClient(Timeout = TimeSpan.FromMinutes 5.0)
let engine = Shared.create http Llm.defaults
let writer = ArcStep.writer engine
let plotter = PlotStep.plotter engine

let private emit (row: obj) =
    File.AppendAllText(out, JsonSerializer.Serialize row + "\n")

File.WriteAllText(out, "")

for run in args |> Array.skip 1 do
    match Images.readSet (Path.Combine("I:/Repos/RPGGen/evals/runs", run, "pages.jsonl")) with
    | Error error -> failwithf "%A" error
    | Ok stories ->
        for name, seed, story in stories do
            let story = List.ofSeq story
            let key = $"{run}|{name}|{seed}"

            // Routes: the page on which act 1 was detailed.
            let detailed =
                story
                |> List.tryFindIndex (fun page ->
                    StoryArc.eventsOf page
                    |> List.exists (fun event ->
                        match event with
                        | ActDetailed(1, _, _) -> true
                        | _ -> false))

            match detailed with
            | None -> printfn "%s: no act 1" key
            | Some index ->
                let pages = List.truncate (index + 1) story
                let world = Evolve.ofPages pages
                let arc = world.Arc.Value
                let beats = arc.Beats |> List.filter (fun beat -> beat.Act = 1)
                let keys = beats |> List.map (_.Key >> StoryArc.beatKey)
                let sites = arc.Cast |> List.map _.Name
                let prompt = ArcPrompts.routesUser world pages arc beats

                match (writer.Routes keys sites prompt CancellationToken.None).GetAwaiter().GetResult() with
                | Error error ->
                    printfn "%s routes: %s" key error
                    emit {| Story = key; Source = "routes"; Refused = error; Group = ""; Clues = [||] |}
                | Ok drafted ->
                    let refused =
                        match StoryArc.withRoutes arc.Cast beats drafted with
                        | Ok _ -> ""
                        | Error problems -> String.concat "; " problems

                    for entry in drafted.Beats do
                        let beat = beats |> List.tryFind (fun beat -> StoryArc.beatKey beat.Key = entry.Beat)

                        emit
                            {| Story = key
                               Source = "routes"
                               Refused = refused
                               Group = beat |> Option.map _.What |> Option.defaultValue entry.Beat
                               Clues = [| for route in entry.Routes -> {| Text = route.Text; Where = route.Via |} |] |}

            // The notebook's plan, on the opening page with an empty notebook.
            let pages = List.truncate 1 story
            let world = Evolve.ofPages pages
            let world = { world with Notebook = DmNotebook.Empty }
            let prompt = NotebookPrompts.plotUser world pages (Notebook.needs DmNotebook.Empty) None

            match (plotter.Plan world prompt CancellationToken.None).GetAwaiter().GetResult() with
            | Error error ->
                printfn "%s plan: %s" key error
                emit {| Story = key; Source = "plan"; Refused = error; Group = ""; Clues = [||] |}
            | Ok plan ->
                let siteName (site: ClueSite) =
                    match site with
                    | AtPlace place -> world.Locations.TryFind place |> Option.map _.Name |> Option.defaultValue "?"
                    | WithPerson person -> world.Characters.TryFind person |> Option.map _.Name |> Option.defaultValue "?"
                    | OnThing thing -> world.Items.TryFind thing |> Option.map _.Name |> Option.defaultValue "?"
                    | Anywhere how -> $"anywhere ({how})"

                for secret in plan.Secrets do
                    emit
                        {| Story = key
                           Source = "plan"
                           Refused = ""
                           Group = secret.Truth
                           Clues = [| for clue in secret.Clues -> {| Text = clue.Clue; Where = siteName clue.Where |} |] |}

            printfn "%s done" key
