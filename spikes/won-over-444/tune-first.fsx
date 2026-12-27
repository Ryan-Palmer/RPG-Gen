// #444, the day limit: did the line that lost its roll ask for the same thing? Wordings side by side, on pairs whose new
// line goes for the secret and whose old line got no sure YES.   dotnet fsi <folder>/tune-first.fsx <pairs.jsonl> <out.jsonl>     (Gemma, through gpu.sh)
#load "refs.fsx"
open System.IO
open System.Net.Http
open System.Text.Json
open System.Threading
open RPGGen.Core
open RPGGen.Engine
let engine = Shared.create (new HttpClient()) Llm.defaults
// As in NotebookPrompts, where it is private.
let yesNo (question: string) (yes: string) (no: string) (order: string list) =
    let options = Map [ "YES", yes; "NO", no ]
    let words = System.String.Join(", ", order)
    String.concat "\n" (question :: (order |> List.map (fun word -> $"{word}: {options[word]}")) @ [ $"Answer with one word: {words}." ])
let rule = "You help run a D&D 5e storybook game. You read two lines that the player wrote to the same person on one day, and say whether the second asks again for what the first had already asked them to tell."
let again (name: string) (first: string) (second: string) (order: string list) =
    $"The first line: {first}\nThe second line: {second}\n"
    + yesNo
        $"Did the first line already ask {name} to tell what the second line asks for?"
        $"the first line asked or pressed {name} to tell something, and the second line is after the same thing, in the same or in other words"
        $"the first line asked {name} to tell nothing: it offered peace, threatened, haggled, begged, warned or gave an order; or it asked about something else"
        order
let toldRule = "You help run a D&D 5e storybook game. You read one line that the player wrote, and say whether it asks a person to tell something."
let toTell (name: string) (first: string) (order: string list) =
    $"The player wrote: {first}\n"
    + yesNo
        $"Does this line ask or press {name} to tell or explain something?"
        $"it wants an answer from {name}: who, what, why or where, or the truth"
        $"it wants no answer: it offers peace, tells {name} to do something, haggles, asks for a thing or a favour, warns or says goodbye"
        order
let rows =
    [ for line in File.ReadAllLines fsi.CommandLineArgs[1] do
        use document = JsonDocument.Parse line
        let field (name: string) = document.RootElement.GetProperty(name).GetString() |> string
        let ask rule question =
            [ for order in QuestionPrompts.yesNoOrders ->
                (Shared.askSecretOdds engine "sameaskcheck" rule (question order) [ "YES"; "NO" ] CancellationToken.None).Result
                |> fst |> Option.bind (Map.tryFind "YES") |> Option.defaultValue -1.0 |> fun share -> System.Math.Round(share, 2) ]
        {| Id = field "id"; Want = field "want"; First = field "first"; Second = field "second"
           Old = ask NotebookPrompts.sameAskRule (NotebookPrompts.sameAskQuestion (field "name") (field "before") (field "first") (field "refused") (field "second"))
           Again = ask rule (again (field "name") (field "first") (field "second"))
           Tell = ask toldRule (toTell (field "name") (field "first")) |} ]
File.WriteAllLines(fsi.CommandLineArgs[2], rows |> List.map Json.serialize)
let yes odds = odds |> List.forall (fun share -> share >= 0.8)
for name, closes in [ "old", (fun (o, _, _) -> yes o); "again", (fun (_, a, _) -> yes a); "tell and old", (fun (o, _, t) -> yes o && yes t); "tell and again", (fun (_, a, t) -> yes a && yes t) ] do
    let count want = rows |> List.filter (fun row -> row.Want = want) |> List.map (fun row -> closes (row.Old, row.Again, row.Tell)) |> fun all -> $"{all |> List.filter id |> List.length} of {all.Length}"
    let c, f = count "YES", count "NO"
    printfn $"{name}: second tries closed {c}; first asks closed {f}"
for row in rows do printfn $"{row.Want} {row.Id} old {row.Old} again {row.Again} tell {row.Tell}\n   1 {row.First}\n   2 {row.Second}"
