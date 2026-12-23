// #390: whom the spell check refuses when two or more members are named before "cast".
// Usage: dotnet fsi spikes/story-bugs/spell-owner.fsx <runs folder>
#load "saved.fsx"

open RPGGen.Core

let mutable pages = 0
for story in Saved.stories fsi.CommandLineArgs[1] do
    for turn in Saved.turns story do
        pages <- pages + 1
        match turn.Page.Interpreted with
        | Some trace when Spellcasting.namesACast turn.Page.Input ->
            let party = turn.Before.Party
            let actors = trace.Answer |> List.map _.Actor |> List.distinct
            let after = Spellcasting.refuseUnknown turn.Before turn.Page.Input trace.Answer
            let named = party |> List.choose turn.Before.Characters.TryFind |> List.filter (fun hero -> (Spellcasting.namedAt hero turn.Page.Input).IsSome)
            if named.Length > 1 && after <> trace.Answer then
                printfn "\n%s %s p%d: %s" turn.Run turn.Story turn.Page.Number turn.Page.Input
                for before, action in List.zip trace.Answer after do
                    printfn "   %A %s | %A%s" before.Actor before.Intent before.Kind (if before <> action then "  => " + string action.Kind else "")
        | _ -> ()
printfn "\n%d pages" pages
