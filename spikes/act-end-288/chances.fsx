// #288: the pages of `live.fsx` on which nothing pointed to the turning point, with the code as built. No model. After a
// build, from the repository root: dotnet fsi spikes/act-end-288/chances.fsx <run folder>@<enough after page> ...
#load "../refs.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Eval

for argument in fsi.CommandLineArgs[1..] do
    let run, from = argument.Split('@')[0], int (argument.Split('@')[1])

    let _, _, saved =
        Images.readSet (Path.Combine(run, "pages.jsonl"))
        |> Result.defaultWith (fun error -> failwithf "%A" error)
        |> Seq.head

    let pages = List.ofSeq saved
    let worlds = pages |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty |> List.tail
    let arc = (List.last worlds).Arc.Value
    let turnPlace = StoryArc.beatsOf 1 arc |> List.find _.Turn |> StoryArc.placeOf arc

    let chances =
        [ from + 1 .. pages.Length - 1 ]
        |> List.filter (fun i -> Some worlds[i].PartyLocation <> turnPlace && WayClue.won worlds[i] pages[i].Rolls)

    let offered (world: World) (i: int) =
        WayClue.tell world (List.truncate i pages) pages[i].Rolls None
        |> Option.map (fun (events, _) ->
            events |> List.pick (function
                | WayFound(key, _, _) -> Some(key, StoryArc.tryBeat key arc |> Option.bind (StoryArc.placeOf arc))
                | _ -> None))

    // Each chance by itself, on the story as it was saved.
    let single = chances |> List.map (fun i -> offered worlds[i] i)
    let turn = single |> List.filter (Option.exists (fun (_, place) -> place = turnPlace)) |> List.length

    // Carried forward: a way told on one chance counts as told on the next, until the party stands at its place.
    let carried =
        worlds
        |> List.indexed
        |> List.fold
            (fun (found: Set<BeatKey>, told: (int * bool) list) (i, world) ->
                let stood = if i = 0 then false else worlds[i - 1].PartyLocation <> world.PartyLocation

                let found =
                    if stood then
                        found |> Set.filter (fun key -> StoryArc.tryBeat key arc |> Option.bind (StoryArc.placeOf arc) <> Some world.PartyLocation)
                    else
                        found

                if List.contains i chances then
                    match offered { world with WaysFound = Set.union world.WaysFound found } i with
                    | Some(key, place) -> found.Add key, (i, (place = turnPlace)) :: told
                    | None -> found, told
                else
                    found, told)
            (Set.empty, [])
        |> snd
        |> List.rev

    let marked =
        carried |> List.map (fun (i, isTurn) -> if isTurn then $"{i}*" else string i) |> String.concat ", "

    let any = single |> List.filter Option.isSome |> List.length
    printfn $"{(Path.GetFileName run).Substring 16}: {chances.Length} chances; by itself a way on {any}, to the turning point's place on {turn}; carried forward {carried.Length} ways on turns {marked} (* the turning point's place)"
