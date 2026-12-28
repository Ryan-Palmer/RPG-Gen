/// The plan's creatures made when their sign is found (#383): after a page, code finds them (Core/Signs.fs), and the
/// creature questions of #406 say what each is by its name and role. One that is not alive, or that they cannot tell, is
/// not made.
module RPGGen.Engine.SignStep

open System.Threading.Tasks
open RPGGen.Core
open RPGGen.Engine.Shared

/// What the plan's creature is; None: nothing alive, a person, or not sure.
let being (ask: RoadStep.Ask) (entry: CastEntry) : Task<(Creatures.Kind * Creatures.Creature option) option> =
    task {
        let put: CreatureStep.Ask<unit> =
            fun agent rule question answers ->
                task {
                    let! odds = ask agent rule question answers
                    return odds, ()
                }

        // The plan writes no look for a creature: its name stands for it (CastMade).
        match! CreatureStep.kind put entry.Name entry.Role entry.Name with
        | None, _ -> return None
        | Some kind, _ ->
            let! creature, _ = CreatureStep.within put kind entry.Name entry.Role entry.Name
            return Some(kind, creature)
    }

/// The events that make them, after the last of `pages`.
let step (ask: RoadStep.Ask) (pages: Page list) : Task<Event list> =
    task {
        match Signs.toMake pages, List.tryLast pages with
        | [], _
        | _, None -> return []
        | found, Some last ->
            let! beings =
                found
                |> inOrder (fun (entry, place) ->
                    task {
                        let! being = being ask entry
                        return being |> Option.map (fun being -> entry, place, being)
                    })

            return
                beings
                |> List.choose id
                |> List.fold
                    (fun (events, world) (entry, place, (kind, creature)) ->
                        match Signs.blockFor world kind creature with
                        | None -> events, world
                        | Some block ->
                            let made = Signs.made world last.Number entry place block
                            events @ made, Evolve.fold world made)
                    ([], Evolve.ofPages pages)
                |> fst
    }
