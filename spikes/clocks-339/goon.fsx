// #339 offline (no model): every saved story can go on. Twelve quiet turn pages are added to each, with the real plot
// step after every one and a fake model that answers every question NO, then YES, and plans nothing. No clock may
// move, no beat may be pushed, and no invariant may break that held before.
// Usage, after `dotnet build RPGGen.slnx`: dotnet fsi spikes/clocks-339/goon.fsx
#load "../refs.fsx"

open System.IO
open System.Threading
open System.Threading.Tasks
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let plotter (yes: bool) : PlotStep.Plotter =
    let odds =
        if yes then
            Some(Map [ "YES", 1.0; "NO", 0.0 ])
        else
            Some(Map [ "YES", 0.0; "NO", 1.0 ])

    { Odds = fun _ _ _ _ -> Task.FromResult [ odds; odds ]
      Plan = fun _ _ _ -> Task.FromResult(Error "no model")
      Scene = fun _ _ -> Task.FromResult(Error "no model")
      Arc = None
      Looks = None }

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
                  let after = Seq.fold (fun story _ -> next (plotter yes) story) pages [ 1..12 ]
                  let world = Evolve.ofPages after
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

let results =
    Array.append runs played
    // Some runs saved a story's later page without its opening: there is no world to go on from.
    |> Array.filter (fun (_, pages) ->
        let world = Evolve.ofPages pages
        world.Locations.ContainsKey world.PartyLocation)
    |> Array.Parallel.map (fun (name, pages) -> goesOn name pages)

results |> Array.collect (fun result -> List.toArray result.Faults) |> Array.iter (printfn "%s")

printfn
    $"{results.Length} stories went on: {results |> Array.filter _.Arc |> Array.length} with an arc, {results |> Array.filter _.Clock |> Array.length} with a clock still running; {results |> Array.filter (fun result -> not result.Faults.IsEmpty) |> Array.length} with a fault"
