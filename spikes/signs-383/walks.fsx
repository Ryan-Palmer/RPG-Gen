// After code told a way (#469): does the party go to that place, and does the event come? By code's sentence. No model.
//   dotnet fsi spikes/signs-383/walks.fsx <runs folder> <frames.tsv> <pages after>
#load "../story-bugs/saved.fsx"
open System
open System.IO
open RPGGen.Core

let runs, after = fsi.CommandLineArgs[1], int fsi.CommandLineArgs[3]

[ for line in File.ReadAllLines fsi.CommandLineArgs[2] do
      let row = line.Split '\t'
      let story = RPGGen.Eval.StoryJudge.readStories (Path.Combine(runs, row[1])) |> Result.defaultWith failwith |> List.find (fun story -> $"{story.Scenario}/{story.Seed}" = row[2])
      let turns = Saved.turns (row[1], story)
      let page = int row[3]
      let turn = turns |> List.find (fun turn -> turn.Page.Number = page)
      let key, words = turn.Page.Events |> List.pick (function WayFound(key, words, _) -> Some(key, words) | _ -> None)
      let later = turns |> List.filter (fun later -> later.Page.Number > page && later.Page.Number <= page + after)
      let isThere (world: World) = words.Contains(World.placeName world world.PartyLocation, StringComparison.OrdinalIgnoreCase)
      // Only where the story goes on, and not where the party stood already.
      if later.Length = after && not (isThere turn.After) then
          let went = later |> List.exists (fun later -> isThere later.After)
          let came = later |> List.exists (fun later -> later.After.Arc |> Option.exists (fun arc -> arc.Beats |> List.exists (fun beat -> beat.Key = key && beat.Reached.IsSome)))
          let group = match row[4] with "sounds" -> "sounds" | "tracks" | "drag" | "cloth" -> "tracks, drag marks, cloth" | _ -> "a person says so"
          group, went, came ]
|> List.groupBy (fun (group, _, _) -> group)
|> List.iter (fun (group, rows) ->
    let share pick = let count = rows |> List.filter pick |> List.length in $"{count} ({100 * count / rows.Length}%%)"
    printfn $"{group}: {rows.Length} pages, went {share (fun (_, went, _) -> went)}, event told {share (fun (_, _, came) -> came)}")
