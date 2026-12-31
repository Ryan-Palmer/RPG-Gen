// `OneAct.withoutTalk` on the orders of every saved round page; then each changed page's round played again on 20 seeds. No model. Prints
// ids and kinds, no story text.
//   dotnet fsi spikes/shout-strike/replay.fsx <runs folder> <first run>
#load "../story-bugs/saved.fsx"

open System
open RPGGen.Core

let pages =
    [ for story in Saved.stories fsi.CommandLineArgs[1] do
          if String.CompareOrdinal(fst story, fsi.CommandLineArgs[2]) >= 0 then
              for turn in Saved.turns story do
                  if turn.Page.Round.IsSome then turn ]

/// A page that begins the fight: its foes.
let foesOf (page: Page) =
    Evolve.pageEvents page
    |> List.collect (function
        | FightBegan fight ->
            [ for one in fight.Order do
                  if one.Side = FoeSide then one.Id, one.Zone |> Option.defaultValue Close ]
        | _ -> [])

for turn in pages |> List.distinctBy (fun turn -> turn.Page.Input, turn.Page.Actions) do
    let actions = turn.Page.Actions
    let world = turn.Before
    let kept = OneAct.withoutTalk world actions

    if kept <> actions then
        for id in actions |> List.except kept |> List.map _.Actor |> List.distinct do
            let kinds = actions |> List.filter (fun one -> one.Actor = id) |> List.map (fun one -> (string one.Kind).Split(' ')[0]) |> String.concat " > "

            let acted =
                [ for seed in 1UL .. 20UL do
                      match Combat.playRoundWith None seed turn.Page.Number world (foesOf turn.Page) [] actions with
                      | None -> "no fight"
                      | Some play ->
                          let rolls = play.Outcome.Turns |> List.filter (fst >> (=) id) |> List.collect snd
                          if rolls |> List.exists _.IsRefused then "refused"
                          elif rolls |> List.exists _.IsAttacked then "strikes"
                          elif rolls |> List.exists _.IsChecked then "checks"
                          elif rolls |> List.exists _.IsClosed then "closes in"
                          else "other" ]
                |> List.countBy string

            printfn $"{turn.Run} {turn.Story} p{turn.Page.Number} {Id.character id}: {kinds}; now {acted}"

printfn $"{pages.Length} round pages"
