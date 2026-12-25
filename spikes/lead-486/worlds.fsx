// #486 offline (no model): the counts of places.fsx, draw.fsx and heal.fsx by world, since the saved stories tell a few worlds
// many times. A world is its title and the name of its start. Titles are ours (the samples and the eval's own openings).
// Usage: bash spikes/lead-486/five.sh .run/five-new worlds.fsx
open System.IO
open RPGGen.Core
open RPGGen.Eval

let answers =
    [ for reader in 1..2 ->
          File.ReadAllLines(Path.Combine(__SOURCE_DIRECTORY__, "plans", $"reader-{reader}.tsv"))
          |> Array.map (fun line -> let fields = line.Split '\t' in int fields[0], fields[1])
          |> Map.ofArray ]

let drawn =
    File.ReadAllLines(Path.Combine(__SOURCE_DIRECTORY__, "plans", "key.tsv"))
    |> Array.map (fun line -> let fields = line.Split '\t' in fields[2], int fields[0])
    |> Map.ofArray

let runs =
    Directory.GetDirectories "I:/Repos/RPGGen/evals/runs"
    |> Array.filter (fun run -> File.Exists(Path.Combine(run, "pages.jsonl")))
    |> Array.Parallel.collect (fun run ->
        try
            match Images.readSet (Path.Combine(run, "pages.jsonl")) with
            | Ok stories -> [| for _, _, story in stories -> Path.GetFileName run, List.ofSeq story |]
            | Error _ -> [||]
        with _ ->
            [||])
    |> Array.filter (fun (_, story) -> not story.IsEmpty && story.Head.Number = 0)

let world (story: Page list) =
    let world = Evolve.ofPages [ story.Head ]
    $"{world.Bible.Title} / {World.placeName world world.PartyLocation}"

let away (story: Page list) =
    let world = Evolve.ofPages [ story.Head ]
    let arc = world.Arc.Value

    StoryArc.turnOf 1 arc
    |> Option.bind (fun turn -> turn.Needs |> List.tryPick (fun key -> StoryArc.tryCast key arc |> Option.filter _.Kind.IsCastPlace))
    |> Option.exists (fun entry -> entry.Key <> arc.Opening.Place && StoryArc.entityOf entry <> Some(Location world.PartyLocation))

let openings =
    runs
    |> Array.filter (fun (run, story) -> run >= "20261222" && (Evolve.ofPages [ story.Head ]).Arc.IsSome)
    |> Array.map snd
    |> Array.distinctBy _.Head.Narration

printfn "%d openings; world: openings, place away; drawn, both readers PLACE" openings.Length

for name, stories in openings |> Array.groupBy world |> Array.sortByDescending (snd >> Array.length) do
    let numbers = stories |> Array.choose (fun story -> drawn.TryFind(string (Rng.hashText story.Head.Narration)))
    let agreed = numbers |> Array.filter (fun number -> answers |> List.forall (fun reader -> reader[number] = "PLACE"))
    printfn "  %4d %4d; %2d %2d  %s" stories.Length (stories |> Array.filter away |> Array.length) numbers.Length agreed.Length name

let long =
    runs
    |> Array.map snd
    |> Array.filter (fun story -> (Evolve.ofPages story).Arc.IsSome && (story |> List.filter (fun page -> page.Number > 0 && page.Round.IsNone)).Length >= 6)
    |> Array.distinctBy _.Head.Narration

printfn "\nstories of 6 turn pages or more, one for each opening text: %d; by world:" long.Length
long |> Array.countBy world |> Array.sortByDescending snd |> Array.iter (fun (name, count) -> printfn "  %4d %s" count name)
