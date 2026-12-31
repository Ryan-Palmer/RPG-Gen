#load "../story-bugs/saved.fsx"
open RPGGen.Core
open Saved
// After the road to a land was told and taken: did the event it was told for ever come? (docs/design/act-turn-read.md). No model.
let args = fsi.CommandLineArgs |> Array.tail
let words = if args.Length > 1 then args[1].Split ',' |> List.ofArray else []

for run, story in stories args[0] do
    if words.IsEmpty || words |> List.exists run.Contains then
        let turns = turns (run, story)
        let events = turns |> List.collect (fun t -> Evolve.pageEvents t.Page |> List.map (fun e -> t, e))
        for t, e in events do
            match e with
            | WayFound(key, words, page) when words.Contains "long road" ->
                let reached = events |> List.tryPick (fun (t, e) -> match e with BeatReached(k, p) when k = key -> Some p | _ -> None)
                let arrived = turns |> List.tryFind (fun x -> x.Page.Number > page && not (World.isAbroad x.After)) |> Option.map _.Page.Number
                match arrived with
                | Some a -> printfn $"{run} {t.Story} told p{page} arrived p{a} last p{(List.last turns).Page.Number} reached {reached}"
                | None -> ()
            | _ -> ()
