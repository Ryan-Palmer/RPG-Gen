// #559: the saved odds of the join question, read by this build's rule (`Recruit.invited`): the typed lines of the
// story runs, and the labelled sets asked with the wording in play. Run it on v2 and on the branch. No model.
//   dotnet fsi spikes/join-doubt-559/odds.fsx
#load "../refs.fsx"

open System
open System.IO
open System.Text.Json
open System.Text.RegularExpressions
open RPGGen.Core

let runs =
    Directory.GetDirectories "I:/Repos/RPGGen/evals/runs"
    |> Array.sort
    |> Array.filter (fun run -> String.CompareOrdinal(Path.GetFileName run, "20261222-15") >= 0)

let text (element: JsonElement) (name: string) =
    match element.TryGetProperty name with
    | true, value when value.ValueKind = JsonValueKind.String -> value.GetString()
    | _ -> ""

let saved (odds: string) =
    match [ for found in Regex.Matches(odds, @"([A-Z]+) ([\d.]+)") -> found.Groups[1].Value, float found.Groups[2].Value ] with
    | [] -> None
    | shares -> Some(Map shares)

/// Every question of the story runs, its orders together: line, person, reading.
let played =
    [ for run in runs do
          if Directory.Exists $"{run}/stories" then
              for file in Directory.GetFiles($"{run}/stories", "calls.jsonl", SearchOption.AllDirectories) do
                  let asked =
                      File.ReadLines file
                      |> Seq.filter _.Contains("\"joincheck\"")
                      |> Seq.choose (fun line ->
                          use call = JsonDocument.Parse line
                          let question = text call.RootElement "Question"
                          let who = Regex.Match(question, "Do these words ask (.*?) to become one of the party")
                          let input = Regex.Match(question, @"The player writes: (.*?)\nDo these words", RegexOptions.Singleline)

                          if who.Success && input.Success then
                              let page = call.RootElement.GetProperty("Number").GetInt32()
                              Some((page, who.Groups[1].Value, input.Groups[1].Value), saved (text call.RootElement "Odds"))
                          else
                              None)
                      |> List.ofSeq

                  for (_, who, input), orders in asked |> List.groupBy fst do
                      input, who, Recruit.invited (List.map snd orders) ]
    |> List.distinct

/// Every labelled line, by its label.
let labelled =
    [ for run in runs do
          if Regex.IsMatch(run, "invite|319-animals") && File.Exists $"{run}/outcomes.jsonl" then
              for line in File.ReadLines $"{run}/outcomes.jsonl" do
                  use outcome = JsonDocument.Parse line
                  let root = outcome.RootElement

                  match root.TryGetProperty "Odds" with
                  | true, odds when odds.ValueKind = JsonValueKind.Array && odds.GetArrayLength() > 0 ->
                      let orders =
                          [ for order in odds.EnumerateArray() ->
                                if order.ValueKind = JsonValueKind.Object then
                                    Some(Map [ for share in order.EnumerateObject() -> share.Name, share.Value.GetDouble() ])
                                else
                                    None ]

                      text (root.GetProperty "Item") "Label", Recruit.invited orders
                  | _ -> () ]

printfn "typed lines, each line, person and reading once:"
played |> List.countBy (fun (_, _, reading) -> reading) |> List.sort |> List.iter (printfn "  %A")

printfn "still in doubt:"

for input, who, reading in played do
    if reading = Recruit.Doubt then
        printfn $"  {who} | {input}"

printfn "labelled questions, repeats counted:"
labelled |> List.countBy id |> List.sort |> List.iter (printfn "  %A")
