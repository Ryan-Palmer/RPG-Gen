// #560, part 2: rules by code alone, tried on the labelled places (labels-after.tsv), and the rule for things on every place made since 8 December. No model.
//   dotnet fsi spikes/inner-place-560/rules.fsx
#load "../story-bugs/saved.fsx"
open System.IO
open System.Text.RegularExpressions
open RPGGen.Core

let runs = "I:/Repos/RPGGen/evals/runs"
let bare (name: string) = Regex.Replace(name.ToLowerInvariant().Trim(), @"^(?:the|an|a)\s+", "")
let words (name: string) = Regex.Matches(bare name, "[a-z']{3,}") |> Seq.map _.Value |> Seq.except [ "the"; "and"; "old"; "saint" ] |> Set.ofSeq
let labels = File.ReadAllLines(Path.Combine(__SOURCE_DIRECTORY__, "labels-after.tsv")) |> Array.skip 1 |> Array.map _.Split('\t') |> List.ofArray

let all =
    Directory.GetDirectories runs
    |> Seq.filter (fun folder -> Path.GetFileName folder >= "20261208")
    |> Seq.sort
    |> Seq.collect (fun folder -> match RPGGen.Eval.StoryJudge.readStories folder with Ok found -> found |> List.map (fun story -> Path.GetFileName folder, story) | Error _ -> [])
    |> Seq.collect Saved.turns
    |> List.ofSeq

let turns = all |> List.distinctBy (fun turn -> turn.Page.Input, turn.Page.Narration)

let madeOn (turn: Saved.Turn) = turn.Page.Events |> List.choose (function LocationCreated place when not (turn.Before.Locations.ContainsKey place.Id) -> Some place | _ -> None)
let made = [ for turn in turns do for place in madeOn turn do turn, place ]
let joint (turn: Saved.Turn) (place: Location) = turn.After.Locations.TryFind place.Id |> Option.bind (fun place -> place.Exits |> List.tryPick (fun way -> turn.Before.Locations.TryFind way.To))
let kinds = labels |> List.groupBy (fun row -> row[0], row[1], row[2]) |> Map.ofList
let labelled =
    [ for turn in all |> List.filter (fun turn -> turn.Run >= "20261224") do
          match kinds.TryFind(turn.Run, turn.Story, string turn.Page.Number) with
          | Some rows -> for row in rows do row[5], turn, (madeOn turn)[int row[4]]
          | None -> () ]

let rules =
    [ "A its name begins with the joint's", fun (turn: Saved.Turn) (place: Location) -> joint turn place |> Option.exists (fun whole -> (bare place.Name).StartsWith(bare whole.Name + " "))
      "B its text names the joint", fun turn place -> joint turn place |> Option.exists (fun whole -> place.Description.ToLowerInvariant().Contains(bare whole.Name))
      "C the joint's text has a word of its name", fun turn place -> joint turn place |> Option.exists (fun whole -> not (Set.intersect (words place.Name) (words whole.Description)).IsEmpty)
      "D the joint's text has every word of its name", fun turn place -> joint turn place |> Option.exists (fun whole -> let name = words place.Name in not name.IsEmpty && Set.isSubset name (words whole.Description))
      "E a thing or a person has its name", fun turn place ->
          Seq.append (turn.After.Items.Values |> Seq.map _.Name) (turn.After.Characters.Values |> Seq.map _.Name) |> Seq.exists (fun name -> bare name = bare place.Name) ]

printfn "%d labelled places found of %d" labelled.Length labels.Length
for name, rule in rules do
    let spoke = labelled |> List.filter (fun (_, turn, place) -> rule turn place)
    printfn "%-46s %s" name (spoke |> List.countBy (fun (kind, _, _) -> kind) |> List.sort |> List.map (fun (kind, count) -> $"{kind} {count}") |> String.concat ", ")
printfn "all: %A" (labelled |> List.countBy (fun (kind, _, _) -> kind))

let _, thing = List.last rules
let entered (turn: Saved.Turn) (place: Location) = turns |> List.exists (fun later -> later.Run = turn.Run && later.Story = turn.Story && later.Page.Number >= turn.Page.Number && later.After.PartyLocation = place.Id)
let hits = made |> List.filter (fun (turn, place) -> thing turn place)
printfn "\nE on all %d places made since 8 December: %d" made.Length hits.Length
for turn, place in hits do printfn "  %s %s p%d | %s | entered %b | %s" turn.Run turn.Story turn.Page.Number place.Name (entered turn place) (Regex.Replace(place.Description, @"\s+", " "))
let is36 (turn: Saved.Turn) = turn.Run >= "20261227" && turn.Story.Contains "-36/"
printfn "\n36-page stories of 27 December: %d turn pages, %d places made; others since 24 December: %d pages, %d places" (turns |> List.filter is36 |> List.length) (made |> List.filter (fst >> is36) |> List.length) (turns |> List.filter (fun turn -> turn.Run >= "20261224" && not (is36 turn)) |> List.length) (made |> List.filter (fun (turn, _) -> turn.Run >= "20261224" && not (is36 turn)) |> List.length)
printfn "stories of 36 pages: %d" (turns |> List.filter is36 |> List.distinctBy (fun turn -> turn.Run, turn.Story) |> List.length)
let fromMap = turns |> List.filter (fun turn -> is36 turn && turn.Page.Input.StartsWith "We go to ")
printfn "presses of the map's button in them: %d" fromMap.Length
