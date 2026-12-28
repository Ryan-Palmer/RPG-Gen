// Played acts that are no attack and whose words throw a weapon: is a blow refused beside them? No model.
#load "../story-bugs/saved.fsx"
open RPGGen.Core
let turns =
    Saved.stories "I:/Repos/RPGGen/evals/runs" |> Seq.filter (fun (run, _) -> run >= "20261215")
    |> Seq.collect (fun s -> try Saved.turns s with _ -> []) |> Seq.distinctBy (fun t -> t.Page.Input, t.Page.Narration)
for t in turns do
    for a in t.Page.Actions do
        if List.contains a.Actor t.Before.Party && not a.Kind.IsAttack then
            match Throws.thrown t.Before t.Before.Characters[a.Actor] a with
            | Some item ->
                let beside = t.Page.Actions |> List.filter (fun o -> o.Actor = a.Actor && o.Kind.IsAttack)
                printfn "%s %s p%d round=%b %s | %s | beside %A" t.Run t.Story t.Page.Number t.Page.Round.IsSome (a.Kind.GetType().Name) a.Intent (beside |> List.map _.Intent)
            | None -> ()
