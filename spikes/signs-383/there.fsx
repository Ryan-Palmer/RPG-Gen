// Who is at the place that code's sentence names (#383), for each page of frames.tsv, and what draw.fsx would have foretold. No model.
//   dotnet fsi spikes/signs-383/there.fsx <runs folder> <frames.tsv> <out.tsv>
#load "../story-bugs/saved.fsx"
open System
open System.IO
open RPGGen.Core

let kindOf (words: string) =
    if words.Contains "ounds of movement" then "sounds"
    elif words.Contains "racks led" then "tracks"
    elif words.Contains "drag marks" then "drag"
    elif words.Contains "torn cloth" then "cloth"
    else "person"

let isBack (words: string) = [ " back "; "back at"; "back there" ] |> List.exists words.Contains

[ for line in File.ReadAllLines fsi.CommandLineArgs[2] |> Array.skip 1 do
      let row = line.Split '\t'
      let story = RPGGen.Eval.StoryJudge.readStories (Path.Combine(fsi.CommandLineArgs[1], row[1])) |> Result.defaultWith failwith |> List.find (fun story -> $"{story.Scenario}/{story.Seed}" = row[2])
      let turns = Saved.turns (row[1], story)
      let turn = turns |> List.find (fun turn -> turn.Page.Number = int row[3])
      let before = turns |> List.map _.Page |> List.takeWhile (fun page -> page.Number < turn.Page.Number)
      // The saved turns leave out the opening page, and code picks its sentence by the number of pages.
      let before = before |> List.truncate 1 |> List.append before
      let key, words = turn.Page.Events |> List.pick (function WayFound(key, words, _) -> Some(key, words) | _ -> None)
      let world = turn.After
      let arc = world.Arc.Value
      let needs = arc.Beats |> List.tryFind (fun beat -> beat.Key = key) |> Option.map (fun beat -> beat.Needs |> List.choose (fun key -> arc.Cast |> List.tryFind (fun one -> one.Key = key))) |> Option.defaultValue []
      let place = world.Locations.Values |> Seq.filter (fun place -> words.Contains(place.Name, StringComparison.OrdinalIgnoreCase)) |> Seq.sortByDescending _.Name.Length |> Seq.tryHead
      let isThere = place |> Option.exists (fun place -> world.Characters.Values |> Seq.exists (fun one -> one.Life <> Dead && one.Location = place.Id && not (List.contains one.Id world.Party)))
      let isNeeded = needs |> List.exists (fun one -> one.Kind = CastPerson || one.Kind = CastCreature)
      let foretold = WayClue.tell turn.Before before turn.Page.Rolls None |> Option.map (snd >> kindOf) |> Option.defaultValue "none"
      let who = if isThere then "there" elif isNeeded then "needed" else "nobody"
      let way = if isBack words then "back" else "on"
      $"{row[0]}\t{kindOf words}\t{way}\t{who}\t{foretold}" ]
|> fun lines -> File.WriteAllLines(fsi.CommandLineArgs[3], "id\tsentence\tway\twho\tforetold" :: lines)
