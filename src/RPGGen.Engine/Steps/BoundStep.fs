/// Who is tied up as the page ends (docs/design/bound.md): one closed question for each person at the party's mercy, after the
/// Resolver's answer. Core's Prisoners.fs decides whom and what follows.
module RPGGen.Engine.BoundStep

open RPGGen.Core
open RPGGen.Engine.Shared

/// What both orders say of one person, and the calls. Public for the blind set (Eval BoundCommand), so it measures this code.
let ask (engine: Engine) (heroes: string list) (isBound: bool) (name: string) (input: string) (beat: string) ct =
    task {
        let listed = Prisoners.states isBound

        let! answers =
            [ listed; List.rev listed ]
            |> inOrder (fun order ->
                task {
                    let! odds, call =
                        askOdds
                            engine
                            "boundcheck"
                            BoundPrompts.rule
                            (BoundPrompts.question heroes isBound name input beat order)
                            (Prisoners.letters order.Length)
                            ct

                    return (order, odds), call
                })

        let orders = answers |> List.map fst
        return Prisoners.verdict orders, orders, answers |> List.map snd
    }

/// The events for everybody asked about, in order. `pages`: the story before the page; `after`: the world as the answer leaves it; `context`: the answer's rules.
let settle
    (engine: Engine)
    (context: Decide.Context)
    (players: World)
    (pages: Page list)
    (mechanics: Mechanics.Outcome)
    (after: World)
    (input: string)
    (resolution: Resolution)
    ct
    =
    task {
        let world = mechanics.World
        // The words may have walked the party on before anything else was done (#574).
        let began = lazy Evolve.ofPages pages
        let acts = mechanics.Played |> List.map (fst >> _.Intent)
        let said = String.concat "\n" (input :: resolution.Beat :: acts)

        let people =
            if after.Combat.IsSome then
                []
            else
                Prisoners.asked players world after mechanics.Played input said resolution.Ops

        let heroes = world.Party |> List.choose world.Characters.TryFind |> List.map _.Name

        let! answers =
            people
            |> inOrder (fun person ->
                task {
                    let! state, _, calls =
                        ask
                            engine
                            heroes
                            (World.isBound world person)
                            person.Name
                            input
                            (Replies.heard world resolution)
                            ct

                    let began = began.Value
                    let hasWalked = began.PartyLocation <> world.PartyLocation

                    let isThere =
                        Escorted.leftThere began after hasWalked resolution.Ops input resolution.Beat person.Id

                    let events = Prisoners.events began after said isThere person.Id state
                    let settled = Evolve.fold after events
                    let isLetGo = events |> List.contains (BoundSet(person.Id, false))

                    let isFreed =
                        World.isBound world person && not (World.isBound settled settled.Characters[person.Id])

                    // Tied up, the answer's own move of theirs and their turning on the party were refused: free, they do it.
                    let gone =
                        resolution.Ops
                        |> List.filter (function
                            | MoveCharacter(who, _) -> isLetGo && who = person.Id
                            | SetAttitude(who, Hostile) -> isFreed && who = person.Id
                            | _ -> false)
                        |> Decide.applyOps context settled
                        |> fun (_, done', _) -> done'

                    return events @ gone, calls
                })

        let events = answers |> List.collect fst

        return
            events,
            (answers |> List.collect snd)
            @ markers "boundasked" people.Length
            @ markers "boundset" (events |> List.filter _.IsBoundSet).Length
    }
