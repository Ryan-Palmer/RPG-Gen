// Does the Resolver's request name the being that a sign fits (#383)? On the sign's own page, by this build's prompts. No model.
//   dotnet fsi spikes/signs-383/told.fsx <runs folder> <named.tsv> <unmet.tsv> <out.tsv>
#load "../story-bugs/saved.fsx"
open System
open System.IO
open RPGGen.Core
open RPGGen.Engine

let args = fsi.CommandLineArgs
let facts = File.ReadAllLines args[3] |> Array.skip 1 |> Array.map (fun line -> let row = line.Split '\t' in row[0], (row[1], row[3])) |> Map.ofArray

[ for line in File.ReadAllLines args[2] do
      let row = line.Split '\t'
      match facts.TryFind row[0] with
      | None -> ()
      | Some(where, event) ->
          let story = RPGGen.Eval.StoryJudge.readStories (Path.Combine(args[1], row[1])) |> Result.defaultWith failwith |> List.find (fun story -> $"{story.Scenario}/{story.Seed}" = row[2])
          let turn = Saved.turns (row[1], story) |> List.find (fun turn -> turn.Page.Number = int row[3])
          let name = if row[4].StartsWith "The " then row[4].Substring 4 else row[4]
          let has (text: string) = text.Contains(name, StringComparison.OrdinalIgnoreCase)
          let note = (NotebookPrompts.notebookNote turn.Before turn.Earlier false false false).Split '\n' |> Array.filter has
          let carriers =
              [ if not (Array.isEmpty note) then "DM's note"
                if has (Slice.resolversState false turn.Before turn.Earlier) then "state"
                if Slice.storySoFar turn.Earlier |> List.exists has then "story so far"
                if turn.Earlier |> List.tryLast |> Option.exists (_.Narration >> has) then "last page"
                if has turn.Page.Input then "player's line" ]
          let line = note |> Array.tryHead |> Option.map (fun text -> text.Substring(0, min 28 text.Length)) |> Option.defaultValue "-"
          printfn $"{row[0]}\t{line}"
          let where = if where = "not made" then where elif where = "here" then where else "elsewhere"
          let event = if event.EndsWith "later act" then "later act" elif event = "no event" then "no event" else "this act"
          $"""{row[0]}	{where}	{event}	{(if carriers.IsEmpty then "nowhere" else String.Join(" + ", carriers))}""" ]
|> fun lines -> File.WriteAllLines(args[4], "id (looks.tsv)\twhere\tevent\tthe request names it in" :: lines)
