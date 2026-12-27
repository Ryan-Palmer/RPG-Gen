// #562: round pages where a hero has an attack among their orders and the first act is another one, or whose one act is a check with
// a blow in its words; each different line of the player once. No model. Prints story text (bots' play): never commit its output.
//   dotnet fsi spikes/kept-blow-562/count.fsx <runs folder> <first run>
#load "../story-bugs/saved.fsx"

open System
open RPGGen.Core

let runs, first = fsi.CommandLineArgs[1], fsi.CommandLineArgs[2]

let pages =
    [ for story in Saved.stories runs do
          if String.CompareOrdinal(fst story, first) >= 0 then
              for turn in Saved.turns story do
                  if turn.Page.Round.IsSome then turn ]

let ownActs (turn: Saved.Turn) id : PlannedAction list =
    turn.Page.Actions |> List.filter (fun action -> action.Actor = id && not (ActionKinds.isBonusFeature action.Kind))

let heroTurns: (Saved.Turn * CharacterId * PlannedAction list) list = [ for turn in pages do for id in turn.Before.Party -> turn, id, ownActs turn id ]

let once found = found |> List.distinctBy (fun (turn: Saved.Turn, id, _) -> turn.Page.Input, id)

/// Another act was played and the attack refused.
let beside =
    heroTurns
    |> List.filter (fun (_, _, acts) ->
        match acts with
        | played :: later -> not played.Kind.IsAttack && later |> List.exists _.Kind.IsAttack
        | [] -> false)

/// Words for a blow, to find turns to read. Not a rule.
let blow =
    Text.RegularExpressions.Regex(
        @"\b(strik\w*|swing\w*|slash\w*|stab(s|bed|bing)?|attack\w*|lung\w*|hack\w*|shoot\w*|fir(e|es|ing)|hit\w*|cut\w*|thrust\w*|smash\w*)\b",
        Text.RegularExpressions.RegexOptions.IgnoreCase
    )

/// The hero has only a check, and its own words tell of a blow.
let alone =
    heroTurns
    |> List.filter (fun (_, _, acts) ->
        match acts with
        | [ (only: PlannedAction) ] -> only.Kind.IsCheck && blow.IsMatch only.Intent
        | _ -> false)

let show title (found: (Saved.Turn * CharacterId * PlannedAction list) list) =
    printfn $"\n===== {title}: {List.length found} turns, {(once found).Length} different"

    for turn, id, acts in once found do
        printfn $"\n{turn.Run} {turn.Story} p{turn.Page.Number} {Id.character id} {turn.Before.Characters[id].Conditions |> Map.keys |> Seq.toList}"
        printfn $"  PLAYER {turn.Page.Input}"

        for order in acts do
            printfn "  ORDER %s | %s" ((sprintf "%A" order.Kind).Replace("\n", " ").Replace("  ", "")) order.Intent

let different = pages |> List.distinctBy (fun turn -> turn.Page.Input, turn.Page.Round)
printfn $"{pages.Length} round pages, {different.Length} different"
show "another act, then an attack" beside
show "only a check, with a blow in its words" alone
