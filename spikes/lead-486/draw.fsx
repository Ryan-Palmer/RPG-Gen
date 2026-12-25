// #486 offline (no model): 30 of v2's saved plans whose act 1 turning point needs a place away from the start (`places.fsx`: 325),
// drawn by a hash with a fixed seed word, as a sheet for two blind readers (plans/reader.md). Eval runs only; a story that is
// also in the stories folder is left out.
// Usage: bash spikes/lead-486/five.sh .run/five-new draw.fsx
open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let own =
    Directory.GetFiles("I:/Repos/RPGGen/stories", "pages.jsonl", SearchOption.AllDirectories)
    |> Array.choose (fun file -> File.ReadLines file |> Seq.tryHead)
    |> Array.choose (fun line ->
        try
            Json.deserialize<Page> line |> Result.toOption |> Option.map _.Narration
        with _ ->
            None)
    |> set

let stories =
    Directory.GetDirectories "I:/Repos/RPGGen/evals/runs"
    |> Array.filter (fun run ->
        let name = Path.GetFileName run
        // Up to the count of 25 December, so that later runs do not change the draw.
        name >= "20261222" && name < "20261225" && File.Exists(Path.Combine(run, "pages.jsonl")))
    |> Array.Parallel.collect (fun run ->
        try
            match Images.readSet (Path.Combine(run, "pages.jsonl")) with
            | Ok stories -> [| for scenario, _, story in stories -> string scenario, List.ofSeq story |]
            | Error _ -> [||]
        with _ ->
            [||])
    |> Array.filter (fun (_, story) -> not story.IsEmpty && story.Head.Number = 0 && (Evolve.ofPages [ story.Head ]).Arc.IsSome)
    |> Array.distinctBy (fun (_, story) -> story.Head.Narration)

let away =
    stories
    |> Array.choose (fun (scenario, story) ->
        let world = Evolve.ofPages [ story.Head ]
        let arc = world.Arc.Value

        StoryArc.turnOf 1 arc
        |> Option.bind (fun turn ->
            turn.Needs
            |> List.tryPick (fun key -> StoryArc.tryCast key arc |> Option.filter _.Kind.IsCastPlace)
            |> Option.filter (fun entry ->
                entry.Key <> arc.Opening.Place
                && StoryArc.entityOf entry <> Some(Location world.PartyLocation))
            |> Option.map (fun entry -> scenario, story.Head, world, arc, turn, entry)))

let kept = away |> Array.filter (fun (_, page, _, _, _, _) -> not (own.Contains page.Narration))

let drawn =
    kept |> Array.sortBy (fun (_, page, _, _, _, _) -> Rng.hashText $"486-plans|{page.Narration}") |> Array.truncate 30

let folder = Path.Combine(__SOURCE_DIRECTORY__, "plans")

File.WriteAllText(
    Path.Combine(folder, "sheet.md"),
    String.concat
        "\n"
        [ for index, (_, page, world, arc, turn, entry) in Array.indexed drawn do
              let question = StoryArc.tryAct 1 arc |> Option.map _.Question |> Option.defaultValue "-"
              yield $"# PLAN {index + 1}\n"
              yield $"START: {World.placeName world world.PartyLocation}\n"
              yield $"OPENING PAGE: {page.Narration}\n"
              yield $"THE STORY: {arc.Throughline}\n"
              yield "CAST:"
              yield! arc.Cast |> List.map (fun entry -> $"- {entry.Name}: {entry.Role}")
              yield $"\nACT 1 ASKS: {question}"
              yield $"THE EVENT: {turn.What}"
              yield $"THE PLACE: {entry.Name}\n" ]
)

File.WriteAllLines(Path.Combine(folder, "key.tsv"), [ for index, (scenario, page, _, _, _, _) in Array.indexed drawn -> $"{index + 1}\t{scenario}\t{Rng.hashText page.Narration}" ])
printfn "%d openings, %d with a place away, %d after leaving out the reader's own, %d drawn from %d scenarios" stories.Length away.Length kept.Length drawn.Length (drawn |> Array.distinctBy (fun (scenario, _, _, _, _, _) -> scenario) |> Array.length)
