/// #531: the robber fights of a run, page by page: the words, the page, and what the log has of the gold and the robbers.
/// dotnet fsi spikes/ransom-531/fights.fsx <run folder>
#I "../../.run/eval-531b"
#r "FSharp.SystemTextJson.dll"
#r "FsToolkit.ErrorHandling.dll"
#r "RPGGen.Core.dll"
#r "RPGGen.Engine.dll"
#r "RPGGen.Eval.dll"

open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let run = fsi.CommandLineArgs[1]

match Jsonl.read<Scorecard.SavedPage>(Path.Combine(run, "pages.jsonl")) with
| Error error -> printfn "%s" error
| Ok saved ->
    for id, own in saved |> List.groupBy _.Scenario do
        printfn "\n=================== %s" id

        own
        |> List.map _.Page
        |> List.fold
            (fun world page ->
                let next = Evolve.fold world page.Events
                let name id = next.Characters[id].Name

                if page.Number > 0 then
                    printfn "\n--- %s page %d | player: %s\n%s" id page.Number page.Input page.Narration
                    printfn "LOG:"

                    for event in page.Events do
                        match event with
                        | GoldChanged(who, gold) -> printfn "  gold %s %+d" (name who) gold
                        | RansomAsked(who, gold) -> printfn "  asked by %s: %d" (name who) gold
                        | RansomMet _ -> printfn "  met"
                        | RansomPaid(robber, gang, shares) ->
                            printfn "  paid to %s, gang %A, %A" (name robber) (gang |> List.map name) (shares |> List.map (fun (who, gold) -> name who, gold))
                        | RansomReturned(robber, shares) -> printfn "  returned by %s %A" (name robber) (shares |> List.map snd)
                        | FoeAimed(who, aim) -> printfn "  %s wants %A" (name who) aim
                        | FightEnded how -> printfn "  fight ended: %A" how
                        | _ -> ()

                    let purses =
                        next.Characters.Values
                        |> Seq.filter (fun one -> one.Purse > 0 || one.StatBlock.IsSome)
                        |> Seq.map (fun one -> $"{one.Name} {one.Purse} ({one.Attitude}, {one.Life}, hp {one.Hp.Current})")

                    printfn "  purses: %s" (String.concat "; " purses)
                    printfn "  demand open: %A; in a fight: %b" (Ransom.stands next |> Option.map _.Sum) next.Combat.IsSome

                next)
            Evolve.empty
        |> ignore
