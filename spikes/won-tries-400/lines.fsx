// #400: code's lines for the tries of saved fights, to read in a row (no model). The result of a won try that the dice gave
// nothing comes from the tuning run's answers. The output holds stories' text: keep it out of the repo. After a build:
//   dotnet fsi spikes/won-tries-400/lines.fsx <run>[,<run>] <outcomes.jsonl of a won-tries run>
#load "../refs.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let runs, answersFile =
    match fsi.CommandLineArgs |> Array.toList |> List.tail with
    | [ runs; file ] -> runs.Split ',' |> Array.toList, file
    | _ -> failwith "runs, outcomes"

let given =
    File.ReadAllLines answersFile
    |> Array.choose (fun line ->
        match Json.deserialize<WonTriesSet.Outcome> line with
        | Ok outcome when outcome.Repeat = 1 -> Some(outcome.Item.Intent, outcome.Given)
        | _ -> None)
    |> Map.ofArray

for run in runs do
    match Images.readSet (Path.Combine("I:/Repos/RPGGen/evals/runs", run, "pages.jsonl")) with
    | Error error -> printfn "%A" error
    | Ok stories ->
        for scenario, _, pages in stories do
            let worlds = pages |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty

            for (before, after), page in List.zip (List.pairwise worlds) pages do
                match before.Combat |> Option.orElse after.Combat with
                | Some fight when page.Round.IsSome ->
                    let lines =
                        before.Party
                        |> List.choose (fun who ->
                            let turn: RoundTurns.Told =
                                { Id = TurnId(Id.character who)
                                  Who = who
                                  Orders = page.Actions |> List.filter (fun act -> act.Actor = who)
                                  Rolls =
                                    page.Rolls
                                    |> List.filter (function
                                        | Checked(actor, _, _, _, _)
                                        | Contested(actor, _, _, _, _) -> actor = who
                                        | _ -> false)
                                  Said = None }

                            TryLines.ofTurn after turn
                            |> Option.map (fun made ->
                                let byId (text: string) =
                                    let name = text.Substring(text.IndexOf ' ' + 1)
                                    let person = after.Characters.Values |> Seq.tryFind (fun one -> one.Name = name) |> Option.map _.Id
                                    let thing = after.Items.Values |> Seq.tryFind (fun one -> one.Name = name) |> Option.map _.Id

                                    match WonTriesSet.gainOf text with
                                    | Some(WonTries.Sees _) -> person |> Option.map WonTries.Sees
                                    | Some(WonTries.Bound _) -> person |> Option.map WonTries.Bound
                                    | Some(WonTries.Beside _) -> person |> Option.map WonTries.Beside
                                    | Some(WonTries.InHand _) -> thing |> Option.map WonTries.InHand
                                    | other -> other

                                let result =
                                    // In play an act at a foe has an answer from before the dice; unclear odds hinder it.
                                    let answer =
                                        Edges.asked None before (Edges.foes before fight) made.Order
                                        |> Option.map (fun (_, foe) -> EdgeAnswer(foe.Id, Hinder))

                                    let during = { after with Combat = Some { fight with Round = page.Round.Value } }
                                    TryLines.known during page.Events answer made
                                    |> Option.orElseWith (fun () ->
                                        given.TryFind made.Order.Intent |> Option.bind byId |> Option.map (TryLines.gained after who))

                                result
                                |> Option.map (Prompts.tryLine { after with Combat = Some { fight with Round = page.Round.Value } } turn made)
                                |> Option.defaultValue $"(the Resolver's: {made.Order.Intent})"))

                    let losses = TryLines.losses before after fight page.Events

                    for line in lines do
                        printfn "%s p%d  %s" scenario page.Number line

                    for line in losses do
                        printfn "%s p%d  -- %s" scenario page.Number line
                | _ -> ()
