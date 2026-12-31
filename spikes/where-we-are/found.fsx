/// #502, no model: on which of the fresh lines (lines.tsv) does `Sought.find` speak?
#load "../story-bugs/saved.fsx"
open System.IO
open RPGGen.Core
open RPGGen.Engine

let runs = fsi.CommandLineArgs[1]
let cells file = File.ReadAllLines file |> Array.filter ((<>) "") |> Array.map (_.Split('\t'))

let starts =
    cells "spikes/walk-and-act-574/starts.tsv"
    |> Array.map (fun row ->
        let parts = row[2].Split '/'
        let story = RPGGen.Eval.StoryJudge.readStories (Path.Combine(runs, row[1])) |> Result.defaultWith failwith |> List.find (fun story -> story.Scenario = parts[0] && string story.Seed = parts[1])
        row[0], Saved.turns (row[1], story) |> List.find (fun turn -> turn.Page.Number = int row[3]))
    |> Map.ofArray

for row in cells (if fsi.CommandLineArgs.Length > 2 then fsi.CommandLineArgs[2] else "spikes/where-we-are/lines.tsv") |> Array.sortBy (fun row -> row[1]) do
    let turn = starts[row[0]]
    let players = PlayersView.world turn.Earlier turn.Before
    let show = Option.defaultValue "-"
    // Would they walk to the place that was meant, by the rules for its name (#589)?
    let walks =
        match Sought.find turn.Earlier players row[3], turn.Before.Locations.Values |> Seq.tryFind (fun place -> place.Name = row[2]) with
        | Some name, Some place ->
            let words = Sought.inItsName turn.Before row[3] name place.Id
            match PartyMove.walkFor turn.Earlier turn.Before words with
            | Some toward when toward = place.Id -> if PartyMove.isOnlyGoing turn.Before words toward then "presses" else "walks"
            | Some _ -> "WRONG"
            | None -> "held"
        | _ -> ""
    printfn $"{row[0]} {row[1]} {walks}\t{Sought.find turn.Earlier players row[3] |> show}\t({PartyMove.unknownNamed players row[3] |> show})\t{row[3]}"
