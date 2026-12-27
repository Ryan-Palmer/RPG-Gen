// #560: new places entered whose name shares a telling word with a known place, or with a place of the plan that is not made yet, other than the one the party came from. No model.
//   dotnet fsi spikes/inner-place-560/twins.fsx
#load "../story-bugs/saved.fsx"
open System.IO
open System.Text.RegularExpressions
open RPGGen.Core
let labels = File.ReadAllLines(Path.Combine(__SOURCE_DIRECTORY__, "labels.tsv")) |> Array.skip 1 |> Array.map _.Split('\t') |> List.ofArray
let words (name: string) = Regex.Matches(name.ToLowerInvariant(), "[a-z]{4,}") |> Seq.map _.Value |> Seq.except [ "saint"; "orla"; "stairs"; "stair"; "deep"; "first"; "steps"; "alley" ] |> Set.ofSeq
for run, rows in labels |> List.groupBy (fun row -> row[0]) do
    let stories = match RPGGen.Eval.StoryJudge.readStories $"I:/Repos/RPGGen/evals/runs/{run}" with Ok found -> found | Error error -> failwith error
    for row in rows do
        let turn = stories |> List.find (fun story -> $"{story.Scenario}/{story.Seed}" = row[1]) |> fun story -> Saved.turns (run, story) |> List.find (fun turn -> string turn.Page.Number = row[2])
        let made = turn.After.Locations[turn.After.PartyLocation]
        let outer = made.Exits |> List.tryPick (fun way -> turn.Before.Locations.TryFind way.To) |> Option.map _.Id
        let isLike name = not (Set.intersect (words name) (words made.Name)).IsEmpty
        let known = turn.Before.Locations.Values |> Seq.filter (fun place -> Some place.Id <> outer && isLike place.Name) |> Seq.map (fun place -> $"{place.Name}(e{(StoryArc.atParty { turn.After with PartyLocation = place.Id }).Length})") |> List.ofSeq
        let planned = turn.Before.Arc |> Option.map (fun arc -> arc.Cast |> List.filter (fun entry -> entry.Kind = CastPlace && entry.Bound.IsNone && isLike entry.Name) |> List.map _.Name) |> Option.defaultValue []
        if not known.IsEmpty || not planned.IsEmpty then printfn "%s %s p%s | %s | known %A | planned %A" run row[1] row[2] made.Name known planned
