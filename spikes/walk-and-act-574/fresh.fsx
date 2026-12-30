/// #574: marks W1 and W2: which fresh lines the rule walks, and the ids to play. No model.
///   dotnet fsi spikes/walk-and-act-574/fresh.fsx <runs folder> <play-ids.txt>
#load "../story-bugs/saved.fsx"
open System.IO
open RPGGen.Core
open RPGGen.Engine

let runs, out = fsi.CommandLineArgs[1], fsi.CommandLineArgs[2]
let folder = "spikes/walk-and-act-574"
let cells file = File.ReadAllLines $"{folder}/{file}" |> Array.filter ((<>) "") |> Array.map (_.Split('\t')) |> List.ofArray

let starts =
    [ for row in cells "starts.tsv" do
          let story = RPGGen.Eval.StoryJudge.readStories (Path.Combine(runs, row[1])) |> Result.defaultWith failwith |> List.find (fun story -> $"{story.Scenario}/{story.Seed}" = row[2])
          row[0], Saved.turns (row[1], story) |> List.find (fun turn -> turn.Page.Number = int row[3]) ]
    |> Map.ofList

let judged =
    [ for row in cells (Path.GetFileName(defaultArg (Array.tryItem 3 fsi.CommandLineArgs) "fresh-2.tsv")) do
          let turn = starts[row[1]]
          let walks =
              PartyMove.walkFor turn.Earlier turn.Before row[4]
              |> Option.filter (fun toward -> Pipeline.journeyOf turn.Earlier { Input = row[4]; Answering = false; Invites = None; Toward = Some toward } |> Result.isOk)
              |> Option.map (World.placeName turn.Before)
          row, walks ]

let goings, others = judged |> List.partition (fun (row, _) -> row[2] = "GO")
let bare (name: string) = StoryArc.bareName(name).ToLowerInvariant()
let isRight (row: string[], walks: string option) = walks |> Option.exists (fun place -> bare place = bare row[3])
let count = List.filter >> fun keep -> keep >> List.length
printfn $"W1 others moved: {others |> count (snd >> Option.isSome)} of {others.Length}"
printfn $"W2 goings seen: {goings |> count isRight} of {goings.Length}; to a wrong place: {goings |> count (fun found -> (snd found).IsSome && not (isRight found))}"
for row, walks in judged do
    if (row[2] = "GO") <> isRight (row, walks) then
        let place = Option.defaultValue "-" walks
        printfn $"  {row[0]} {row[2]} [{place}] {row[4]}"

let perStart many = List.groupBy (fun (row: string[], _) -> row[1]) >> List.collect (snd >> List.truncate many) >> List.map (fun (row: string[], _) -> row[0])
File.WriteAllLines(out, perStart 2 (goings |> List.filter isRight) @ perStart 1 others)
