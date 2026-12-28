/// Do the player's words take every hero to the place near by that they name (#574, docs/design/swallowed-walk.md)?
module RPGGen.Engine.WalkStep

open System.Threading
open RPGGen.Core
open RPGGen.Engine.Shared

/// The question for a line about one hero, in a given order of the answers.
let question (world: World) (toward: LocationId) (input: string) (hero: Character) =
    QuestionPrompts.namedWalkQuestion
        (World.heroes world |> List.map _.Name |> Names.joinAnd)
        (World.placeName world world.PartyLocation)
        (World.placeName world toward)
        input
        hero.Name

/// The place to ask about: none where the map's button would not take them either. `world`: after the dice.
let candidate (pages: Page list) (world: World) (actions: PlannedAction list) (rolls: RollResult list) (input: string) =
    NamedWalk.toward pages world (PlayersView.seen pages "" world) input actions
    |> Option.filter (PartyMove.press pages world actions rolls >> Option.isSome)

/// The place the words surely take them all to, with the question's calls and markers.
let toward
    (engine: Engine)
    (pages: Page list)
    (world: World)
    (actions: PlannedAction list)
    (rolls: RollResult list)
    (input: string)
    (ct: CancellationToken)
    =
    match candidate pages world actions rolls input with
    | None -> System.Threading.Tasks.Task.FromResult(None, [])
    | Some place ->
        task {
            // Hero by hero, until one does not go: the party moves together, so then nobody does.
            let! answers =
                World.heroes world
                |> untilShort (List.forall NamedWalk.isSure) (fun hero ->
                    task {
                        let! orders =
                            askClosed
                                engine
                                "walkcheck"
                                QuestionPrompts.namedWalkRule
                                [ "YES"; "NO" ]
                                NamedWalk.isSure
                                (question world place input hero)
                                QuestionPrompts.yesNoOrders
                                ct

                        return List.unzip orders
                    })

            let sent = answers |> List.forall (fst >> NamedWalk.isSure)

            return
                (if sent then Some place else None),
                List.collect snd answers @ [ marker "walkasked" ] @ markers "walksent" (if sent then 1 else 0)
        }
