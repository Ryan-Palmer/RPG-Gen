// What today's rules make of the saved pages: the block that each foe refused for the budget gets, and whether a refused
// blow or spell still names somebody whom the player's line does not. No model.
//   dotnet fsi spikes/real-monsters/replay.fsx <runs folder> <from, as 20261227> <report>
#load "../story-bugs/saved.fsx"

open System.IO
open RPGGen.Core

let runs, from, report = fsi.CommandLineArgs[1], fsi.CommandLineArgs[2], fsi.CommandLineArgs[3]

/// A reason names somebody known whom neither the player's line nor the act names.
let namesUnmentioned (world: World) (input: string) (intent: string) (reason: string) =
    let reason = reason.Replace($"({intent})", "")

    world.Characters.Values
    |> Seq.exists (fun person ->
        person.Kind = NonPlayer
        && reason.Contains person.Name
        && not (Cues.namesSomeone person.Name (Id.character person.Id) (input + " " + intent)))

let isAbsent (reason: string) =
    reason.Contains "is not here" || reason.Contains "is already dead" || reason.Contains "no such foe here" || reason.Contains "nobody here is its target"

let rows =
    Saved.stories runs
    |> Seq.filter (fun (run, _) -> System.String.CompareOrdinal(run, from) >= 0)
    |> Seq.collect Saved.turns
    |> Seq.distinctBy (fun turn -> turn.Page.Narration)
    |> Seq.collect (fun turn ->
        let foes =
            // `Rejected`: what the repair itself asked for, which gets no second repair.
            (turn.Page.FirstRejected |> Option.defaultValue []) @ turn.Page.Rejected
            |> List.distinctBy _.Op
            |> List.choose (fun rejection ->
                match rejection.Op with
                | CreateCharacter spec when rejection.Errors |> List.exists _.StartsWith("over the encounter budget") ->
                    // The story's difficulty is not in the page: the tier whose budget the refusal names.
                    let tier =
                        [ High; Moderate; Low ]
                        |> List.tryFind (fun tier ->
                            rejection.Errors[0].Contains $"may total {Encounter.budget tier turn.Before} XP")
                        |> Option.defaultValue Encounter.defaultTier

                    let context =
                        { Decide.unchecked (Rng.forKey 1UL turn.Page.Number "replay") with
                            Budget = Decide.budgetFor tier turn.Earlier }

                    let _, events, _ = Decide.applyOps context turn.Before [ rejection.Op ]

                    let block =
                        events
                        |> List.tryPick (function
                            | CharacterCreated made -> made.StatBlock
                            | _ -> None)
                        |> Option.defaultValue "refused"

                    let asked = defaultArg spec.StatBlock "none"
                    Some("foe", $"{asked} -> {block}")
                | _ -> None)

        let told =
            if turn.Page.Round.IsSome || turn.Before.Combat.IsSome then
                []
            else
                turn.Page.Rolls
                |> List.choose (function
                    | Refused(actor, reason) when isAbsent reason -> Some(actor, reason)
                    | _ -> None)
                |> List.choose (fun (actor, reason) ->
                    turn.Page.Actions
                    |> List.tryFind (fun act -> act.Actor = actor && not act.Kind.IsImpossible)
                    |> Option.map (fun act -> act, reason))
                |> List.map (fun (act, reason) ->
                    let after =
                        (Mechanics.run (Rng.forKey 1UL turn.Page.Number "replay") turn.Before [ act ]).Rolls
                        |> List.tryPick (function
                            | Refused(_, now) -> Some now
                            | _ -> None)
                        |> Option.defaultValue ""

                    let unmentioned = namesUnmentioned turn.Before turn.Page.Input act.Intent
                    "reason", $"named somebody unmentioned: saved {unmentioned reason}, now {unmentioned after}")

        foes @ told)
    |> List.ofSeq

let lines =
    rows |> List.countBy id |> List.sort |> List.map (fun ((kind, text), count) -> $"{count}\t{kind}\t{text}")

File.WriteAllLines(report, lines)
lines |> List.iter (printfn "%s")
