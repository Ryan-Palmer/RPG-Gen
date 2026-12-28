// #562: `OneAct.keepBlows` on the orders of every saved round page: marks K1 to K3; then each changed page's round played
// again on 20 seeds. No model. Prints ids, no story text.
//   dotnet fsi spikes/kept-blow-562/replay.fsx <runs folder> <first run>
#load "../story-bugs/saved.fsx"

open System
open RPGGen.Core

let pages =
    [ for story in Saved.stories fsi.CommandLineArgs[1] do
          if String.CompareOrdinal(fst story, fsi.CommandLineArgs[2]) >= 0 then
              for turn in Saved.turns story do
                  if turn.Page.Round.IsSome then turn ]

let isRefused (turn: Saved.Turn) id =
    match turn.Page.Actions |> List.filter (fun action -> action.Actor = id) with
    | first :: later -> not first.Kind.IsAttack && later |> List.exists _.Kind.IsAttack
    | [] -> false

/// What the hero's turn came to, over 20 seeds: struck at somebody, closed in, or other.
let replayed (turn: Saved.Turn) id =
    // On a page that begins the fight, its foes.
    let foes =
        Evolve.pageEvents turn.Page
        |> List.choose (function
            | FightBegan fight ->
                fight.Order
                |> List.choose (fun one -> if one.Side = FoeSide then Some(one.Id, one.Zone |> Option.defaultValue Close) else None)
                |> Some
            | _ -> None)
        |> List.concat

    [ for seed in 1UL .. 20UL do
          match Combat.playRoundWith None seed turn.Page.Number turn.Before foes [] turn.Page.Actions with
          | None -> "no fight before the page"
          | Some play ->
              let rolls = play.Outcome.Turns |> List.filter (fst >> (=) id) |> List.collect snd

              if rolls |> List.exists (function Attacked(who, _, _, _, _, _, _, _) -> who = id | _ -> false) then "strikes"
              elif rolls |> List.exists _.IsClosed then "closes in"
              elif rolls |> List.exists _.IsSkipped then "loses the turn"
              elif rolls |> List.exists _.IsRefused then "refused"
              else "other" ]
    |> List.countBy string

for turn in pages |> List.distinctBy (fun turn -> turn.Page.Input, turn.Page.Actions) do
    let kept = OneAct.keepBlows turn.Before turn.Page.Actions
    let dropped = turn.Page.Actions |> List.filter (fun action -> not (List.contains action kept)) |> List.map _.Actor

    for id in turn.Before.Party do
        if List.contains id dropped then
            let won = turn.Page.Rolls |> List.exists (function Checked(who, _, _, _, true) -> who = id | _ -> false)
            let edges = Evolve.pageEvents turn.Page |> List.filter (function EdgeWon edge -> edge.By = id | _ -> false)
            printfn $"{turn.Run} {turn.Story} p{turn.Page.Number} {Id.character id}: the blow is the act; saved check won {won}, edges {edges.Length}; now {replayed turn id}"
        elif isRefused turn id then
            printfn $"{turn.Run} {turn.Story} p{turn.Page.Number} {Id.character id}: as it was"

printfn $"{pages.Length} round pages"
