// #484: each of turns.json played as one turn from its saved start, as the server plays it.
//   bash ../harmless-clubs-429/build.sh <Eval bin> ../missing-place-484/play.fsx dry <runs> <turns.json>            no model
//   ... play.fsx head|new <runs> <turns.json> <out.jsonl>        NEEDS THE GPU: only through .run/gpu.sh
//   ... play.fsx worlds <out.jsonl>                              20 worlds as the creation screen rolls them (GPU)
// "new" is the saved story with the ready opening's places added to its page 0; "head" is the story as saved. One build plays both.
open System
open System.IO
open System.Threading
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Engine.Shared
open RPGGen.Eval

type Turn =
    { Line: int
      Kind: string
      Opening: string
      Place: string
      Input: string
      Run: string
      Story: string
      Page: int }

let args = fsi.CommandLineArgs |> Array.skipWhile (fun arg -> not (arg.EndsWith "play.fsx")) |> Array.tail

let wordsOf (name: string) =
    (Slug.ofName name).Split '-' |> Array.filter ((<>) "the") |> Set.ofArray

/// The opening's places at page 0, but for one the story has made itself (a name with all of its words, or the reverse).
let withPlaces (turn: Turn) (pages: Page list) =
    let world = Evolve.ofPages pages
    let had = world.Locations.Values |> Seq.map (_.Name >> wordsOf) |> Seq.toList

    let isNew (place: Setup.NearbyPlace) =
        let words = wordsOf place.Name
        not (had |> List.exists (fun other -> Set.isSubset words other || Set.isSubset other words))

    let start = pages.Head.Events |> List.pick (function LocationCreated place -> Some place.Id | _ -> None)
    let spec = Samples.ready[turn.Opening]

    // Setup itself makes the events, so the arm is what the app will do; only its places are taken from it.
    let made =
        Setup.opening { spec with Nearby = spec.Nearby |> List.filter isNew }
        |> Result.defaultWith (failwithf "%A")
        |> List.filter (function
            | LocationCreated place -> place.Id <> start
            | ExitAdded _ -> true
            | _ -> false)

    let before = pages.Head.Events |> List.takeWhile (not << _.IsLocationCreated)
    let after = pages.Head.Events |> List.skip (before.Length + 1)
    { pages.Head with Events = before @ [ pages.Head.Events[before.Length] ] @ made @ after } :: pages.Tail

let readRun =
    let cache = Collections.Generic.Dictionary<string, StoryJudge.Story list>()
    fun runs run ->
        match cache.TryGetValue run with
        | true, stories -> stories
        | _ ->
            let stories = StoryJudge.readStories (Path.Combine(runs, run)) |> Result.defaultWith failwith
            cache[run] <- stories
            stories

let load arm runs file =
    File.ReadAllText file
    |> Json.deserialize<Turn list>
    |> Result.defaultWith failwith
    |> List.map (fun turn ->
        let story = readRun runs turn.Run |> List.find (fun story -> $"{story.Scenario}/{story.Seed}" = turn.Story)
        let pages = story.Pages |> List.filter (fun page -> page.Number < turn.Page)
        turn, (if arm = "new" then withPlaces turn pages else pages))

let names (world: World) = world.Locations.Values |> Seq.map _.Name |> Seq.toList

match args[0] with
| "dry" ->
    for (turn, head), (_, added) in List.zip (load "head" args[1] args[2]) (load "new" args[1] args[2]) do
        let before, after = Evolve.ofPages head, Evolve.ofPages added
        printfn "%d %s | %d pages, fight %b | %A -> %A | new faults %A" turn.Line turn.Place head.Length before.Combat.IsSome (names before) (names after) (Invariants.check Evolve.empty after |> List.except (Invariants.check Evolve.empty before))
| "worlds" ->
    let engine = Shared.create (Cassette.httpClient Cassette.Live) Llm.defaults
    (ModelGuard.detect "the worlds").Result |> ignore
    for number in 1..20 do
        let world = (TableCalls.rollWorld engine (TablePrompts.rollWorldUser "") CancellationToken.None).Result
        File.AppendAllText(args[1], Json.serialize world + "\n")
        printfn "%d %b" number world.IsOk
| arm ->
    let engine = Shared.create (Cassette.httpClient Cassette.Live) Llm.defaults
    let mode = (ModelGuard.detect "before the run").Result

    for turn, pages in load arm args[1] args[2] do
        let key = $"484/{turn.Line}/{turn.Run}/{turn.Story}/{turn.Page}"

        let header: StoryHeader =
            { LogVersion = Store.currentLogVersion
              Id = key
              Title = "A tale"
              Seed = Rng.scenarioSeed key 1
              Created = DateTimeOffset.UnixEpoch
              Parent = None
              Style = None
              Difficulty = None
              Follows = None }

        let before = Evolve.ofPages pages
        let clock = Diagnostics.Stopwatch.StartNew()

        let page, said =
            try
                match (Pipeline.turnOrAsk engine header pages (PlayerTurn.first turn.Input) ignore CancellationToken.None).Result with
                | Ok(Written page) -> Some page, ""
                | Ok(DmAsks(question, _)) -> None, "ASKS " + question
                | Error error -> None, "ERROR " + error
            with error ->
                None, "ERROR " + error.Message

        let after = page |> Option.map (fun page -> Evolve.ofPages (pages @ [ page ]))
        let placeOf (world: World) = world.Locations[world.PartyLocation].Name

        File.AppendAllText(
            args[3],
            Json.serialize
                {| Arm = arm
                   Turn = turn
                   Had = names before
                   From = placeOf before
                   To = after |> Option.map placeOf
                   Made = after |> Option.map (fun world -> names world |> List.except (names before)) |> Option.defaultValue []
                   Faults = after |> Option.map (Invariants.check before) |> Option.defaultValue [] |> List.map string
                   Said = said
                   Page = page |}
            + "\n"
        )

        printfn "%s %d %s %.1f s %s" arm turn.Line turn.Place clock.Elapsed.TotalSeconds (if said.StartsWith "ERROR" then said else "")

    printfn "done %A" mode
