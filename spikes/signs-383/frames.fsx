// Code's own sentence for a way (#469): does "sounds of movement" bring a presence that the other sentences do not? No model.
// Code picks the sentence by page number and name lengths, so the saved pages compare them. The packets hide code's sentence.
//   dotnet fsi spikes/signs-383/frames.fsx <runs folder> <out folder> <first run stamp> <threads.tsv>
#load "../story-bugs/saved.fsx"
open System
open System.IO
open RPGGen.Core

let runs, out, first, threads = fsi.CommandLineArgs[1], fsi.CommandLineArgs[2], fsi.CommandLineArgs[3], fsi.CommandLineArgs[4]

let kindOf (words: string) =
    if words.Contains "ounds of movement" then "sounds"
    elif words.Contains "racks led" then "tracks"
    elif words.Contains "drag marks" then "drag"
    elif words.Contains "torn cloth" then "cloth"
    elif words.Contains "commotion" then "commotion"
    elif words.Contains "noises" then "noises"
    else "lights"

let wayOf (turn: Saved.Turn) = turn.Page.Events |> List.tryPick (function WayFound(_, words, _) -> Some words | _ -> None)

let found =
    [ for run, story in Saved.stories runs do
          if String.CompareOrdinal(run, first) > 0 then
              let turns = Saved.turns (run, story)
              for turn in turns do
                  match wayOf turn with
                  | Some words ->
                      let after = turns |> List.filter (fun later -> later.Page.Number > turn.Page.Number) |> List.truncate 3
                      let before = turns |> List.filter (fun earlier -> earlier.Page.Number < turn.Page.Number) |> List.rev |> List.truncate 3 |> List.rev
                      {| Run = run; Story = $"{story.Scenario}/{story.Seed}"; Words = words; Turn = turn; Before = before; After = after |}
                  | None -> () ]
    |> List.distinctBy (fun one -> one.Turn.Page.Beat)

let shuffled = Array.ofList found
Random(3834).Shuffle shuffled
let named = shuffled |> List.ofArray |> List.mapi (fun index one -> $"F{index + 1:D4}", one)

// The beat without code's own sentence, wherever it stands.
let bare (words: string) (beat: string) = beat.Replace(words, "").Replace("  ", " ").Trim()

File.WriteAllLines(
    $"{out}/frames.tsv",
    named |> List.map (fun (id, one) -> String.concat "\t" [ id; one.Run; one.Story; string one.Turn.Page.Number; kindOf one.Words; string one.After.Length ]))

for index, part in named |> List.splitInto 3 |> List.indexed do
    [ for id, one in part do
          $"## {id}"
          for turn in one.Before do $"BEFORE, p{turn.Page.Number}: {turn.Page.Beat}"
          $"THIS PAGE: {bare one.Words one.Turn.Page.Beat}"
          for turn in one.After do $"LATER, p{turn.Page.Number}: {bare one.Words turn.Page.Beat}"
          "" ]
    |> fun lines -> File.WriteAllLines($"{out}/frames-{index + 1}.md", lines)

printfn $"{found.Length} pages"
found |> List.countBy (fun one -> kindOf one.Words) |> List.iter (fun (kind, count) -> printfn $"{count, 4}  {kind}")

printfn "ways told up to two pages before a hung thread began, and in it:"
for line in File.ReadAllLines threads |> Array.filter (_.StartsWith("new")) do
    let row = line.Split '\t'
    let story = RPGGen.Eval.StoryJudge.readStories (Path.Combine(runs, row[1])) |> Result.defaultWith failwith |> List.find (fun story -> story.Scenario = row[2] && story.Seed = int row[3])
    let ways =
        Saved.turns (row[1], story)
        |> List.filter (fun turn -> turn.Page.Number >= int row[4] - 2 && turn.Page.Number <= int row[5])
        |> List.choose (fun turn -> wayOf turn |> Option.map (fun words -> $"p{turn.Page.Number} {words}"))
    let ways = String.concat " | " ways
    printfn $"{row[2]}/{row[3]} {row[4]}-{row[5]} {row[6]}: {ways}"
