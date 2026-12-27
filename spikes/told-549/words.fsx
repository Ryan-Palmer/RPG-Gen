// #549: the share of an event's own words on the pages where the question said "it has happened". No model.
// Set A: the yeses of saved play (.run/549/shown.json, from shown.mjs). Set B: the labelled pages of spikes/event-469 and spikes/event-next-469.
//   dotnet fsi spikes/told-549/words.fsx
#load "../refs.fsx"
open System
open System.IO
open System.Text.Json

let stop = set [ "the"; "and"; "its"; "are"; "his"; "her"; "their"; "they"; "she"; "near"; "into"; "over"; "under"; "above"; "below"; "while"; "through"; "for"; "that"; "this"; "who"; "whose"; "with"; "from"; "one"; "two" ]
let words (text: string) =
    Text.RegularExpressions.Regex.Matches(text.ToLowerInvariant(), "[a-z]+")
    |> Seq.map _.Value |> Seq.filter (fun word -> word.Length > 2 && not (stop.Contains word)) |> Seq.map _.TrimEnd('s') |> Set.ofSeq
/// Word forms alike: one stem of four letters or more begins both.
let alike (one: string) (other: string) =
    one = other || (let n = min one.Length other.Length in n >= 4 && one.Substring(0, max 4 (n - 2)) = other.Substring(0, min other.Length (max 4 (n - 2))))
let share (what: string) (page: string) =
    let own, told = words what, words page
    let has = own |> Set.filter (fun word -> told |> Set.exists (alike word))
    float has.Count / float own.Count, Set.difference own has

let play =
    [ for row in JsonDocument.Parse(File.ReadAllText ".run/549/shown.json").RootElement.EnumerateArray() do
          let text (name: string) = row.GetProperty(name).GetString()
          text "run", row.GetProperty("n").GetInt32(), text "what", (text "q").Split("\n\nThe planned event").[0], float (Text.RegularExpressions.Regex.Match(text "odds", @"YES ([\d.]+)").Groups[1].Value) ]
    |> List.groupBy (fun (run, page, what, _, _) -> run, page, what)
    |> List.map (fun ((run, page, what), asked) -> run, page, what, (let (_, _, _, q, _) = asked.Head in q), asked |> List.forall (fun (_, _, _, _, yes) -> yes >= 0.9))
for run, page, what, q, yes in play |> List.filter (fun (_, _, _, _, yes) -> yes) do
    let has, missing = share what q
    printfn "%.2f %s p%d | %s | missing: %s" has run page what (String.concat " " missing)
let shares wanted = play |> List.filter (fun (_, _, _, _, yes) -> yes = wanted) |> List.map (fun (_, _, what, q, _) -> fst (share what q)) |> List.sort
printfn "NO shares: %A" (shares false |> List.countBy (fun x -> Math.Floor(x * 10.0) / 10.0))
