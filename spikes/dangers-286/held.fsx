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

                    // The rules as built: was the answer page let go, was the strike held?
                    let upto = pages |> List.filter (fun earlier -> earlier.Number <= on + 1)
                    let warned = upto |> List.map (fun p -> if p.Number = on + 1 then { p with Plotted = None; Arced = None } else p)
                    let stage = Dangers.after warned (Dangers.question warned) true |> fst |> Option.map _.Stage
                    let resolved = Evolve.fold world (page.Events |> List.takeWhile (_.IsFightBegan >> not))
                    let events = page.Events |> List.takeWhile (_.IsFightBegan >> not)
                    let verdict =
                        if stage |> Option.exists _.IsOver then "LET GO on the answer page"
                        elif (Dangers.attack resolved events).IsEmpty then "HELD on the strike page"
                        else "strikes"

                    printfn "%s s%O p%d: %s | place tags counted too: %A; any won roll on p%d: %d" name seed page.Number verdict changes (on + 1) won.Length
                | _ -> ()
