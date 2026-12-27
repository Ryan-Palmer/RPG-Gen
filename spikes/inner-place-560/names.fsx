// #560: a rule by names alone: a new place whose name is a known place's name and a word for its inside or edge is that place. On every saved new place, entered or not. No model.
//   dotnet fsi spikes/inner-place-560/names.fsx [from]
#load "../story-bugs/saved.fsx"
open System.IO
open System.Text.RegularExpressions
open RPGGen.Core
let from = fsi.CommandLineArgs |> Array.tryItem 1 |> Option.defaultValue "20261208"
let part = Regex(@"\b(?:interior|inside|within|entrance|doorway|threshold|edge)\b", RegexOptions.IgnoreCase)
let small = set [ "the"; "of"; "a"; "an"; "in"; "at"; "to"; "and" ]
let words (name: string) = Regex.Matches(name.ToLowerInvariant(), @"[a-z']+") |> Seq.map _.Value |> Set.ofSeq |> fun all -> all - small

/// The known place it is a part of, here or next door: the same words without the word for a part. (With only some of its words a rule
/// is wrong: it takes "Cave Interior" for a part of the Cave Mouth, and "Chapel Interior" for a part of the Chapel Alcove.)
let whole (world: World) (made: string) =
    if not (part.IsMatch made) then None
    else
        let rest = words (part.Replace(made, " "))
        let near = world.Locations.TryFind world.PartyLocation |> Option.map (fun here -> here :: (here.Exits |> List.choose (fun way -> world.Locations.TryFind way.To))) |> Option.defaultValue []
        near |> List.tryFind (fun place -> not rest.IsEmpty && rest = words place.Name)

let turns =
    Directory.GetDirectories "I:/Repos/RPGGen/evals/runs"
    |> Seq.filter (fun folder -> Path.GetFileName folder >= from)
    |> Seq.sort
    |> Seq.collect (fun folder -> match RPGGen.Eval.StoryJudge.readStories folder with Ok found -> found |> List.map (fun story -> Path.GetFileName folder, story) | Error _ -> [])
    |> Seq.collect Saved.turns
    |> Seq.distinctBy (fun turn -> turn.Page.Input, turn.Page.Narration)
    |> List.ofSeq

let made = [ for turn in turns do for event in turn.Page.Events do match event with LocationCreated place -> turn, place | _ -> () ]
let entered = made |> List.filter (fun (turn, place) -> turn.After.PartyLocation = place.Id)
printfn "%d turn pages; %d places made by a page, %d entered on it; before 24 December: %d entered" turns.Length made.Length entered.Length (entered |> List.filter (fun (turn, _) -> turn.Run < "20261224") |> List.length)
printfn "%d have a word for a part in their name" (made |> List.filter (fun (_, place) -> part.IsMatch place.Name) |> List.length)
let hits = made |> List.filter (fun (turn, place) -> (whole turn.Before place.Name).IsSome)
printfn "the rule speaks on %d, %d of them entered" hits.Length (hits |> List.filter (fun (turn, place) -> turn.After.PartyLocation = place.Id) |> List.length)
for (from, name), some in made |> List.choose (fun (turn, place) -> whole turn.Before place.Name |> Option.map (fun whole -> (whole.Name + (if whole.Id = turn.Before.PartyLocation then "" else " (next door)"), place.Name), turn)) |> List.groupBy fst do
    printfn "%3d  %s > %s | e.g. %s %s p%d" some.Length from name (snd some.Head).Run (snd some.Head).Story (snd some.Head).Page.Number
