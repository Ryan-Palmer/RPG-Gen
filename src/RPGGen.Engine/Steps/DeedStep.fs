/// The deed at an act's great moment (docs/design/deed-turns.md): after the dice and before the page is told, each hero's act is
/// asked about apart and judged by its own roll.
module RPGGen.Engine.DeedStep

open System
open RPGGen.Core
open RPGGen.Engine.Shared

/// What the acts tried come to: a deed that came off, and only when there is none, one that failed. One hero's acts stand or fall
/// together: whoever climbs up to do it and then fails at it has failed. `ask`: is this act a deed?
let met
    (ask: PlannedAction -> Threading.Tasks.Task<bool>)
    (owners: Character list)
    (tried: (PlannedAction * bool) list)
    =
    let deed (action: PlannedAction, cameOff: bool) =
        Faced.Deed(action.Actor, action.Intent, Deeds.doneTo owners action, cameOff)

    let rec first (acts: (PlannedAction * bool) list) : Threading.Tasks.Task<Faced list> =
        task {
            match acts with
            | [] -> return []
            | act :: rest ->
                let! isDeed = ask (fst act)
                if isDeed then return [ deed act ] else return! first rest
        }

    task {
        let won, lost = tried |> List.partition snd
        // Asked first of the heroes who failed at nothing: most pages end here.
        let failedToo, clear =
            won
            |> List.partition (fun (action, _) -> lost |> List.exists (fun (other, _) -> other.Actor = action.Actor))

        let! over = first clear

        if not over.IsEmpty then
            return over
        else
            let! failed = first lost

            match failed with
            | [ Faced.Deed(who, _, _, _) ] ->
                // Another hero's may still have come off.
                let! other = first (failedToo |> List.filter (fun (action, _) -> action.Actor <> who))
                return if other.IsEmpty then failed else other
            | _ -> return! first failedToo
    }

/// What this page's acts come to at the moment, with the calls. `refused`: the person asked said no, so what was only said has
/// not come off. None: nothing stands before the heroes, or nobody did anything about it.
let settle
    (engine: Engine)
    (before: World)
    (mechanics: Mechanics.Outcome)
    (pages: Page list)
    (said: string)
    (refused: bool)
    ct
    : Threading.Tasks.Task<Deeds.Verdict option * Llm.CallRecord list> =
    task {
        match Deeds.afterFight before pages with
        | Some verdict when verdict.End.IsSome -> return Some verdict, []
        | fought ->
            let already = fought |> Option.map _.Met |> Option.defaultValue []

            match Deeds.facing before with
            // A fight that has begun decides it.
            | Some facing when before.Combat.IsNone && mechanics.World.Combat.IsNone ->
                let moment = DeedPrompts.momentOf before facing
                let calls = Collections.Concurrent.ConcurrentQueue<Llm.CallRecord>()

                let ask (action: PlannedAction) =
                    task {
                        let actor =
                            World.tryCharacter action.Actor before
                            |> Option.map _.Name
                            |> Option.defaultValue "somebody"

                        let! odds, asked = SideQuestions.askDeed engine moment said actor action.Intent ct
                        asked |> List.iter calls.Enqueue
                        return Deeds.isDeed facing.IsLast odds
                    }

                let acting = mechanics.Played |> List.map (fun (action, _) -> action.Actor)

                let tried =
                    mechanics.Played
                    |> List.filter (fun (action, _) ->
                        List.contains action.Actor before.Party && not (Deeds.isHelping before acting action))
                    |> List.choose (fun (action, rolls) ->
                        Deeds.cameOff action rolls
                        |> Option.map (fun cameOff -> action, cameOff && not (refused && action.Kind.IsNoRoll)))

                let! met = met ask facing.Owners tried
                // A fight lost before this page and what they try on it are one try.
                return Deeds.verdict before pages.Length facing.Act.Number false (already @ met), List.ofSeq calls
            | _ -> return fought, []
    }
