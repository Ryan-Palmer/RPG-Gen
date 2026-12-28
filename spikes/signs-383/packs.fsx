// The blind packets of the run and what code counts itself (#383, section 6). Written before any page was played. No model.
//   dotnet fsi spikes/signs-383/packs.fsx <runs folder> <ids> <out folder> <v2 first> <v2 more> <new first> <new more>
// signs-*.md for frame-reader.md: each arm's story by itself, code's own sentence cut out. pairs-*.md for choice-reader.md: both
// arms' pages whole. The key says which is which.
#load "../story-bugs/saved.fsx"
open System
open System.IO
open RPGGen.Core

let args = fsi.CommandLineArgs
let ids = File.ReadAllLines args[2] |> List.ofArray
let out = args[3]
let read run = RPGGen.Eval.StoryJudge.readStories (Path.Combine(args[1], run)) |> Result.defaultWith failwith |> List.map (fun story -> story.Scenario, story) |> Map.ofList
let first, more = Map [ "head", read args[4]; "new", read args[6] ], Map [ "head", read args[5]; "new", read args[7] ]

/// The turns of an arm's story: up to three before the first page, the first page, and what came after it.
let turnsOf (arm: string) (id: string) =
    let one = first[arm] |> Map.find id
    let number = (one.Pages |> List.last).Number
    // An arm whose first page failed has no later pages.
    let story = more[arm] |> Map.tryFind id |> Option.defaultValue one
    let turns = Saved.turns ("", story)
    turns |> List.filter (fun turn -> turn.Page.Number < number) |> List.rev |> List.truncate 3 |> List.rev,
    turns |> List.find (fun turn -> turn.Page.Number = number),
    turns |> List.filter (fun turn -> turn.Page.Number > number)

let wayOf (turn: Saved.Turn) = turn.Page.Events |> List.tryPick (function WayFound(_, words, _) -> Some words | _ -> None)
let bare (words: string option) (text: string) = match words with Some words -> text.Replace(words, "").Replace("  ", " ").Trim() | None -> text

let random = Random 3836
let singles = [ for id in ids do for arm in [ "head"; "new" ] -> id, arm ] |> Array.ofList
random.Shuffle singles
let named = singles |> List.ofArray |> List.mapi (fun index one -> $"S{index + 1:D3}", one)

for index, part in named |> List.splitInto 2 |> List.indexed do
    [ for name, (id, arm) in part do
          let before, turn, after = turnsOf arm id
          let words = wayOf turn
          $"## {name}"
          for one in before do $"BEFORE, p{one.Page.Number}: {one.Page.Beat}"
          $"THIS PAGE: {bare words turn.Page.Beat}"
          for one in after do $"LATER, p{one.Page.Number}: {bare words one.Page.Beat}"
          "" ]
    |> fun lines -> File.WriteAllLines($"{out}/signs-{index + 1}.md", lines)

let order = ids |> List.map (fun id -> id, random.Next 2 = 0)

for index, part in order |> List.splitInto 2 |> List.indexed do
    [ for id, headFirst in part do
          let before, turn, _ = turnsOf "head" id
          let side name arm =
              let _, turn, after = turnsOf arm id
              [ $"--- {name}"
                turn.Page.Narration
                for one in after do
                    $"YOU: {one.Page.Input}"
                    one.Page.Narration ]
          $"## {id}"
          "THE STORY SO FAR:"
          for one in before do one.Page.Summary
          (List.last before).Page.Narration
          $"YOU: {turn.Page.Input}"
          yield! side "A" (if headFirst then "head" else "new")
          yield! side "B" (if headFirst then "new" else "head")
          "" ]
    |> fun lines -> File.WriteAllLines($"{out}/pairs-{index + 1}.md", lines)

File.WriteAllLines($"{out}/key.tsv", [ for name, (id, arm) in named -> $"{name}\t{id}\t{arm}" ] @ [ for id, headFirst in order -> String.concat "\t" [ id; "pair"; (if headFirst then "A is head" else "B is head") ] ])

for arm in [ "head"; "new" ] do
    let facts =
        [ for id in ids do
              let _, turn, after = turnsOf arm id
              let words = wayOf turn
              let place (world: World) = World.placeName world world.PartyLocation
              let names (text: string) = turn.After.Locations.Values |> Seq.filter (fun one -> text.Contains(one.Name, StringComparison.OrdinalIgnoreCase)) |> Seq.sortByDescending _.Name.Length |> Seq.tryHead
              let goal = words |> Option.bind names
              let isTold = goal |> Option.exists (fun goal -> turn.Page.Narration.Contains(goal.Name, StringComparison.OrdinalIgnoreCase))
              let hasWay = goal |> Option.exists (fun goal -> goal.Id = turn.After.PartyLocation || turn.After.Locations[turn.After.PartyLocation].Exits |> List.exists (fun way -> way.To = goal.Id) || RPGGen.Eval.Runner.mapPlaces (turn.Earlier @ [ turn.Page ]) |> List.exists (fun one -> one.Id = goal.Id))
              let went = goal |> Option.exists (fun goal -> after |> List.exists (fun one -> one.After.PartyLocation = goal.Id))
              id, words, isTold, hasWay, went, after.Length ]
    let isSound (words: string option) = words |> Option.exists (fun words -> words.Contains "ounds of movement")
    let count pick = facts |> List.filter pick |> List.length
    printfn $"{arm}: way told {count (fun (_, words, _, _, _, _) -> words.IsSome)}, a sound {count (fun (_, words, _, _, _, _) -> isSound words)}, place on the page {count (fun (_, _, told, _, _, _) -> told)}, way on the map {count (fun (_, _, _, way, _, _) -> way)}, went there {count (fun (_, _, _, _, went, _) -> went)}, three later pages {count (fun (_, _, _, _, _, after) -> after = 3)}"
    for id, words, told, way, _, after in facts do
        if words.IsNone || not told || not way || after < 3 then printfn $"  {id}: way %A{words} on page {told} map {way} later {after}"
