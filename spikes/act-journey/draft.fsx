// #469 (docs/design/act-journey.md §5): each story's plan and opening page, written by the build this script sits in.
// Head and new run it from their own trees. dotnet build RPGGen.slnx, then:
// dotnet fsi spikes/act-journey/draft.fsx <seen|blind> <out.jsonl> <seconds>   (needs Gemma; stops after <seconds>)
#load "../refs.fsx"

open System
open System.IO
open System.Diagnostics
open System.Net.Http
open System.Text.Json
open System.Threading
open System.Threading.Tasks
open RPGGen.Core
open RPGGen.Engine

let private args = fsi.CommandLineArgs |> Array.skip 1
let private out = args[1]
let private limit = float args[2]
let private root = Path.Combine(__SOURCE_DIRECTORY__, "..", "..")

/// The stories, frozen before the first run. Wording: the three sample openings and one typed brief of #222. Blind:
/// `worlds.json`, 20 worlds written by a fresh agent that saw no code (coordinator, 24 December).
let private briefs = RPGGen.Eval.BriefSet.loadTyped (Path.Combine(root, "evals", "briefs", "typed.json"))

let private sample name = name, Samples.openings[name]

let private typed (index: int) =
    let item = briefs[index]

    item.Id,
    { (RPGGen.Eval.BriefSet.opening item).Value with
        Brief = Some item.Brief }

/// A written world as an opening: each hero takes the sample hero of their class for numbers and gear.
let private written (world: JsonElement) =
    let said (name: string) = world.GetProperty(name).GetString() |> Option.ofObj |> Option.defaultValue ""

    let templates =
        [ Samples.compass; Samples.drownedBell; Samples.greyhollow ] |> List.collect _.Party

    let party =
        [ for hero in world.GetProperty("Party").EnumerateArray() ->
              let told (name: string) = hero.GetProperty(name).GetString() |> Option.ofObj |> Option.defaultValue ""
              let template = templates |> List.find (fun pc -> pc.Class = told "Class")

              { template with
                  Name = told "Name"
                  Pronouns =
                    Some(
                        match told "Pronouns" with
                        | "She" -> Pronouns.She
                        | "He" -> Pronouns.He
                        | _ -> Pronouns.They
                    )
                  Concept = told "Concept"
                  Visual = told "Concept"
                  Description = told "Concept" } ]

    said "Id",
    { Samples.compass with
        Bible =
            { Samples.compass.Bible with
                Title = said "Title"
                Genre = said "Genre"
                Tone = said "Tone"
                Magic = said "Magic"
                Limits = said "Limits" }
        StartName = said "StartName"
        StartDescription = said "StartDescription"
        StartVisual = said "StartDescription"
        Party = party
        Weather = said "Weather"
        StartMinutes = world.GetProperty("Hour").GetInt32() * 60
        Brief =
            match said "Premise", said "MainQuest" with
            | "", _
            | _, "" -> None
            | premise, quest ->
                Some
                    { Premise = premise
                      MainQuest = quest
                      People = []
                      Places = []
                      Scale = StoryScale.Full } }

let private set =
    match args[0] with
    | "seen" -> [ sample "compass"; sample "bell"; sample "greyhollow"; typed 0 ]
    | _ ->
        let file = File.ReadAllText(Path.Combine(__SOURCE_DIRECTORY__, "worlds.json"))
        [ for world in JsonDocument.Parse(file).RootElement.EnumerateArray() -> written world ]

let private http = new HttpClient(Timeout = TimeSpan.FromMinutes 5.0)
let private engine = Shared.create http Llm.defaults
let private whole = Stopwatch.StartNew()

for id, spec in set do
    if whole.Elapsed.TotalSeconds < limit then
        let notes = Collections.Concurrent.ConcurrentQueue<string>()
        let real = ArcStep.writer engine

        // The plan and the opening page only: act 1's detail changes nothing that is measured here.
        let writer =
            { real with
                Noted = notes.Enqueue
                Detail = fun _ _ _ -> Task.FromResult(Error "not asked") }

        let clock = Stopwatch.StartNew()

        let page =
            (Pipeline.openingWith (Some writer) engine spec ignore CancellationToken.None).GetAwaiter().GetResult()

        let line =
            match page with
            | Error error ->
                {| Id = id
                   Error = error
                   Start = ""
                   Kept = false
                   Plan = ""
                   Acts = [||]
                   Opening = ""
                   Notes = List.ofSeq notes
                   Seconds = clock.Elapsed.TotalSeconds |}
            | Ok page ->
                let world = Evolve.fold Evolve.empty page.Events

                {| Id = id
                   Error = ""
                   Start = world.Locations[world.PartyLocation].Name
                   Kept = world.Arc.IsSome
                   Plan = world.Arc |> Option.map ArcPrompts.arcText |> Option.defaultValue ""
                   // Each turning point, with the place code holds it to ("" from a build that names none).
                   Acts =
                    match world.Arc with
                    | None -> [||]
                    | Some arc ->
                        [| for beat in arc.Beats |> List.filter _.Turn ->
                               let goal =
                                   match box beat with
                                   | _ ->
                                       beat.GetType().GetProperty("Goal")
                                       |> Option.ofObj
                                       |> Option.bind (fun property -> Option.ofObj (property.GetValue beat))
                                       |> Option.map (fun value -> value.ToString())

                               {| Act = beat.Act
                                  What = beat.What
                                  Goal = defaultArg goal "" |} |]
                   Opening = page.Narration
                   Notes = List.ofSeq notes
                   Seconds = clock.Elapsed.TotalSeconds |}

        // The goal holds a cast key; the name is read from the plan's own cast.
        File.AppendAllText(out, JsonSerializer.Serialize line + "\n")

        match page with
        | Ok page ->
            let world = Evolve.fold Evolve.empty page.Events

            File.AppendAllText(
                out + ".cast",
                JsonSerializer.Serialize
                    {| Id = id
                       Cast =
                        match world.Arc with
                        | Some arc ->
                            [| for entry in arc.Cast ->
                                   {| Key = StoryArc.castKey entry.Key
                                      Name = entry.Name
                                      Place = entry.Kind.IsCastPlace |} |]
                        | None -> [||] |}
                + "\n"
            )
        | Error _ -> ()

        printfn "%s: %.0f s (%.0f s in all)" id clock.Elapsed.TotalSeconds whole.Elapsed.TotalSeconds
    else
        printfn "%s: not run, out of time" id
