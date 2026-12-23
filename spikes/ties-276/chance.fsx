// #276, offline: in how many stories, and on how many pages, somebody beside the party could have a tie to somebody who
// is not there. No model. Three rules for who the other person may be. Groups are not left out (code cannot tell yet), so
// every count is a ceiling.
// Usage: dotnet fsi spikes/ties-276/chance.fsx <run folder> ...
#load "../refs.fsx"

open RPGGen.Core
open RPGGen.Eval

let runs = fsi.CommandLineArgs |> Array.skip 1 |> Array.toList

for run in runs do
    match Images.readSet (System.IO.Path.Combine(run, "pages.jsonl")) with
    | Error error -> printfn $"{run}: {error}"
    | Ok stories ->
        // For each turn page: the other people each rule allows.
        let rows =
            [ for _, _, pages in stories do
                  let worlds =
                      pages |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty

                  // Everybody who has stood beside the party, page by page.
                  let beside (world: World) =
                      World.present world
                      |> List.filter (fun person -> person.Kind = NonPlayer && person.Life = Alive)

                  let known =
                      worlds |> List.scan (fun met world -> met + (beside world |> List.map _.Id |> Set.ofList)) Set.empty |> List.tail

                  yield
                      [ for page, (world, met) in List.zip pages (List.truncate pages.Length (List.zip worlds known)) do
                            if page.Number > 0 && page.Round.IsNone then
                                let here =
                                    beside world
                                    |> List.filter (fun person ->
                                        person.Attitude <> Hostile && (person.StatBlock.IsNone || person.StatBlock = Some "commoner"))

                                let entries: CastEntry list = world.Arc |> Option.map _.Cast |> Option.defaultValue []
                                let beats = world.Arc |> Option.map _.Beats |> Option.defaultValue []

                                let owner (entry: CastEntry) =
                                    world.Arc
                                    |> Option.exists (fun arc -> arc.Acts |> List.exists (fun act -> act.Front.Owner = Some entry.Key))

                                let entryOf (person: Character) =
                                    entries |> List.tryFind (fun entry -> StoryArc.entityOf entry = Some(EntityRef.Character person.Id))

                                let unmet = entries |> List.filter (fun entry -> entry.Kind.IsCastPerson && entry.Bound.IsNone)

                                let apart (person: Character) (other: CastEntry) =
                                    match entryOf person with
                                    | None -> true
                                    | Some entry ->
                                        not (beats |> List.exists (fun beat ->
                                            List.contains entry.Key beat.Needs && List.contains other.Key beat.Needs))

                                let some test = here |> List.exists test

                                let tied = here |> List.exists (fun person -> Asked.canTalk person && not (Ties.others world person).IsEmpty)

                                yield
                                    (not here.IsEmpty,
                                     some (fun person -> unmet |> List.exists (apart person)),
                                     some (fun person -> unmet |> List.exists (fun other -> not (owner other) && apart person other)),
                                     some (fun person ->
                                         met |> Set.exists (fun id ->
                                             world.Characters.TryFind id
                                             |> Option.exists (fun other ->
                                                 other.Life = Alive && other.Kind = NonPlayer && other.Location <> person.Location))),
                                     tied) ] ]

        let line name pick =
            let counts = rows |> List.map (List.filter pick >> List.length)
            printfn $"  {name}: {List.sum counts} pages, {counts |> List.filter (fun count -> count > 0) |> List.length} stories, {counts |> List.filter (fun count -> count >= 3) |> List.length} with 3 pages or more"

        printfn $"{System.IO.Path.GetFileName run}: stories {rows.Length}, turn pages {rows |> List.sumBy _.Length}"
        line "somebody who can talk is here" (fun (a, _, _, _, _) -> a)
        line "and an unmet cast person" (fun (_, a, _, _, _) -> a)
        line "who owns no front" (fun (_, _, a, _, _) -> a)
        line "or a person met before, elsewhere" (fun (_, _, _, a, _) -> a)
        line "the rule (Ties.others)" (fun (_, _, _, _, a) -> a)
