/// #501, step 1 and 2 (no model): saved lines that look, with the place they look at. Seed 501. Never a line of #481.
/// Usage: dotnet fsi spikes/hidden-501/draw.fsx <runs folder> <regex of run names>
#load "../story-bugs/saved.fsx"

open System.IO
open System.Text.RegularExpressions
open RPGGen.Core
open RPGGen.Eval

let words = Regex(@"\b(look|looks|looking|search|searches|examine|examines|inspect|inspects|check|checks|listen|listens|watch|watches|track|tracks|sign|signs|find|scan|scans|study|studies|explore|feel|feels)\b", RegexOptions.IgnoreCase)

let looks =
    Directory.GetDirectories fsi.CommandLineArgs[1]
    |> Array.sort
    |> Seq.filter (fun folder -> Regex.IsMatch(Path.GetFileName folder, fsi.CommandLineArgs[2]) && not (folder.Contains "-481-"))
    |> Seq.collect (fun folder ->
        match StoryJudge.readStories folder with
        | Ok found -> found |> List.map (fun story -> Path.GetFileName folder, story)
        | Error _ -> [])
    |> Seq.collect Saved.turns
    |> Seq.filter (fun turn ->
        turn.Before.Combat.IsNone
        && turn.Page.Rolls |> List.exists (function Checked(_, SkillCheck(Perception | Investigation), _, _, _) -> true | _ -> false))
    |> Seq.distinctBy _.Page.Input
    |> List.ofSeq

let rng = System.Random 501
let shuffled list = list |> List.map (fun one -> rng.Next(), one) |> List.sortBy fst |> List.map snd
let place (turn: Saved.Turn) = turn.Before.Locations[turn.Before.PartyLocation]

let searching, other = looks |> List.partition (fun turn -> words.IsMatch turn.Page.Input)
// One line a place first, so that the places differ; the lines with no looking word come from anywhere.
let byPlace = searching |> shuffled |> List.distinctBy (place >> _.Name)
let set = (byPlace |> List.truncate 80) @ (other |> shuffled |> List.truncate 25) |> shuffled

eprintfn $"looks {looks.Length}, with a looking word {searching.Length}, at {byPlace.Length} places by name; drawn {set.Length}"
let folder = Path.Combine(__SOURCE_DIRECTORY__, "fresh")
Directory.CreateDirectory folder |> ignore
let id index = $"L%03d{index + 1}"
File.WriteAllLines(Path.Combine(folder, "lines.tsv"), set |> List.mapi (fun index turn -> id index + "\t" + turn.Page.Input.ReplaceLineEndings " "))
File.WriteAllLines(Path.Combine(folder, "key.tsv"), set |> List.mapi (fun index turn -> $"{id index}\t{turn.Run}\t{turn.Story}\t{turn.Page.Number}\t{(place turn).Name}"))
