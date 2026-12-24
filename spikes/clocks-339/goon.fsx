// #339 offline (no model): every different saved story can go on. Eighteen quiet turn pages are added to each, with the
// real plot step, the arc's part included, after every one, and a fake model that answers every question NO, then YES,
// and writes nothing. Counts the stories where a clock moved, a beat was pushed, or an invariant broke that held
// before. Run it on an unchanged build first: a check that finds no moved clock and no push there proves nothing.
// It prints every beat opened, pushed and reached on the added pages too, a line a story ("beats: ..."), so that two
// builds can be compared exactly.
// Usage, after `dotnet build RPGGen.slnx`: dotnet fsi spikes/clocks-339/goon.fsx [all]
// Without `all`, an even sample of 90 stories (about a minute); with it, every different story with an arc or a clock.
#load "../refs.fsx"

open System.IO
open System.Threading
open System.Threading.Tasks
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let everyStory = fsi.CommandLineArgs |> Array.contains "all"

let plotter (yes: bool) : PlotStep.Plotter =
    let odds =
        if yes then
            Some(Map [ "YES", 1.0; "NO", 0.0 ])
        else
            Some(Map [ "YES", 0.0; "NO", 1.0 ])

    { Odds = fun _ _ _ _ -> Task.FromResult [ odds; odds ]
      Plan = fun _ _ _ -> Task.FromResult(Error "no model")
      Scene = fun _ _ -> Task.FromResult(Error "no model")
      Arc =
        Some
            { Places = fun _ _ -> Task.FromResult(Error "no model")
              Spine = fun _ _ -> Task.FromResult(Error "no model")
              Detail = fun _ _ _ -> Task.FromResult(Error "no model")
              Routes = fun _ _ _ _ -> Task.FromResult(Error "no model")
              Revise = fun _ _ _ -> Task.FromResult(Error "no model")
              Nights = fun _ _ _ _ -> Task.FromResult(Error "no model")
              Hooks = None
              Odds = fun _ _ _ _ -> Task.FromResult [ odds; odds ]
              Noted = ignore }
      Looks = None
      Shops = None
      Ways = None }

/// The story with one more quiet page, and what the plot step recorded after it (as the server records it).
let next (calls: PlotStep.Plotter) (pages: Page list) : Page list =
    let last = List.last pages
    let number = last.Number + 1

    let quiet =
        { last with
            Number = number
            Input = "I look around."
            Actions = []
            Rolls = []
            Round = None
            Defaulted = None
            Requested = []
            Rejected = []
            FirstOps = None
            FirstRejected = None
            Events = []
            Beat = $"Quiet page {number}."
            Summary = $"Quiet page {number}."
            Narration = $"Nothing stirs on page {number}."
            Asides = None
            ChapterTitle = None
            Chronicle = None
            Plotted = None
            Arced = None }

    let written = pages @ [ quiet ]
    let step = (PlotStep.plotStep calls written CancellationToken.None).GetAwaiter().GetResult()

    let notebook = step.Notebook |> Option.defaultValue (Evolve.ofPages written).Notebook

    pages @ [ { quiet with Plotted = Some notebook; Arced = Some step.Arc } ]

let clocks (world: World) =
    world.Notebook.Clocks |> List.map (fun clock -> clock.Name, clock.Filled) |> Map

/// The faults of a story that goes on, and what it had to test.
let goesOn (name: string) (pages: Page list) =
    let before = Evolve.ofPages pages

    let faults =
        [ for yes in [ false; true ] do
              try
                  let after = Seq.fold (fun story _ -> next (plotter yes) story) pages [ 1..18 ]
                  let world = Evolve.ofPages after

                  let beats =
                      [ for page in List.skip pages.Length after do
                            for event in page.Arced |> Option.defaultValue [] do
                                match event with
                                | BeatOpened(key, on) -> $"opened {StoryArc.beatKey key} on {on}"
                                | BeatPushed(key, on) -> $"pushed {StoryArc.beatKey key} on {on}"
                                | BeatReached(key, on) -> $"reached {StoryArc.beatKey key} on {on}"
                                | _ -> () ]

                  if not beats.IsEmpty then
                      let answers = if yes then "YES" else "NO"
                      let line = String.concat ", " beats
                      $"beats: {name} {answers}: {line}"

                  let had = clocks before

                  for KeyValue(clock, filled) in clocks world do
                      match had.TryFind clock with
                      | Some old when old <> filled -> $"{name}: the clock moved from {old} to {filled}"
                      | _ -> ()

                  if
                      after
                      |> List.skip pages.Length
                      |> List.collect (fun page -> page.Arced |> Option.defaultValue [])
                      |> List.exists _.IsBeatPushed
                  then
                      $"{name}: a beat was pushed"

                  let old = Invariants.check before before |> Set

                  for broken in Invariants.check before world do
                      if not (old.Contains broken) then
                          $"{name}: {broken}"
              with error ->
                  $"{name}: {error.Message.Split('\n')[0]}" ]

    let clock =
        before.Notebook.Clocks |> List.exists (fun clock -> not clock.Stopped && clock.Filled < clock.Steps.Length)

    {| Faults = List.distinct faults
       Arc = before.Arc.IsSome
       Clock = clock |}

