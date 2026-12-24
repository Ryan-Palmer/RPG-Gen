// #382, #392: refused acts, failed looks and false claims of having a thing over the saved stories. No model.
// dotnet fsi spikes/refused-acts/count.fsx <runs folder> <out.tsv> [first run, e.g. 20261219]
#load "../story-bugs/saved.fsx"

open System
open System.IO
open System.Text.RegularExpressions
open RPGGen.Core

let runs, out, first =
    fsi.CommandLineArgs[1], fsi.CommandLineArgs[2], (fsi.CommandLineArgs |> Array.tryItem 3 |> Option.defaultValue "")

let turnPages =
    [ for story in Saved.stories runs do
          if String.CompareOrdinal(fst story, first) >= 0 then
              yield! Saved.turns story |> List.filter _.Page.Round.IsNone ]

/// What kind of no it was, from code's own reason.
let kind (reason: string) =
    let has (pattern: string) = Regex.IsMatch(reason, pattern)

    if has "cannot act right now|is dead$" then "actor down or dead"
    elif has "only magic could do that" then "needs magic"
    elif has "^\S+( \S+)* (has no|does not know|is not holding|has not)" && has "spell|know|prepared|slot|magic|cast" then "spell not known"
    elif has "none left|slot|has used" then "used up"
    elif has "has no weapon that shoots|has no money| has no |is not holding" then "has no such thing"
    elif has "not here|no such foe|no one here|nobody|no .* here|no such target|already dead" then "nobody there"
    elif has "companion" then "companion"
    elif has "only the party acts" then "not the party's act"
    elif has "rest|sleep" then "rest"
    elif has "jump|leap|feet" then "jump"
    else "other"

let refusals =
    [ for turn in turnPages do
          for roll in turn.Page.Rolls do
              match roll with
              | Refused(who, reason) -> turn, who, reason
              | _ -> () ]

printfn $"turn pages {turnPages.Length}; refused acts {refusals.Length} on {refusals |> List.distinctBy (fun (turn, _, _) -> turn.Run, turn.Story, turn.Page.Number) |> List.length} pages"

for name, count in refusals |> List.countBy (fun (_, _, reason) -> kind reason) |> List.sortByDescending snd do
    printfn $"  {count, 5} {name}"

printfn "other reasons:"
for reason, count in refusals |> List.map (fun (_, _, reason) -> reason) |> List.filter (kind >> (=) "other") |> List.countBy (fun reason -> Regex.Replace(reason, @"^\S+", "_")) |> List.sortByDescending snd |> List.truncate 40 do
    printfn $"  {count, 4} {reason}"

let clean (text: string) = Regex.Replace(text, @"\s+", " ").Trim()

File.WriteAllLines(
    out,
    [ for turn, who, reason in refusals ->
          String.Join(
              "\t",
              [ kind reason; turn.Run; turn.Story; string turn.Page.Number; Id.character who; clean reason; clean turn.Page.Input; clean turn.Page.Beat; clean turn.Page.Narration ]
          ) ]
)

/// Rolls: a page where every roll failed, and whether anything lasting came of it.
let failed (turn: Saved.Turn) =
    turn.Page.Rolls |> List.choose (function Checked(_, check, _, _, ok) -> Some(check, ok) | Contested(_, _, _, _, ok) -> Some(SkillCheck Athletics, ok) | _ -> None)

let rolled = turnPages |> List.filter (failed >> List.isEmpty >> not)
let allFail = rolled |> List.filter (failed >> List.forall (snd >> not))
let looks = allFail |> List.filter (failed >> List.exists (fun (check, _) -> check = SkillCheck Perception || check = SkillCheck Investigation))
let nothing (turn: Saved.Turn) = turn.Page.Events |> List.forall (function TimeAdvanced _ -> true | _ -> false)
printfn $"pages with a check {rolled.Length}; every check failed {allFail.Length}, nothing but time passes {allFail |> List.filter nothing |> List.length}; of them a look or a search {looks.Length}, nothing changes {looks |> List.filter nothing |> List.length}"
