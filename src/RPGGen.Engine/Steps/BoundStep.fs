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

/// The events for everybody asked about, in order. `after`: the world as the answer leaves it; `context`: the answer's rules.
let settle
    (engine: Engine)
    (context: Decide.Context)
    (players: World)
    (mechanics: Mechanics.Outcome)
    (after: World)
    (input: string)
    (resolution: Resolution)
    ct
    =
    task {
        let world = mechanics.World
        let acts = mechanics.Played |> List.map (fst >> _.Intent)
        let said = String.concat "\n" (input :: resolution.Beat :: acts)

        let people =
            if after.Combat.IsSome then
                []
            else
                Prisoners.asked players world mechanics.Played input said resolution.Ops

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

                    let isThere = Escorted.leftThere world after resolution.Ops input resolution.Beat person.Id
                    let events = Prisoners.events world after said isThere person.Id state

                    // Tied up, the answer's own move of theirs was refused: free, they go.
                    let gone =
                        if events |> List.contains (BoundSet(person.Id, false)) then
                            resolution.Ops
                            |> List.filter (function
                                | MoveCharacter(who, _) -> who = person.Id
                                | _ -> false)
                            |> Decide.applyOps context (Evolve.fold after events)
                            |> fun (_, moved, _) -> moved
                        else
                            []

                    return events @ gone, calls
                })

        let events = answers |> List.collect fst

        return
            events,
            (answers |> List.collect snd)
            @ markers "boundasked" people.Length
            @ markers "boundset" (events |> List.filter _.IsBoundSet).Length
    }
