// #400: what the Narrator was given on a saved round page, put beside the page it wrote (no model). Usage:
// It calls `RoundTurns`, so it runs only against a build from before f0ca7a1a.
//   dotnet fsi spikes/round-pages-400/causes.fsx <chosen.tsv> <fight>:<page>[,<fight>:<page>...] <out file>
// The beat is the saved one; the facts and the turns are rendered again by this build from the saved events and dice.
// The output holds a story's text, so it stays out of the repo.
#load "../refs.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let get result = match result with Ok value -> value | Error error -> failwithf "%A" error

/// The saved dice cut into turns again: a turn begins at the first roll of somebody else in the order.
let turnsOf (fight: Combat) (rolls: RollResult list) =
    let taker =
        function
        | Attacked(who, _, _, _, _, _, _, _) | Contested(who, _, _, _, _) | Unrolled who | Refused(who, _) | Skipped(who, _)
        | DeathSave(who, _, _) | Closed(who, _, _) -> Some who
        | Checked(_, SavingThrow _, _, _, _) -> None
        | Checked(who, _, _, _, _) -> Some who
        | Initiative _ -> None

    let step (turns: (CharacterId * RollResult list) list, left: CharacterId list) roll =
        match taker roll, turns with
        | Some who, _ when List.contains who left -> turns @ [ (who, [ roll ]) ], left |> List.skipWhile ((<>) who) |> List.tail
        | _, [] -> turns, left
        | _ ->
            let who, own = List.last turns
            (turns |> List.take (turns.Length - 1)) @ [ (who, own @ [ roll ]) ], left

    rolls |> List.filter (_.IsInitiative >> not) |> List.fold step ([], fight.Order |> List.map _.Id) |> fst

match fsi.CommandLineArgs |> Array.toList |> List.tail with
| [ chosen; wanted; out ] ->
    let rows = File.ReadAllLines chosen |> Array.map _.Split('\t') |> Array.map (fun cells -> cells[0], cells) |> Map.ofArray

    let text =
        wanted.Split ','
        |> Array.toList
        |> List.map (fun mark ->
            let name, number = mark.Split(':')[0], int (mark.Split(':')[1])
            let cells = rows[name]
            let pages =
                get (Images.readSet (Path.Combine("I:/Repos/RPGGen/evals/runs", cells[1], "pages.jsonl")))
                |> List.pick (fun (scenario, seed, pages) -> if scenario = cells[2] && seed = int cells[3] then Some pages else None)
            let earlier = pages |> List.filter (fun page -> page.Number < number)
            let page = pages |> List.find (fun page -> page.Number = number)
            let before = Evolve.ofPages earlier
            let events = Evolve.pageEvents page
            let after = Evolve.fold before events
            let fight =
                before.Combat
                |> Option.orElse (events |> List.tryPick (function FightBegan fight -> Some fight | _ -> None))
                |> Option.get
            let seen = PlayersView.seenOn earlier events (page.Beat + "\n" + page.Summary) after
            let facts = Slice.playersFacts seen before after (events |> List.filter (_.IsRoundBegan >> not))
            let outcome =
                { World = after; Rolls = page.Rolls; Events = events; Fallbacks = []; Turns = turnsOf fight page.Rolls }
            let shown = Mechanics.hideFallen before page.Actions [] |> fst
            let told = RoundTurns.ofRound before after shown outcome
            let ops = page.Requested |> List.map Json.serialize
            let refused = page.Rejected |> List.map (fun rejection -> Json.serialize rejection.Op)
            let bullet = List.map (fun line -> "  - " + line) >> String.concat "\n"

            $"##### {mark} ({cells[1]} {cells[2]} {cells[3]})\nPLAYER: {page.Input}\nORDERS:\n{page.Actions |> List.map _.Intent |> bullet}\nDICE:\n{Slice.rolls after page.Rolls}\nBEAT: {page.Beat}\nFACTS:\n{bullet facts}\nTURNS NOTE:\n{Prompts.roundDice after told |> bullet}\n{Prompts.downNote before after fight}\nOPS: {ops}\nREJECTED: {refused}\nPAGE:\n{page.Narration}\n")

    File.WriteAllText(out, String.concat "\n" text)
| _ -> failwith "chosen.tsv, marks, out"
