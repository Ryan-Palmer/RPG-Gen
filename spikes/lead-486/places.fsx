// #486 offline (no model): do v2's own plans name a place for act 1's turning point that a lead could point to? Read as the
// place in the turn's needs or its routes, right after page 0's arc. Saved stories since 22 December, one for each opening.
// Usage: bash spikes/lead-486/five.sh .run/five-new places.fsx
open System.IO
open RPGGen.Core
open RPGGen.Eval

let stories =
    Directory.GetDirectories "I:/Repos/RPGGen/evals/runs"
    |> Array.filter (fun run -> Path.GetFileName run >= "20261222" && File.Exists(Path.Combine(run, "pages.jsonl")))
    |> Array.Parallel.collect (fun run ->
        try
            match Images.readSet (Path.Combine(run, "pages.jsonl")) with
            | Ok stories -> [| for _, _, story in stories -> List.ofSeq story |]
            | Error _ -> [||]
        with _ ->
            [||])
    |> Array.filter (fun story -> not story.IsEmpty && story.Head.Number = 0 && (Evolve.ofPages [ story.Head ]).Arc.IsSome)
    |> Array.distinctBy _.Head.Narration

let place (keys: Arc -> Beat -> CastKey list) (story: Page list) =
    let world = Evolve.ofPages [ story.Head ]
    let arc = world.Arc.Value

    match StoryArc.turnOf 1 arc with
    | None -> "no turning point"
    | Some turn ->
        match keys arc turn |> List.tryPick (fun key -> StoryArc.tryCast key arc |> Option.filter _.Kind.IsCastPlace) with
        | None -> "names no place"
        | Some entry when entry.Key = arc.Opening.Place -> "the start itself"
        | Some entry ->
            match StoryArc.entityOf entry with
            | Some(Location at) when at = world.PartyLocation -> "the start itself"
            | Some _ -> "elsewhere, made"
            | None -> "elsewhere, not made yet"

let show title keys =
    printfn "%s" title
    stories |> Array.countBy (place keys) |> Array.sortByDescending snd |> Array.iter (fun (what, count) -> printfn "  %4d %s" count what)

printfn "%d stories" stories.Length
show "the turn's needs" (fun _ turn -> turn.Needs)
show "its needs, then its routes" (fun _ turn -> turn.Needs @ (turn.Routes |> List.choose _.Via))
