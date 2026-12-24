// #393: pages written again, beside the page before them, for blind readers, and what they copy from it. No model.
//   dotnet fsi spikes/same-images-381/last-page-read.fsx copied <set> <folder of <arm>.jsonl>
//   dotnet fsi spikes/same-images-381/last-page-read.fsx make <set> <folder of <arm>.jsonl> <packet folder>
//   dotnet fsi spikes/same-images-381/last-page-read.fsx score <packet folder> <answers.jsonl> [<second answers.jsonl>]
#load "arms.fsx"

open System
open System.IO
open System.Text.RegularExpressions
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval
open Common
open Arms

/// `LastPage`: the writers read the last page, so an arm cannot be taken for another.
type Row =
    { Story: string
      Number: int
      Input: string
      Text: string
      LastPage: bool }
type Key = { Id: string; Arm: string }

/// `Retells`: it tells what the page before told already as if it happened now.
type Answer =
    { Id: string
      Contradicts: bool
      Weight: int
      Retells: bool }

let part = fsi.CommandLineArgs[1]

/// The most words in a row that both texts have.
let longestRun (one: string) (two: string) =
    let words (text: string) = Regex.Matches(text.ToLowerInvariant(), @"[\p{L}']+") |> Seq.map _.Value |> Array.ofSeq
    let two = words two

    words one
    |> Array.fold
        (fun (before: int[], best) word ->
            let runs = Array.init two.Length (fun at -> if two[at] <> word then 0 elif at = 0 then 1 else before[at - 1] + 1)
            runs, max best (Array.fold max 0 runs))
        (Array.zeroCreate two.Length, 0)
    |> snd

/// The words in quotation marks, as one text.
let spoken (text: string) =
    Speakers.quotations text |> List.map (Speakers.text text) |> String.concat " | "

let told () =
    Directory.GetFiles(fsi.CommandLineArgs[3], "*.jsonl")
    |> List.ofArray
    |> List.sort
    |> List.collect (fun file ->
        Jsonl.read<Row> file |> orFail |> List.map (fun row -> Path.GetFileNameWithoutExtension file, row))

let lastPages () =
    pagesOf fsi.CommandLineArgs[2]
    |> List.map (fun turn -> (turn.Source.Code, turn.Number), (List.last turn.Previous).Narration)
    |> Map.ofList

if part = "copied" then
    let last = lastPages ()
    printfn "| Arm | pages | four-word phrases that the last page has | pages with 8 words in a row from it | most in a row | pages with 5 spoken words in a row that the last page says too |\n|---|---|---|---|---|---|"

    for arm, rows in told () |> List.groupBy fst do
        let texts = rows |> List.map (fun (_, row) -> last[row.Story, row.Number], row.Text)
        let share = 100.0 * (texts |> List.averageBy (fun (last, text) -> ProseMetrics.echoRate [ last ] text))
        let runs = texts |> List.map (fun (last, text) -> longestRun last text)
        let shown = rows |> List.filter (fun (_, row) -> row.LastPage) |> List.length
        printfn $"| {arm} | {rows.Length}, last page shown on {shown} | {share:F1}%% | {runs |> List.filter (fun run -> run >= 8) |> List.length} | {List.max runs} | {texts |> List.filter (fun (last, text) -> longestRun (spoken last) (spoken text) >= 5) |> List.length} |"
elif part = "make" then
    let random = Random 393
    let last = lastPages ()
    let packet = fsi.CommandLineArgs[4]

    let sections =
        told ()
        |> List.groupBy (fun (_, row) -> row.Story, row.Number)
        |> List.randomShuffleWith random
        |> List.mapi (fun index (page, rows) ->
            let input = (snd rows.Head).Input

            let rows =
                rows
                |> List.randomShuffleWith random
                |> List.mapi (fun at (arm, row) -> { Id = $"K{index + 1}.{at + 1}"; Arm = arm }, row.Text)

            let pages = rows |> List.map (fun (key, text) -> $"## {key.Id}\n{text}\n") |> String.concat "\n"
            List.map fst rows, $"# K{index + 1}\nTHE LAST PAGE: {last[page]}\n\nTHE PLAYER WROTE: {input}\n\n{pages}")

    Directory.CreateDirectory packet |> ignore
    File.WriteAllText(Path.Combine(packet, "pages.md"), sections |> List.map snd |> String.concat "\n")
    File.WriteAllText(Path.Combine(packet, "key.json"), sections |> List.collect fst |> Json.serialize)
    printfn $"{sections.Length} pages of the set, {sections |> List.sumBy (fst >> List.length)} tellings"
else
    let keys = File.ReadAllText(Path.Combine(fsi.CommandLineArgs[2], "key.json")) |> Json.deserialize<Key list> |> orFail

    let readers =
        fsi.CommandLineArgs[3..]
        |> List.ofArray
        |> List.map (fun file -> Jsonl.read<Answer> file |> orFail |> List.map (fun answer -> answer.Id, answer) |> Map.ofList)

    for reader in readers do
        if Set.ofSeq reader.Keys <> (keys |> List.map _.Id |> Set.ofList) then
            failwith "the answers are not one for each page"

    for arm, ids in keys |> List.groupBy _.Arm |> List.sortBy fst do
        for index, reader in List.indexed readers do
            let answers = ids |> List.map (fun key -> reader[key.Id])
            let found = answers |> List.filter _.Contradicts
            let rows = found |> List.map (fun answer -> answer.Id.Split('.')[0]) |> List.distinct
            let heavy = found |> List.filter (fun answer -> answer.Weight >= 2) |> List.length
            let retold = answers |> List.filter _.Retells |> List.length
            printfn $"{arm}, reader {index + 1}: {found.Length} of {ids.Length} go against the last page, on {rows.Length} rows; {heavy} of weight 2 or 3; {retold} tell it again"

    match readers with
    | [ one; two ] ->
        let same pick = keys |> List.filter (fun key -> pick one[key.Id] = pick two[key.Id]) |> List.length
        printfn $"of {keys.Length} the readers agree on {same _.Contradicts} (against) and {same _.Retells} (told again)"
    | _ -> ()
