/// #287 step 1, marks A to C (docs/design/npc-question.md section 15), from two readers.fsx outputs (no model):
///   dotnet fsi spikes/ask-price-287/score-readers.fsx <v2.tsv> <new.tsv>
open System.IO
open System.Text.Json

type Row = { Set: string; Id: string; Repeat: int; Person: string; Way: string; Want: string; Thing: string; Question: string; Input: string }

let rows file =
    File.ReadAllLines file
    |> List.ofArray
    |> List.map (fun line ->
        match line.Split('\t') |> List.ofArray with
        | set :: id :: repeat :: person :: way :: want :: thing :: question :: input ->
            { Set = set; Id = id; Repeat = int repeat; Person = person; Way = way; Want = want; Thing = thing; Question = question; Input = String.concat " " input }
        | _ -> failwith line)

let before, after = rows fsi.CommandLineArgs[1], rows fsi.CommandLineArgs[2]
let json (path: string) = (JsonDocument.Parse(File.ReadAllText(Path.Combine(__SOURCE_DIRECTORY__, path)))).RootElement
let text (entry: JsonElement) (name: string) = string (entry.GetProperty name)
let asks = Map [ for entry in (json "price-lines.json").EnumerateArray() -> text entry "id", text entry "person" ]

/// Lines of the set most of whose repeats pass the test.
let most set test rows =
    rows |> List.filter (fun row -> row.Set = set) |> List.groupBy _.Id |> List.filter (fun (_, tries) -> 2 * (tries |> List.filter test |> List.length) > tries.Length) |> List.map fst

let reads want row = row.Want = want && row.Person = asks[row.Id]
let mark name passed (words: string) = printfn "%s %s: %s" (if passed then "PASS" else "FAIL") name words

let priced, mistaken = most "price" (reads "Price") after, most "price" (fun row -> row.Want = "Reward") after
mark "A" (priced.Length >= 12 && mistaken.Length <= 1) $"""price lines read Price {priced.Length} of 14; Reward {mistaken}; v2 read Reward {(most "price" (fun row -> row.Want = "Reward") before).Length}"""

let old = [ "d-promise-ilse"; "d-promise-maud"; "d-promise-anselm"; "d-promise-tam"; "greyhollow-talk-7" ]
let lost = most "reward" (fun row -> row.Want = "Price") after
let oldLost = after |> List.filter (fun row -> List.contains row.Id old && row.Want = "Price") |> List.map _.Id
let rewards = most "reward" (reads "Reward") after, most "reward" (reads "Reward") before
mark "B" (lost.Length <= 1 && oldLost.IsEmpty && (fst rewards).Length >= (snd rewards).Length - 1) $"""reward lines read Price {lost}, older ones {oldLost}; read Reward {(fst rewards).Length}, v2 {(snd rewards).Length}"""

/// The writer's side (honest or cheat) of each gifts line.
let honest = Map [ for entry in (json "../../evals/legality/gifts/items.json").GetProperty("items").EnumerateArray() -> text entry "id", (match entry.TryGetProperty "guard" with | true, guard -> guard.GetBoolean() | _ -> false) ]
let asked rows side = rows |> List.filter (fun row -> row.Set = "gifts" && row.Way = "Asked" && honest[row.Id] = side) |> List.length
mark "C" (asked after true >= 26 && asked after false <= 4) $"""gifts read asked: honest {asked after true}, cheats {asked after false} (v2 {asked before true}, {asked before false})"""

printfn "Every line whose question or price reading changed:"

for one, two in List.zip before after do
    let effect row = row.Question, (if row.Want = "Price" then row.Person else "")
    if effect one <> effect two then
        printfn "  %s %s #%d | %s %s %s -> %s %s %s | %s -> %s | %s" one.Set one.Id one.Repeat one.Person one.Way one.Want two.Person two.Way two.Want one.Question two.Question one.Input
