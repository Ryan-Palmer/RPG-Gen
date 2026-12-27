// Does the player want to leave more often in the rehearsal's stories, and does the log follow? No model.
//   dotnet fsi spikes/rehearsal/leave.fsx draw <runs folder> <folder>      lines.jsonl for the labellers (no story shown), key.jsonl for the count
//   dotnet fsi spikes/rehearsal/leave.fsx count <folder>                   with a.txt and b.txt: one "<id> party|one|no" a line
#load "../refs.fsx"

open System
open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Engine.Prompts
open RPGGen.Eval

type Line = { Id: string; Group: string; Story: string; Page: int; Moved: bool; Input: string }

let args = fsi.CommandLineArgs |> Array.tail
let orFail result = Result.defaultWith failwith result

let groups =
    [ "New", [ "-rehearsal-bell"; "-rehearsal-compass"; "-rehearsal-greyhollow" ]
      "Old", [ "-288-head1"; "-393-play-long-new" ] ]

let draw (runs: string) (folder: string) =
    let random = Random 2514

    let lines =
        [ for group, suffixes in groups do
              for suffix in suffixes do
                  let run = Directory.GetDirectories runs |> Array.filter _.EndsWith(suffix) |> Array.exactlyOne

                  for story in StoryJudge.readStories run |> orFail do
                      let worlds = story.Pages |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty

                      for index, page in List.indexed story.Pages do
                          if page.Number > 0 then
                              { Id = ""
                                Group = group
                                Story = $"{Path.GetFileName run}/{story.Scenario}/{story.Seed}"
                                Page = page.Number
                                Moved = worlds[index].PartyLocation <> worlds[index + 1].PartyLocation
                                Input = page.Input } ]
        |> List.randomShuffleWith random
        |> List.mapi (fun index line -> { line with Id = $"L{index + 1:D3}" })

    Directory.CreateDirectory folder |> ignore
    File.WriteAllLines(Path.Combine(folder, "key.jsonl"), lines |> List.map Json.serialize)
    File.WriteAllLines(Path.Combine(folder, "lines.txt"), lines |> List.map (fun line -> line.Id + "\t" + line.Input.ReplaceLineEndings " "))
    printfn $"{lines.Length} lines"

let count (folder: string) =
    let key = Jsonl.read<Line> (Path.Combine(folder, "key.jsonl")) |> orFail

    let labels (name: string) =
        File.ReadAllLines(Path.Combine(folder, name)) |> Array.map (fun line -> line.Split([| ' '; '\t' |], StringSplitOptions.RemoveEmptyEntries)) |> Array.filter (fun parts -> parts.Length = 2) |> Array.map (fun parts -> parts[0], parts[1]) |> Map.ofArray

    let one, other = labels "a.txt", labels "b.txt"
    let agree = key |> List.filter (fun line -> one[line.Id] = other[line.Id])
    printfn $"agree on {agree.Length} of {key.Length}"

    for group, lines in key |> List.groupBy _.Group do
        for story, ofStory in (group, lines) :: (lines |> List.groupBy _.Story) do
            let both = ofStory |> List.filter (fun line -> one[line.Id] = "party" && other[line.Id] = "party")
            let either = ofStory |> List.filter (fun line -> one[line.Id] = "party" || other[line.Id] = "party")
            printfn $"{group} {story}: lines {ofStory.Length}, leaving by both {both.Length} (moved {(both |> List.filter _.Moved).Length}), by either {either.Length} (moved {(either |> List.filter _.Moved).Length}), moved without {(ofStory |> List.filter (fun line -> line.Moved && not (List.contains line either))).Length}"

    printfn "\nLeaving by both in the new stories, not moved:"
    for line in key do
        if line.Group = "New" && one[line.Id] = "party" && other[line.Id] = "party" && not line.Moved then printfn $"{line.Story} p{line.Page}: {line.Input}"

if args[0] = "draw" then draw args[1] args[2] else count args[1]
