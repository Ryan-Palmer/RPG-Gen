// #587: quests that only the repair ended (the first answer left them open), and pay refused because its giver "did not act" while a
// member hands that giver the quest's thing. Saved pages, no model.
//   dotnet fsi spikes/counts-510-555/repairs.fsx [from] [to]
#load "count.fsx"
open Count
open RPGGen.Core

let ends (ops: Op list) = ops |> List.choose (function CompleteQuest(quest, _) -> Some quest | _ -> None)

let coin (turn: Turn) =
    Evolve.pageEvents turn.Page
    |> List.exists (function GoldChanged(who, gold) -> gold > 0 && List.contains who turn.Before.Party | _ -> false)

for name, turns in [ "stories", stories; "sheets", sheets ] do
    let repaired = turns |> List.filter _.Page.FirstOps.IsSome
    printfn "=== %s: %d pages, %d with a kept repair" name turns.Length repaired.Length

    for turn in turns do
        let ended = Evolve.pageEvents turn.Page |> List.choose (function QuestEnded(quest, _) -> Some quest | _ -> None)

        for quest in ended do
            let known = turn.Before.Quests.TryFind quest
            let first = turn.Page.FirstOps |> Option.exists (ends >> List.contains quest >> not)
            printfn "END | %s | repair alone %b | job %b | new %b | coin %b | GOAL %s | IN %s | FIRST %s | BEAT %s" turn.Where first (World.isJob turn.Before quest) known.IsNone (coin turn) (known |> Option.map _.Goal |> Option.defaultValue "") (one turn.Page.Input) (one $"%A{turn.Page.FirstOps}") (one turn.Page.Beat)

        for ops, rejected in [ turn.Page.FirstOps |> Option.defaultValue turn.Page.Requested, turn.Page.FirstRejected |> Option.defaultValue turn.Page.Rejected; turn.Page.Requested, turn.Page.Rejected ] do
            let isPuppet = rejected |> List.exists (fun (rejection: Rejection) -> rejection.Errors |> List.exists (fun error -> error.Contains "did not act" && error.Contains "no coin"))
            if isPuppet then
                printfn "PUPPET | %s | hands in %b | IN %s | BEAT %s" turn.Where (QuestTerms.asked turn.Before ops).IsSome (one turn.Page.Input) (one turn.Page.Beat)
