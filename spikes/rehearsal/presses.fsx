// The map's button for a place near by, where no road makes the move in code (Pipeline.journeyOf): does the party get there?
//   dotnet fsi spikes/rehearsal/presses.fsx list <runs folder> <presses.json>                    no model
//   dotnet fsi spikes/rehearsal/presses.fsx play <runs folder> <presses.json> <arm> <out.jsonl>  NEEDS THE GPU: only through .run/gpu.sh
//   dotnet fsi spikes/rehearsal/presses.fsx show <out.jsonl>                                     no model
// Each press is one real turn from the last page of a saved story, with the words and `Toward` that web/src/main.ts sends.
// The DLLs are those of this checkout's `dotnet build RPGGen.slnx`: to measure a mend, run `play` from its own checkout.
#load "../refs.fsx"

open System
open System.IO
open System.Threading
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Engine.Shared
open RPGGen.Eval

type Press =
    { Id: string
      Run: string
      Scenario: string
      Seed: int
      Pages: int
      From: string
      Toward: LocationId
      Name: string
      Visited: bool
      FoeHere: bool
      Words: string }

let args = fsi.CommandLineArgs |> Array.tail
let orFail result = Result.defaultWith failwith result
let read (runs: string) (run: string) = StoryJudge.readStories (Path.Combine(runs, run)) |> orFail

/// The rehearsal's own stories: one press each. Then 20 from these older runs, one a story, each to a place of another name.
let own = [ "-rehearsal-bell"; "-rehearsal-greyhollow" ]
let older = [ "-393-play-long-new"; "-339b-clocks-s2"; "-481-night-1"; "-481-night-2"; "-481-night-3"; "-481-night-4"; "-288-head1"; "-288-head2"; "-325-dev-new" ]
let wanted = 20

/// What the map offers after these pages that no road reaches: a press is played as words.
let near (pages: Page list) =
    let world = Evolve.ofPages pages

    (Chart.ofPages pages world).Places
    |> List.filter (fun place -> place.MaySetOut && (Road.alone pages world place.Id).IsNone)

let pressOf (run: string) (story: StoryJudge.Story) (place: Chart.Place) =
    let world = Evolve.ofPages story.Pages
    let back = if place.State.IsVisited then "back " else ""

    { Id = $"{run}/{story.Scenario}/{story.Seed}"
      Run = run
      Scenario = story.Scenario
      Seed = story.Seed
      Pages = story.Pages.Length
      From = world.Locations[world.PartyLocation].Name
      Toward = place.Id
      Name = place.Name
      Visited = place.State.IsVisited
      FoeHere =
        world.Characters.Values
        |> Seq.exists (fun someone -> someone.Location = world.PartyLocation && someone.Attitude = Hostile && someone.Life = Alive)
      Words = $"We go {back}to {place.Name}." }

let list (runs: string) =
    let random = Random 2513

    let storiesOf (suffix: string) =
        let run: string = Directory.GetDirectories runs |> Array.map Path.GetFileName |> Array.filter _.EndsWith(suffix) |> Array.exactlyOne
        read runs run |> List.map (fun story -> run, story)

    let offer (run, story: StoryJudge.Story) : Press list = near story.Pages |> List.randomShuffleWith random |> List.map (pressOf run story)

    let take (taken: Press list) (offers: Press list) =
        offers
        |> List.tryFind (fun press -> not (taken |> List.exists (fun other -> other.Name = press.Name)))
        |> Option.map (fun press -> taken @ [ press ])
        |> Option.defaultValue taken

    // The Bell story's lost move is the press Ryan would make there; the others are drawn.
    let mine =
        own
        |> List.collect storiesOf
        |> List.map (fun (run: string, story: StoryJudge.Story) ->
            let offers = offer (run, story)
            if story.Scenario = "bell-curious" && story.Seed = 1 then offers |> List.filter (fun (press: Press) -> press.Name = "Fish Market") else offers)
        |> List.fold take []

    older
    |> List.collect storiesOf
    |> List.randomShuffleWith random
    |> List.fold (fun (taken: Press list) story -> if taken.Length >= mine.Length + wanted then taken else take taken (offer story)) mine

let play (runs: string) (presses: Press list) (arm: string) (out: string) =
    let engine = Shared.create (Cassette.httpClient Cassette.Live) Llm.defaults
    let mode = (ModelGuard.detect "the presses").Result
    let stories = presses |> List.map _.Run |> List.distinct |> List.map (fun run -> run, read runs run) |> Map.ofList

    for press in presses do
        let pages = (stories[press.Run] |> List.find (fun story -> story.Scenario = press.Scenario && story.Seed = press.Seed)).Pages |> List.truncate press.Pages

        let header: StoryHeader =
            { LogVersion = Store.currentLogVersion
              Id = press.Id
              Title = (Evolve.ofPages pages).Bible.Title
              Seed = Rng.scenarioSeed press.Id 1
              Created = DateTimeOffset.UnixEpoch
              Parent = None
              Style = None
              Difficulty = Some StoryDifficulty.Normal
              Follows = None }

        let sent = { PlayerTurn.first press.Words with Toward = Some press.Toward }
        let clock = Diagnostics.Stopwatch.StartNew()

        let page, said =
            try
                match (Pipeline.turnOrAsk engine header pages sent ignore CancellationToken.None).Result with
                | Ok(Written page) -> Some page, ""
                | Ok(DmAsks(question, _)) -> None, "ASKS " + question
                | Error error -> None, "ERROR " + error
            with error ->
                None, "ERROR " + error.Message

        let after = page |> Option.map (fun page -> Evolve.ofPages (pages @ [ page ]))
        let there = after |> Option.exists (fun world -> world.PartyLocation = press.Toward)
        let stands = after |> Option.map (fun world -> world.Locations[world.PartyLocation].Name) |> Option.defaultValue "?"
        File.AppendAllText(out, Json.serialize {| Arm = arm; Press = press; There = there; Stands = stands; Said = said; Page = page |} + "\n")
        printfn $"{arm} {press.Name}: there {there}, stands at {stands}, {clock.Elapsed.TotalSeconds:F1} s {said}"

    printfn $"done %A{mode}"

type Played =
    { Press: Press
      There: bool
      Stands: string
      Said: string
      Page: Page option }

match args[0] with
| "list" ->
    let presses = list args[1]
    File.WriteAllText(args[2], Json.serialize presses)
    for press in presses do printfn $"{press.From} -> {press.Name} | visited {press.Visited}, foe {press.FoeHere} | {press.Id}"
    printfn $"{presses.Length} presses"
| "play" -> play args[1] (File.ReadAllText args[2] |> Json.deserialize<Press list> |> orFail) args[3] args[4]
| _ ->
    let played = Jsonl.read<Played> args[1] |> orFail
    printfn $"{played.Length} presses, there {(played |> List.filter _.There).Length}"

    for one in played do
        printfn $"\n#### {one.Press.From} -> {one.Press.Name}: there {one.There}, stands at {one.Stands} {one.Said}"

        match one.Page with
        | Some page ->
            printfn $"plan %A{page.Actions |> List.map _.Intent}\nops {Json.serialize page.Requested}\nfight {page.Events |> List.exists _.IsFightBegan}\n{page.Narration}"
        | None -> ()
