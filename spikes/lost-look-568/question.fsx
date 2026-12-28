// #568: the question alone, on the 60 pages of `question`, as play asks it. Gemma, through gpu.sh, about a minute.
//   dotnet fsi spikes/lost-look-568/question.fsx <runs folder> <out.tsv>
// Right: an answer that either blind labeller gave (TIME is SLOW, CLOSER is NEAR). An answer that is not clear counts as wrong,
// but it gives no line and does no harm, so it is counted apart too.
#load "../story-bugs/saved.fsx"
open System.IO
open System.Net.Http
open System.Threading
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let runs, out = fsi.CommandLineArgs[1], fsi.CommandLineArgs[2]
let engine = Shared.create (new HttpClient()) Llm.defaults
let word label = match label with "TIME" -> "SLOW" | "CLOSER" -> "NEAR" | other -> other
let labels name =
    File.ReadAllLines $"spikes/lost-look-568/labels-question-{name}.txt"
    |> Array.map (fun line -> let parts = line.Split ' ' in parts[0], parts |> Array.skip 1 |> Array.map word |> Set.ofArray)
    |> Map.ofArray
let one, two = labels "a", labels "b"

let rows = File.ReadAllLines "spikes/lost-look-568/sets.tsv" |> Array.map (_.Split('\t')) |> Array.filter (fun row -> row[0] = "question")
let answers =
    [ for index, row in Array.indexed rows do
          let story =
              StoryJudge.readStories (Path.Combine(runs, row[2]))
              |> Result.defaultWith failwith
              |> List.find (fun story -> $"{story.Scenario}/{story.Seed}" = row[3])
          let turn = Saved.turns (row[2], story) |> List.find (fun turn -> turn.Page.Number = int row[4])
          let looks =
              turn.Page.Actions |> List.filter (fun action -> LostLook.lost turn.Before [ action, turn.Page.Rolls |> List.filter (function Checked(who, _, _, _, _) -> who = action.Actor | _ -> false) ] <> [])
          for place, look in List.indexed looks do
              let lacks, calls = (SideQuestions.askLacks engine turn.Before turn.Earlier [ look, turn.Page.Rolls ] CancellationToken.None).Result
              let id = $"""F{index + 1:D2}{"abcdef"[place]}"""
              let answer =
                  match lacks with
                  | (_, lack) :: _ -> LostLook.answers |> List.find (snd >> (=) lack) |> fst
                  | [] -> "-"
              id, answer, calls |> List.sumBy _.Seconds ]

let judged =
    answers
    |> List.map (fun (id, answer, seconds) ->
        let right = Set.union (one.TryFind id |> Option.defaultValue Set.empty) (two.TryFind id |> Option.defaultValue Set.empty)
        id, answer, right, (right.Contains answer || (answer = "-" && right.Contains "NONE")), seconds)
let count test = judged |> List.filter test |> List.length
File.WriteAllLines(out, judged |> List.map (fun (id, answer, right, isRight, seconds) -> $"""{id}	{answer}	{String.concat "," right}	{isRight}	{seconds:F2}"""))
printfn $"""looks {judged.Length}; right {count (fun (_, _, _, isRight, _) -> isRight)}; no line {count (fun (_, answer, _, _, _) -> answer = "-")}; a wrong line {count (fun (_, answer, _, isRight, _) -> not isRight && answer <> "-")}; median seconds {judged |> List.map (fun (_, _, _, _, seconds) -> seconds) |> List.sort |> List.item (judged.Length / 2):F2}"""
