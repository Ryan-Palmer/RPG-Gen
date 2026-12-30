// #555: the pages where another gains and no hero pays, whole. No model.   dotnet fsi spikes/counts-510-555/purses.fsx
#load "count.fsx"
open Count
open RPGGen.Core

for turn in stories @ sheets do
    let events = Evolve.pageEvents turn.Page
    let party = turn.Before.Party
    let gains = events |> List.exists (function GoldChanged(who, gold) -> gold > 0 && not (List.contains who party) | _ -> false)
    let paid = events |> List.exists (function GoldChanged(who, gold) -> gold <= 0 && List.contains who party | _ -> false)

    if gains && not paid then
        printfn "\n##### %s\nINPUT %s\nBEAT %s\nPAGE %s\nORDERS %A\nFIRST %A\nREFUSED %A\nEVENTS %A" turn.Where turn.Page.Input turn.Page.Beat turn.Page.Narration turn.Page.Requested turn.Page.FirstOps (turn.Page.Rejected) events
        printfn "PURSES %A" (World.present turn.Before |> List.map (fun who -> who.Name, who.Purse))
