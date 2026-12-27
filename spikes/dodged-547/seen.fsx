#load "../story-bugs/saved.fsx"
open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

// #547: writes evals/dodges/seen.json from labels.tsv, each wording once, with its check and its foe as play finds them.
let labelled =
    File.ReadAllLines "spikes/dodged-547/labels.tsv"
    |> Array.skip 1
    |> Array.map (fun line -> let cells = line.Split '\t' in cells[5], cells[4])
    |> Array.distinctBy (fst >> _.ToLowerInvariant())

let turns =
    Saved.stories "I:/Repos/RPGGen/evals/runs" |> Seq.filter (fun (run, _) -> run >= "20261222") |> Seq.collect Saved.turns |> Seq.toList

let wordOf check = DodgeSet.checks |> List.tryFind (snd >> (=) check) |> Option.map fst

let items =
    labelled
    |> Array.mapi (fun index (intent, label) ->
        turns
        |> List.tryPick (fun turn ->
            turn.Page.Actions
            |> List.tryFind (fun action -> action.Intent = intent && turn.Page.Round.IsSome)
            |> Option.bind (fun action ->
                let after = Evolve.fold turn.Before (Evolve.pageEvents turn.Page)
                let foes = turn.Page.Rolls |> List.choose (function Attacked(who, target, _, _, _, _, _, _) when not (List.contains who turn.Before.Party) -> Some who | Attacked(who, target, _, _, _, _, _, _) when not (List.contains target turn.Before.Party) -> Some target | _ -> None)
                let foe =
                    match action.Kind with
                    | Contest(_, opponent, _) -> Some opponent
                    | _ -> Edges.aimedAt after (List.distinct foes) action
                match action.Kind with
                | Check(_, check, _, _, _) | Contest(check, _, _) ->
                    wordOf check |> Option.map (fun check -> (
                        { Id = $"seen-{index + 1:D2}"
                          Actor = after.Characters[action.Actor].Name
                          Foe = foe |> Option.bind after.Characters.TryFind |> Option.map _.Name |> Option.defaultValue "Guard"
                          Check = check
                          Intent = intent
                          Label = (match label with "DODGE" | "OFF" -> "CLEAR" | "DODGE+" -> "SECOND" | _ -> "OTHER") }: EdgesSet.Item))
                | _ -> None)))
    |> Array.choose id

File.WriteAllText("evals/dodges/seen.json", System.Text.Json.JsonSerializer.Serialize(List.ofArray items, System.Text.Json.JsonSerializerOptions(WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping)))
printfn "%d of %d: %A" items.Length labelled.Length (items |> Array.countBy _.Label)
