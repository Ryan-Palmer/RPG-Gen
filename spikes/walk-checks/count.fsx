// Lines that walk to a known place near by, nothing standing against it: who rolls, and is a waiting event told? No model.
// dotnet fsi spikes/walk-checks/count.fsx <runs folder>
#load "../story-bugs/saved.fsx"

open RPGGen.Core
open Saved

type Row =
    { IsOnly: bool
      IsFirst: bool
      Planned: bool
      TakenOff: bool
      Rolled: bool
      Offered: bool
      Given: bool }

let marked key (turn: Turn) =
    turn.Page.Timings |> Map.tryFind key |> Option.exists (fun value -> value > 0.0)

let rows =
    [ for run, story in stories fsi.CommandLineArgs[1] do
          for turn in turns (run, story) do
              match PartyMove.walkFor turn.Earlier turn.Before turn.Page.Input with
              | None -> ()
              | Some place ->
                  let kinds = turn.Page.Actions |> List.map _.Kind

                  { IsOnly = PartyMove.isOnlyGoing turn.Before turn.Page.Input place
                    IsFirst = marked "walkedfirst" turn
                    Planned = kinds |> List.exists (fun kind -> kind.IsCheck || kind.IsContest)
                    TakenOff =
                      kinds
                      |> List.exists (function
                          | NoRoll why -> why.StartsWith "on the way to a place"
                          | _ -> false)
                    Rolled = turn.Page.Rolls |> List.exists (fun roll -> roll.IsChecked || roll.IsContested)
                    Offered = marked "eventoffered" turn
                    Given = turn.Page.Events |> List.exists _.IsBeatGiven } ]

for (isOnly, isFirst), some in rows |> List.groupBy (fun row -> row.IsOnly, row.IsFirst) |> List.sort do
    let count pick = some |> List.filter pick |> List.length

    printfn
        $"""{if isOnly then "only the walk" else "walk and more"}, {if isFirst then "walk first" else "the old way"}: {some.Length} pages; rolled a check on {count _.Rolled}; code took a check off on {count _.TakenOff}; an event given to the page on {count _.Offered}, told on {count (fun row -> row.Offered && row.Given)}; given and rolled {count (fun row -> row.Offered && row.Rolled)}, told {count (fun row -> row.Offered && row.Rolled && row.Given)}"""
