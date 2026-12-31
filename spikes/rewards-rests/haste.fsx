// Walks over a measured way, and how many of them the words call hurried; refusals as too dear beside coin gained. No model.
#load "../story-bugs/saved.fsx"
open RPGGen.Core
open System.Text.RegularExpressions
let haste = Regex(@"\b(?:hurr(?:y|ies|ying)|as fast as|quickly|make haste|hasten\w*|at a run|run|rush\w*|race|races|forced march)\b", RegexOptions.IgnoreCase)
let all = Saved.stories "I:/Repos/RPGGen/evals/runs" |> Seq.collect Saved.turns |> Seq.toList
let walks =
    all |> List.filter (fun t ->
        t.Before.Combat.IsNone && t.Before.PartyLocation <> t.After.PartyLocation
        && not (TimeTold.marchTo t.Before t.Page.Input t.After.PartyLocation).IsEmpty)
let fast = walks |> List.filter (fun t -> haste.IsMatch t.Page.Input)
printfn "turns %d, walks over measured ways %d, in haste %d" all.Length walks.Length fast.Length
fast |> List.countBy (fun t -> t.Page.Input) |> List.iter (fun (i,n) -> printfn "%d %s" n i)
let money = 
  all |> List.filter (fun t ->
    let ev = Evolve.pageEvents t.Page
    ev |> List.exists (function GoldChanged(w,g) -> g>0 && List.contains w t.Before.Party | _ -> false)
    && t.Page.Rejected |> List.exists (fun r -> r.Op.IsCreateItem && Gifts.isTooDear r.Errors))
printfn "too dear beside gained coin %d" money.Length
