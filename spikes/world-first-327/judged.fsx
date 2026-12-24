// #327 offline: does counting shared plot words tell a retold story from a new one? #223's 124 plan pairs carry fresh
// readers' verdicts (spikes/sequel-books-223/same-story.json). Prints the chance that a pair called the same story shares
// more words than a pair called new (0.5 is a coin), with and without the names taken out.
// Usage: dotnet fsi spikes/world-first-327/judged.fsx
open System.IO
open System.Text.Json.Nodes
open System.Text.RegularExpressions
let set' = nonNull (JsonNode.Parse(File.ReadAllText "spikes/sequel-books-223/same-story.json")) :?> JsonArray
let labels = Regex @"What it is about:|The question it answers:|An act:|The danger in it:|which wants:"
let words (lines: JsonNode) =
    let text = (lines :?> JsonArray) |> Seq.map string |> String.concat " "
    [ for found in Regex.Matches(labels.Replace(text, " ").ToLowerInvariant(), @"\p{L}{4,}") -> found.Value ] |> Set.ofList
let rows = [ for row in set' |> Seq.choose Option.ofObj -> (nonNull row["Same"]).GetValue<bool>(), words (nonNull row["First"]), words (nonNull row["Next"]) ]
let docs = rows |> List.collect (fun (_, a, b) -> [ a; b ])
let weight = docs |> Seq.collect id |> Seq.countBy id |> Seq.map (fun (word, n) -> word, log (float docs.Length / float n)) |> Map.ofSeq
let sum = Seq.sumBy (fun word -> weight[word])
let score (a, b) = sum (Set.intersect a b) / sum (Set.union a b)
let same = rows |> List.filter (fun (s, _, _) -> s) |> List.map (fun (_, a, b) -> score (a, b))
let fresh = rows |> List.filter (fun (s, _, _) -> not s) |> List.map (fun (_, a, b) -> score (a, b))
let chance = List.average [ for s in same do for n in fresh -> if s > n then 1.0 elif s = n then 0.5 else 0.0 ]
printfn $"{same.Length} same, {fresh.Length} new; mean overlap {List.average same:F3} against {List.average fresh:F3}; chance {chance:F2}"
