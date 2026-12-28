/// #566: pages with no fight on where the player gives gold to somebody hostile. What the log has of it. No model.
/// dotnet fsi spikes/paid-early-566/count.fsx <first run stamp>
#load "../story-bugs/saved.fsx"

open System
open System.Text.RegularExpressions
open RPGGen.Core

let first = fsi.CommandLineArgs |> Array.tryItem 1 |> Option.defaultValue "20261224"

let giving =
    Regex(@"\b(?:pay|pays|paid|give|gives|hand|hands|toss|tosses|throw|throws|fling|flings|drop|drops|count|counts|offer|offers|slide|slides)\b", RegexOptions.IgnoreCase)

let gold = Regex(@"\b(?:gold|coins?|purse|money|silver|toll|bribe|pouch)\b", RegexOptions.IgnoreCase)
let bare = Regex(@"\b(?:pay|pays|bribe|bribes)\s+(?:them|him|her|off|the)\b", RegexOptions.IgnoreCase)

let pages =
    Saved.stories "I:/Repos/RPGGen/evals/runs"
    |> Seq.filter (fun (run, _) -> String.CompareOrdinal(run, first) >= 0)
    |> Seq.collect Saved.turns
    |> Seq.distinctBy (fun turn -> turn.Page.Input, turn.Page.Narration)
    |> List.ofSeq

let hostile (world: World) =
    world.Characters.Values
    |> Seq.filter (fun one ->
        one.Kind = NonPlayer && one.Attitude = Hostile && one.Life = Alive && one.Location = world.PartyLocation)
    |> List.ofSeq

let quiet = pages |> List.filter (fun turn -> turn.Before.Combat.IsNone && not (hostile turn.Before).IsEmpty)

let words =
    quiet
    |> List.filter (fun turn ->
        let input = turn.Page.Input
        (giving.IsMatch input && gold.IsMatch input) || bare.IsMatch input)

printfn "%d different pages; %d with somebody hostile and no fight; %d whose words give gold" pages.Length quiet.Length words.Length

for turn in words do
    let party = turn.Before.Party

    let moved =
        Evolve.pageEvents turn.Page
        |> List.choose (function
            | GoldChanged(who, gold) -> Some(sprintf "%s %+d" (Id.character who) gold)
            | _ -> None)

    let foes = hostile turn.Before

    let now =
        foes
        |> List.map (fun foe ->
            let after = turn.After.Characters[foe.Id]
            let gone = if after.Location <> turn.After.PartyLocation then " gone" else ""
            let block = foe.StatBlock |> Option.defaultValue "-"
            $"{foe.Name}/{block}: {after.Attitude}{gone}")

    printfn "\n### %s %s p%d%s\n> %s\nLOG gold: %s | party has %d | %s | fight after: %b\n%s" turn.Run turn.Story turn.Page.Number (if turn.Page.Rejected.IsEmpty then "" else $" (refused {turn.Page.Rejected.Length})") turn.Page.Input (String.concat ", " moved) (party |> List.sumBy (fun id -> turn.Before.Characters[id].Purse)) (String.concat "; " now) turn.After.Combat.IsSome turn.Page.Narration
