// #560: every place made in the runs saved since a moment, entered or not, that part 1 still makes: keys for cards.fsx. Prints counts only. No model.
//   dotnet fsi spikes/inner-place-560/fresh.fsx <from> <keys.tsv>
#load "../story-bugs/saved.fsx"
open System.IO
open RPGGen.Core
let from, out = fsi.CommandLineArgs[1], fsi.CommandLineArgs[2]
let turns =
    Directory.GetDirectories "I:/Repos/RPGGen/evals/runs"
    |> Seq.filter (fun folder -> let name = Path.GetFileName folder in name > from && name < "2027")
    |> Seq.sort
    |> Seq.collect (fun folder -> match RPGGen.Eval.StoryJudge.readStories folder with Ok found -> found |> List.map (fun story -> Path.GetFileName folder, story) | Error _ -> [])
    |> Seq.collect Saved.turns
    |> Seq.distinctBy (fun turn -> turn.Page.Input, turn.Page.Narration)
    |> List.ofSeq
let rows =
    [ for turn in turns do
          let news = turn.Page.Events |> List.choose (function LocationCreated place when not (turn.Before.Locations.ContainsKey place.Id) -> Some place | _ -> None)
          for nth, place in List.indexed news do
              if turn.After.Locations.ContainsKey place.Id && not (place.Name.StartsWith "Roadside") then
                  turn, nth, place ]
printfn "%d runs, %d pages, %d places made, %d stopped by the word list" (turns |> List.distinctBy _.Run |> List.length) turns.Length rows.Length (rows |> List.filter (fun (_, _, place) -> Slug.isThing place.Name) |> List.length)
File.WriteAllLines(out, "run\tstory\tpage\tnth\tlisted" :: (rows |> List.map (fun (turn, nth, place) -> $"{turn.Run}\t{turn.Story}\t{turn.Page.Number}\t{nth}\t{Slug.isThing place.Name}")))
