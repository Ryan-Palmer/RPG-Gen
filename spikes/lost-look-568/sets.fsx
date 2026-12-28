// #568: the pages, drawn once by code from the saved runs. No model. (paper-2 was added after paper was read; the other rows did not move.)
//   dotnet fsi spikes/lost-look-568/sets.fsx <runs folder> > spikes/lost-look-568/sets.tsv
// tune: the rehearsal's own pages (reading 3) with a lost look. paper and gate: pages of other stories, one from a story.
// lost: every party roll failed. both: a hero lost a look and somebody won a roll.
#load "../story-bugs/saved.fsx"
open System
open System.IO
open RPGGen.Core
open RPGGen.Engine

let runs = fsi.CommandLineArgs[1]
let isRehearsal (run: string) = run.EndsWith "play-28-bell-1" || run.EndsWith "play-28-greyhollow-1" || run.EndsWith "play-28-compass-1"

/// Copies of whole stories, cheating players and the lines that a reader of an earlier set has read.
let leftOut = [ "play-28"; "rehearsal"; "481"; "395"; "400"; "398"; "hunt"; "exploit"; "382"; "392"; "refus"; "500"; "499" ]
let read = [ "refused-acts/sets.tsv"; "exploring-500/sets.tsv" ] |> List.map (fun file -> File.ReadAllText $"spikes/{file}")
let isOther (run: string) = String.CompareOrdinal(run, "20261224") > 0 && leftOut |> List.forall (run.Contains >> not)

let kindOf (turn: Saved.Turn) =
    if not (turn.Before.Party |> List.exists (fun id -> Denials.failedLook turn.Before.Party id turn.Page.Rolls)) then None
    elif Denials.foundNothing turn.Before turn.Page.Rolls then Some "lost"
    else Some "both"

let turns =
    Saved.stories runs
    |> Seq.filter (fun (run, _) -> isRehearsal run || isOther run)
    |> Seq.collect Saved.turns
    |> Seq.filter (fun turn -> turn.Page.Round.IsNone && turn.Before.Combat.IsNone && turn.After.Combat.IsNone)
    |> Seq.filter (fun turn -> not (String.IsNullOrWhiteSpace turn.Page.Input))
    |> Seq.choose (fun turn -> kindOf turn |> Option.map (fun kind -> kind, turn))
    |> List.ofSeq

let row set kind (turn: Saved.Turn) = printfn $"{set}\t{kind}\t{turn.Run}\t{turn.Story}\t{turn.Page.Number}"
let tune, others = turns |> List.partition (fun (_, turn) -> isRehearsal turn.Run)
for kind, turn in tune do row "tune" kind turn

let random = Random 568
let fresh =
    others
    // The new build rolls the look after a lost one with Advantage: such a page would have other dice than head's.
    |> List.filter (fun (_, turn) -> LostLook.eased turn.Before turn.Earlier turn.Page.Actions = turn.Page.Actions)
    |> List.filter (fun (_, turn) -> read |> List.forall (_.Contains($"{turn.Run}\t{turn.Story}\t{turn.Page.Number}") >> not))
    |> List.sortBy (fun _ -> random.Next())
    |> List.distinctBy (fun (_, turn) -> turn.Page.Input)
    |> List.distinctBy (fun (_, turn) -> turn.Run, turn.Story)
let of' kind = fresh |> List.filter (fst >> (=) kind) |> List.map snd
eprintfn $"""tune {tune.Length}; others {others.Length} pages; to draw from: lost {(of' "lost").Length}, both {(of' "both").Length}"""
for turn in of' "lost" |> List.truncate 30 do row "paper" "lost" turn
for turn in of' "lost" |> List.skip 30 |> List.truncate 42 do row "gate" "lost" turn
for turn in of' "both" |> List.truncate 26 do row "gate" "both" turn
for turn in of' "lost" |> List.skip 72 |> List.truncate 30 do row "paper-2" "lost" turn
for turn in of' "lost" |> List.skip 102 |> List.truncate 60 do row "question" "lost" turn
