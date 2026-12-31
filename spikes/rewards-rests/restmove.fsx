// Rests on a page that also moves the party, and how many of them go over a measured way. No model.
#load "../story-bugs/saved.fsx"
open RPGGen.Core
let turns = Saved.stories "I:/Repos/RPGGen/evals/runs" |> Seq.collect Saved.turns |> Seq.toList
let isRest (a: PlannedAction) = a.Kind.IsTakeRest
let rests = turns |> List.filter (fun t -> t.Page.Actions |> List.exists isRest)
let moved = rests |> List.filter (fun t -> t.Before.PartyLocation <> t.After.PartyLocation)
let measured = moved |> List.filter (fun t -> not (TimeTold.marchTo t.Before t.Page.Input t.After.PartyLocation).IsEmpty)
printfn "rests %d, with a move %d, over a measured way %d" rests.Length moved.Length measured.Length
for t in measured do printfn "%d min | %s" (World.minutes t.After.Clock - World.minutes t.Before.Clock) t.Page.Input