let runs =
    Directory.GetDirectories "I:/Repos/RPGGen/evals/runs"
    |> Array.sort
    |> Array.filter (fun run -> File.Exists(Path.Combine(run, "pages.jsonl")))
    |> Array.collect (fun run ->
        try
            match Images.readSet (Path.Combine(run, "pages.jsonl")) with
            | Ok stories ->
                stories
                |> List.map (fun (scenario, seed, pages) -> $"{Path.GetFileName run} {scenario}/{seed}", pages)
                |> List.toArray
            | Error _ -> [||]
        with _ ->
            [||])

let played =
    Directory.GetDirectories "I:/Repos/RPGGen/stories"
    |> Array.sort
    |> Array.choose (fun folder ->
        let name = Path.GetFileName folder

        try
            Store.load (Store.StoriesRoot "I:/Repos/RPGGen/stories") name
            |> Result.toOption
            |> Option.map (fun story -> "stories/" + name, story.Pages)
        with _ ->
            None)

/// At most `most` of them, spread evenly, so that a run takes about a minute.
let sample (most: int) (stories: (string * Page list)[]) =
    let most = if everyStory then max 1 stories.Length else most
    let step = max 1 ((stories.Length + most - 1) / most)
    stories |> Array.indexed |> Array.filter (fun (index, _) -> index % step = 0) |> Array.map snd

let different =
    Array.append runs played
    // Some runs saved a story's later page without its opening: there is no world to go on from.
    |> Array.filter (fun (_, pages) ->
        let world = Evolve.ofPages pages
        world.Locations.ContainsKey world.PartyLocation)
    // The same story is saved in several runs: known by its first pages, the longest copy.
    |> Array.groupBy (fun (_, pages) -> pages |> List.truncate 12 |> List.map _.Narration)
    |> Array.map (fun (_, copies) -> copies |> Array.maxBy (fun (_, pages: Page list) -> pages.Length))

let results =
    let arcs, others =
        different |> Array.partition (fun (_, pages) -> (Evolve.ofPages pages).Arc.IsSome)

    let clocks = others |> Array.filter (fun (_, pages) -> not (Evolve.ofPages pages).Notebook.Clocks.IsEmpty)
    printfn $"{different.Length} different stories, {arcs.Length} with an arc, {clocks.Length} more with a clock"

    Array.append (sample 60 arcs) (sample 30 clocks)
    |> Array.Parallel.map (fun (name, pages) -> goesOn name pages)

let counted (words: string) (mark: string) =
    let hit =
        results |> Array.filter (fun result -> result.Faults |> List.exists _.Contains(mark)) |> Array.length

    printfn $"{words}: {hit} stories"

counted "a clock moved" "the clock moved"
counted "a beat was pushed" "a beat was pushed"

results
|> Array.collect (fun result -> List.toArray result.Faults)
|> Array.filter (fun fault -> not (fault.Contains "the clock moved" || fault.Contains "a beat was pushed"))
|> Array.iter (fun line -> printfn "%s" (if line.StartsWith "beats: " then line else "other: " + line))

let count (held: _ -> bool) = results |> Array.filter held |> Array.length

let faulty =
    count (fun result -> result.Faults |> List.exists (fun line -> not (line.StartsWith "beats: ")))

let withArc = count _.Arc
let ticking = count _.Clock
printfn $"{results.Length} stories went on: {withArc} with an arc, {ticking} with a clock still running; {faulty} with a clock moved, a push or a fault"
