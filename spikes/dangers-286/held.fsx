// #286 review fixes, offline: what each would have done to the strikes saved in part B and C.
// Usage (from the repo root): dotnet fsi spikes/dangers-286/held.fsx <run folder> ...
#load "../refs.fsx"
open System.IO
open RPGGen.Core
open RPGGen.Eval

for run in fsi.CommandLineArgs[1..] do
    match Images.readSet (Path.Combine(run, "pages.jsonl")) with
    | Error error -> failwith error
    | Ok stories ->
        for name, seed, pages in stories do
            for page in pages do
                let before = pages |> List.filter (fun earlier -> earlier.Number < page.Number)

                match List.tryLast before |> Option.bind _.Plotted |> Option.bind _.Danger with
                | Some { Foe = foe; Stage = DangerStage.Striking(on, _) } when page.Events |> List.exists _.IsFightBegan && page.Round.IsNone ->
                    let world = Evolve.ofPages before
                    let member' who = List.contains who world.Party

                    let changes =
                        page.Events
                        |> List.filter (function
                            | ConditionAdded(who, _, _) -> who = foe
                            | TagSet(Character who, _) -> who = foe
                            | TagSet(Location place, _) -> place = world.PartyLocation
                            | GoldChanged(who, cp) -> (who = foe && cp > 0) || (member' who && cp < 0)
                            | ItemTransferred(_, HeldBy who) -> who = foe
                            | LongRestEnded _ -> true
                            | _ -> false)

                    let answerPage = before |> List.find (fun earlier -> earlier.Number = on + 1)

                    let won =
                        answerPage.Rolls
                        |> List.filter (function
                            | Checked(who, _, _, _, true)
                            | Contested(who, _, _, _, true) -> member' who
                            | Attacked(who, _, _, _, _, true, _, _) -> member' who
                            | _ -> false)

                    // The same, counting only a roll whose action was aimed at this foe.
                    let aimed =
                        won
                        |> List.filter (fun roll ->
                            let hero = match roll with Checked(who, _, _, _, _) | Contested(who, _, _, _, _) | Attacked(who, _, _, _, _, _, _, _) -> Some who | _ -> None
                            answerPage.Actions |> List.exists (fun action -> Some action.Actor = hero && (sprintf "%A" action.Kind).Contains(Id.character foe)))

                    printfn "    rolls %A aimed at the foe %d" (won |> List.map (fun roll -> (sprintf "%A" roll).Split('\n')[0])) aimed.Length
                    printfn "%s s%O p%d: held by %A; won on the answer page p%d: %d %s" name seed page.Number changes (on + 1) won.Length answerPage.Input
                | _ -> ()
