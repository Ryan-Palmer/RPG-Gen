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

/// The events for everybody asked about. `after`: the world as the answer leaves it. `isPressed`: the map's button, with no words of the player's to ask about.
let settle
    (engine: Engine)
    (players: World)
    (mechanics: Mechanics.Outcome)
    (after: World)
    (isPressed: bool)
    (input: string)
    (resolution: Resolution)
    ct
    =
    task {
        let world = mechanics.World

        let people =
            if isPressed || after.Combat.IsSome then
                []
            else
                let acts = mechanics.Played |> List.map (fst >> _.Intent)
                let said = String.concat "\n" (input :: resolution.Beat :: acts)
                Prisoners.asked players world mechanics.Played said resolution.Ops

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

                    return Prisoners.events world after person.Id state, calls
                })

        let events = answers |> List.collect fst

        return
            events,
            (answers |> List.collect snd)
            @ markers "boundasked" people.Length
            @ markers "boundset" events.Length
    }
