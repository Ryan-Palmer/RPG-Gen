// #548: every saved join question about typed words, with who was asked, how they stood to the party then, and what became of it. No model.
//   dotnet fsi spikes/give-up-548/joins.fsx <all.tsv>
#load "../story-bugs/saved.fsx"

open System.IO
open System.Text.Json
open System.Text.RegularExpressions
open RPGGen.Core

let root = "I:/Repos/RPGGen/evals/runs"

type Asked =
    { Number: int
      Who: string
      Input: string
      Odds: string }

let questions (file: string) =
    File.ReadLines file
    |> Seq.filter _.Contains("\"joincheck\"")
    |> Seq.choose (fun line ->
        use call = JsonDocument.Parse line
        let text (name: string) =
            match call.RootElement.TryGetProperty name with
            | true, value when value.ValueKind = JsonValueKind.String -> value.GetString()
            | _ -> ""
        let question = text "Question"
        let who = Regex.Match(question, @"Do these words ask (.*?) to become one of the party")
        let input = Regex.Match(question, @"The player writes: (.*?)\nDo these words", RegexOptions.Singleline)

        if who.Success && input.Success then
            Some
                { Number = call.RootElement.GetProperty("Number").GetInt32()
                  Who = who.Groups[1].Value
                  Input = input.Groups[1].Value
                  Odds = text "Odds" }
        else
            None)
    |> List.ofSeq

let share (word: string) (odds: string) =
    let found = Regex.Match(odds, word + @" ([\d.]+)")
    if found.Success then float found.Groups[1].Value else 0.0

let rows =
    Directory.GetDirectories root
    |> Array.sort
    |> Seq.filter (fun run -> Directory.Exists $"{run}/stories")
    |> Seq.collect (fun run ->
        let asked =
            Directory.GetDirectories $"{run}/stories"
            |> Seq.filter (fun story -> File.Exists $"{story}/calls.jsonl")
            |> Seq.map (fun story -> Path.GetFileName story, questions $"{story}/calls.jsonl")
            |> Seq.filter (snd >> List.isEmpty >> not)
            |> Map.ofSeq

        let turns =
            if asked.IsEmpty then
                Map.empty
            else
                match RPGGen.Eval.StoryJudge.readStories run with
                | Ok stories ->
                    stories
                    |> List.collect (fun story ->
                        Saved.turns (run, story)
                        |> List.map (fun turn -> ($"{story.Scenario}-s{story.Seed}", turn.Page.Number), turn))
                    |> Map.ofList
                | Error _ -> Map.empty

        [ for KeyValue(story, questions) in asked do
              for (number, who, input), calls in questions |> List.groupBy (fun one -> one.Number, one.Who, one.Input) do
                  let turn = turns.TryFind(story, number)

                  let person =
                      turn
                      |> Option.bind (fun turn ->
                          turn.Before.Characters.Values
                          |> Seq.filter (fun person -> person.Name = who && person.Location = turn.Before.PartyLocation)
                          |> Seq.tryHead)

                  let stand = person |> Option.map (fun person -> $"{person.Attitude}") |> Option.defaultValue "?"

                  let became =
                      turn
                      |> Option.map (fun turn ->
                          turn.Page.Events
                          |> List.tryPick (function
                              | JoinRefused _ -> Some "refused"
                              | CompanionJoined _ -> Some "party changed"
                              | _ -> None)
                          |> Option.defaultValue "-")
                      |> Option.defaultValue "?"

                  let animal = person |> Option.exists World.isAnimal
                  let orders = calls |> List.map (fun call -> share "YES" call.Odds)
                  let isYes = orders.Length >= 2 && List.forall (fun odds -> odds >= 0.8) orders
                  let isNo = share "NO" calls.Head.Odds >= 0.8
                  let read = if isYes then "YES" elif isNo then "NO" else "DOUBT"
                  Path.GetFileName run, story, number, who, stand, animal, read, became, orders, input ])
    |> Seq.distinctBy (fun (_, _, _, who, stand, _, read, _, orders, input) -> who, stand, read, orders, input)
    |> List.ofSeq

File.WriteAllLines(
    fsi.CommandLineArgs[1],
    rows
    |> List.map (fun (run, story, number, who, stand, animal, read, became, orders, input) ->
        let input = input.Replace("\n", " ")
        $"{read}\t{stand}\t{animal}\t{became}\t{run}\t{story}\tp{number}\t{who}\t{orders}\t{input}")
)

printfn $"{rows.Length} different questions"

for (read, stand, animal), same in rows |> List.countBy (fun (_, _, _, _, stand, animal, read, _, _, _) -> read, stand, animal) |> List.sort do
    printfn $"{read} {stand} animal={animal}: {same}"

printfn "the same, each person and line once:"

rows
|> List.distinctBy (fun (_, _, _, who, stand, animal, read, _, _, input) -> who, stand, animal, read, input)
|> List.countBy (fun (_, _, _, _, stand, _, read, _, _, _) -> read, stand)
|> List.sort
|> List.iter (fun ((read, stand), count) -> printfn $"{read} {stand}: {count}")
