// #137, offline what-if: the new schema no longer offers the party's own place to MoveParty; where the party's place
// is the only one, the enum is just "new" (the place created earlier in the answer). So a saved first answer whose
// MoveParty named the party's place is replayed with "new" in its stead (the nearest thing the grammar now allows),
// through this build's Mechanics.shapeMoves and Decide, beside the same answer as saved.
// Approximate: no mechanics events, page time or dice; the model would not write the same answer under the new schema.
// Usage, after `dotnet build RPGGen.slnx`:
//   dotnet fsi spikes/phase6/new_place_replay.fsx resolver <Resolver run folder> [...]
//   dotnet fsi spikes/phase6/new_place_replay.fsx dev <story run folder> [...]
#load "../refs.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let context: Decide.Ctx =
    { Rng = Rng.fixedRolls [ 10 ]
      AttackedThisPage = Set.empty
      MayStopFighting = Set.empty }

/// The answer as the new schema would have to write it: MoveParty to the party's place becomes MoveParty "new".
let rewrite (world: World) (ops: Op list) =
    ops
    |> List.map (function
        | MoveParty(NextPlace text) when LocationId text = world.PartyLocation -> MoveParty(NextPlace NextPlace.created)
        | other -> other)

/// Whether the answer moves the party, applied with this build's code.
let moves (world: World) (ops: Op list) =
    let shaped, _ = Mechanics.shapeMoves world ops
    let _, events, rejected = Decide.applyOps context world shaped
    events |> List.exists _.IsPartyMoved, rejected.Length

let resolverRun (folder: string) =
    // Only the item and the first answer: older runs lack fields today's Outcome requires (SlipDropped, 9 Dec).
    let outcomes =
        File.ReadAllLines(Path.Combine(folder, "outcomes.jsonl"))
        |> Array.toList
        |> List.choose (fun line ->
            use document = System.Text.Json.JsonDocument.Parse line
            let root = document.RootElement

            match root.TryGetProperty "FirstOps", root.TryGetProperty "Item", root.TryGetProperty "Results" with
            | (true, firstOps), (true, item), (true, results) ->
                // The stored score of the label as the run kept it (after any repair).
                let stored =
                    results.EnumerateArray()
                    |> Seq.exists (fun pair -> pair[0].GetString() = "moved" && pair[1].GetBoolean())

                match Json.deserialize<Op list>(firstOps.GetRawText()), Json.deserialize<ResolverSet.Item>(item.GetRawText()) with
                | Ok ops, Ok item -> Some {| Item = item; FirstOps = ops; StoredMoved = stored |}
                | _ -> None
            | _ -> None)

    let rows =
        outcomes
        |> List.choose (fun outcome ->
            let movedLabel = outcome.Item.Labels |> List.contains "moved"
            let stayLabel = outcome.Item.Labels |> List.contains "not-moved"

            if movedLabel || stayLabel then
                let world = Fixtures.world outcome.Item.Fixture
                let before, _ = moves world outcome.FirstOps
                let after, _ = moves world (rewrite world outcome.FirstOps)
                let right moved = if movedLabel then moved else not moved
                Some(outcome.Item.Input, right before, right after, outcome.StoredMoved)
            else
                None)

    printfn "%s: %d answers read, %d with a move label" (Path.GetFileName(Path.TrimEndingDirectorySeparator folder)) outcomes.Length rows.Length

    for input, group in rows |> List.groupBy (fun (input, _, _, _) -> input) do
        let count pick = group |> List.filter pick |> List.length
        let before, after = count (fun (_, right, _, _) -> right), count (fun (_, _, right, _) -> right)

        if before <> after then
            printfn "  %d/%d -> %d/%d  %s" before group.Length after group.Length input

    rows

let devRun (folder: string) =
    let stories =
        File.ReadAllLines(Path.Combine(folder, "pages.jsonl"))
        |> Array.toList
        |> List.map (fun line ->
            match Json.deserialize<Runner.SavedPage> line with
            | Ok saved -> saved
            | Error error -> failwith error)
        |> List.groupBy (fun saved -> saved.Scenario, saved.Seed)

    printfn "%s" (Path.GetFileName(Path.TrimEndingDirectorySeparator folder))

    let changed =
        stories
        |> List.collect (fun ((scenario, seed), saved) ->
            let pages = saved |> List.map _.Page

            let worlds =
                pages |> List.scan (fun world page -> Evolve.fold world page.Events) Evolve.empty |> List.tail

            [ for index in 1 .. pages.Length - 1 do
                  let page = pages[index]

                  if page.Round.IsNone then
                      let world = worlds[index - 1]
                      let ops = page.FirstOps |> Option.defaultValue page.Requested
                      let rewritten = rewrite world ops

                      if rewritten <> ops then
                          let before, rejectedBefore = moves world ops
                          let after, rejectedAfter = moves world rewritten
                          // The grammar's other way out: each place it now offers instead of the party's own.
                          let others = (Schema.Ids.ofWorld world).NextPlaces

                          let accepted =
                              others
                              |> List.filter (fun other ->
                                  let instead =
                                      ops
                                      |> List.map (function
                                          | MoveParty(NextPlace text) when LocationId text = world.PartyLocation ->
                                              MoveParty(NextPlace other)
                                          | op -> op)

                                  moves world instead = (true, 0))

                          yield scenario, seed, index, before, after, rejectedBefore, rejectedAfter, others, accepted, page ])

    for scenario, seed, index, before, after, rejectedBefore, rejectedAfter, others, accepted, page in changed do
        printfn
            "  %s s%d p%d: moves %b -> %b, rejected %d -> %d; enum %A; another place accepted: %A; beat: %s"
            scenario
            seed
            index
            before
            after
            rejectedBefore
            rejectedAfter
            (others @ [ NextPlace.created ])
            accepted
            (page.Beat.Substring(0, min 140 page.Beat.Length))

    printfn
        "  answers where another offered place would be accepted (a silent wrong move if the beat stays): %d"
        (changed |> List.filter (fun (_, _, _, _, _, _, _, _, accepted, _) -> not accepted.IsEmpty) |> List.length)

    printfn "  answers with a MoveParty to the party's place: %d" changed.Length

match fsi.CommandLineArgs |> Array.toList |> List.tail with
| "resolver" :: folders ->
    let rows = folders |> List.collect resolverRun
    let count pick = rows |> List.filter pick |> List.length
    printfn "moved/not-moved labels right: saved %d/%d, with \"new\" %d/%d" (count (fun (_, right, _, _) -> right)) rows.Length (count (fun (_, _, right, _) -> right)) rows.Length

    for input, group in rows |> List.groupBy (fun (input, _, _, _) -> input) do
        let right pick = group |> List.filter pick |> List.length
        printfn
            "  first answers %d/%d -> %d/%d; stored 'moved' (after repairs) %d/%d  %s"
            (right (fun (_, before, _, _) -> before))
            group.Length
            (right (fun (_, _, after, _) -> after))
            group.Length
            (right (fun (_, _, _, stored) -> stored))
            group.Length
            input
| "dev" :: folders -> folders |> List.iter devRun
| _ -> printfn "usage: new_place_replay.fsx resolver|dev <run folder> [...]"
