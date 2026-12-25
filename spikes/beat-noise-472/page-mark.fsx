// How far a page's ending follows its beat's, and the least fall that a mark on the page can show (beat-noise.md, section 4). No model.
//   dotnet fsi spikes/beat-noise-472/page-mark.fsx <run folder of 20261224-155452-387-tune1>
// Head's two runs only: "head" and "again" (head2.jsonl). An answer is matched to its page by the end of the page's text.
#load "../same-images-381/common.fsx"

open System.IO
open System.Text.Json
open System.Text.RegularExpressions
open RPGGen.Engine
open RPGGen.Eval
open Common

type Told = { Story: string; Number: int; Text: string }
type Answer = { Beat: string; Page: string }
type Reading = { Arm: string; Page: string * int; Answers: Answer list }

let run = fsi.CommandLineArgs[1]
let readers = Path.Combine(run, "readers")
let squeeze (text: string) = Regex.Replace(text.Trim(), @"\s+", " ")

let key =
    use file = JsonDocument.Parse(File.ReadAllText(Path.Combine(readers, "key.json")))
    [ for entry in file.RootElement.GetProperty("Endings").EnumerateArray() -> string (entry.GetProperty "Arm") ]

let items =
    Regex.Split(File.ReadAllText(Path.Combine(readers, "endings.md")).Replace("\r", ""), @"\n\n(?=\[?#*\s*\d+)")
    |> List.ofArray
    |> List.map squeeze

let answersOf (name: string) = Jsonl.read<Answer> (Path.Combine(readers, $"kinds-{name}.jsonl")) |> orFail

let told =
    Map
        [ for arm, file in [ "head", "head.jsonl"; "again", "head2.jsonl" ] ->
              arm, Jsonl.read<Told> (Path.Combine(run, file)) |> orFail ]

let ending (text: string) =
    let line = squeeze text
    line.Substring(max 0 (line.Length - 60))

let readings =
    List.zip (List.zip key items) (List.zip (answersOf "a") (answersOf "b"))
    |> List.filter (fun ((arm, _), _) -> arm <> "new")
    |> List.map (fun ((arm, item), (first, second)) ->
        let page = told[arm] |> List.find (fun page -> item.Contains(ending page.Text))
        { Arm = arm; Page = (page.Story, page.Number); Answers = [ first; second ] })

let isSign (kind: string) = kind = "sign"
let isEmpty (kind: string) = kind = "sign" || kind = "mood"
let share (test: 'item -> bool) (list: 'item list) = 100.0 * float (list |> List.filter test |> List.length) / float list.Length

for name, test in [ "sign", isSign; "mood", (fun kind -> kind = "mood"); "other", (isEmpty >> not); "not a sign", (isSign >> not) ] do
    let group = readings |> List.collect _.Answers |> List.filter (fun answer -> test answer.Beat)
    printfn $"beat ends on {name}: {group.Length} readings; page ends on a sign {share (fun (answer: Answer) -> isSign answer.Page) group:F0}%%, empty {share (fun (answer: Answer) -> isEmpty answer.Page) group:F0}%%"

for name, test in [ "sign", isSign; "empty", isEmpty ] do
    let values arm =
        Map [ for reading in readings do
                  if reading.Arm = arm then
                      reading.Page, share (fun (answer: Answer) -> test answer.Page) reading.Answers / 100.0 ]

    let head, again = values "head", values "again"
    let pages = head |> Map.keys |> Seq.filter again.ContainsKey |> List.ofSeq
    let apart = pages |> List.averageBy (fun page -> (head[page] - again[page]) ** 2.0)
    printfn $"page {name}: {pages.Length} pages, head {100.0 * List.averageBy (fun page -> head[page]) pages:F0}%%, again {100.0 * List.averageBy (fun page -> again[page]) pages:F0}%%"

    for count in [ 120; 240 ] do
        let error = 100.0 * sqrt (apart / 2.0 / float count)
        printfn $"  {count} pages, each build twice: standard error {error:F1}, least fall shown {2.0 * error:F1}"
