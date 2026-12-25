// #500: the gate pages, drawn once by code from the saved runs. Usage: dotnet fsi spikes/exploring-500/sets.fsx <runs folder> > sets.tsv
#load "../story-bugs/saved.fsx"
open System
open System.IO
open RPGGen.Core
open RPGGen.Engine

let runs = fsi.CommandLineArgs[1]
let looking = set [ Investigation; Perception; Insight; History; Arcana; Religion; Nature; Survival; Medicine ]

/// A party member's looking rolls: who, and whether it was won.
let looks (turn: Saved.Turn) =
    turn.Page.Rolls
    |> List.choose (function
        | Checked(who, SkillCheck skill, _, _, won) when looking.Contains skill && List.contains who turn.Before.Party -> Some(who, won)
        | _ -> None)

let words (text: string) =
    text.ToLowerInvariant().Split([| ' '; '.'; ','; ';'; ':'; '"'; '\''; '-'; '\n' |], StringSplitOptions.RemoveEmptyEntries)
    |> Array.filter (fun word -> word.Length >= 5)
    |> Set.ofArray

/// Lines already read for the note or for #481, whole-story copies and cheating players are left out.
let leftOut = [ "481"; "395"; "400"; "398"; "hunt"; "exploit"; "382"; "392"; "refus" ]
let read = File.ReadAllText "spikes/refused-acts/sets.tsv"
let recent (run: string) = String.CompareOrdinal(run, "20261220") > 0 && leftOut |> List.forall (run.Contains >> not)

let turns =
    Saved.stories runs
    |> Seq.filter (fun (run, _) -> recent run)
    |> Seq.collect Saved.turns
    |> Seq.filter (fun turn -> turn.Page.Round.IsNone && turn.Before.Combat.IsNone && turn.After.Combat.IsNone)
    |> Seq.filter (fun turn -> not (read.Contains turn.Page.Input) && not (String.IsNullOrWhiteSpace turn.Page.Input))
    |> List.ofSeq

let kindOf (turn: Saved.Turn) =
    let failed = turn.Before.Party |> List.filter (fun id -> Denials.failedLook turn.Before.Party id turn.Page.Rolls)
    if failed.IsEmpty then None
    elif Denials.foundNothing turn.Before turn.Page.Rolls then
        // Aimed at something that a won look told of on an earlier page: the lines #499 is about.
        let aim = turn.Page.Actions |> List.filter (fun action -> List.contains action.Actor failed) |> List.map (_.Intent >> words) |> Set.unionMany
        let told =
            turn.Earlier
            |> List.exists (fun page ->
                Denials.partyWon turn.Before page.Rolls && (Set.intersect aim (words page.Beat)).Count >= 2)
        Some(if told then "again" else "first")
    elif looks turn |> List.exists (fun (who, won) -> won && not (List.contains who failed)) then Some "both"
    else None

let random = Random 500
for kind, found in turns |> List.choose (fun turn -> kindOf turn |> Option.map (fun kind -> kind, turn)) |> List.groupBy fst |> List.sortBy fst do
    let distinct = found |> List.map snd |> List.sortBy (fun _ -> random.Next()) |> List.distinctBy _.Page.Input
    eprintfn $"{kind}: {found.Length} pages, {distinct.Length} different lines, {distinct |> List.distinctBy _.Run |> List.length} runs"
    for turn in distinct |> List.truncate (if kind = "both" then 30 else 26) do
        printfn $"gate\t{kind}\t{turn.Run}\t{turn.Story}\t{turn.Page.Number}"
