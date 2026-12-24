// #393: the rewritten pages of the known rows beside the last page, for blind readers, and what they copy from it. No model.
//   dotnet fsi spikes/same-images-381/known-read.fsx make <packet folder> <run folder of beats.fsx play known>
//   dotnet fsi spikes/same-images-381/known-read.fsx score <packet folder> <answers.jsonl> [<second answers.jsonl>]
#load "arms.fsx"

open System
open System.IO
open RPGGen.Engine
open RPGGen.Eval
open Common
open Arms

type Row = { Story: string; Number: int; Input: string; Text: string }

type Known =
    { Id: string
      Run: string
      Scenario: string
      Seed: int
      Page: int }

type Key = { Id: string; Arm: string }
type Answer = { Id: string; Contradicts: bool; Weight: int }

let packet = fsi.CommandLineArgs[2]
let keyFile = Path.Combine(packet, "key.json")
let order = [ "today"; "lastbeat"; "lastparagraph"; "lastpage" ]

if fsi.CommandLineArgs[1] = "make" then
    let random = Random 393

    let told =
        order
        |> List.collect (fun arm ->
            Jsonl.read<Row> (Path.Combine(fsi.CommandLineArgs[3], arm + "-place.jsonl")) |> orFail |> List.map (fun row -> arm, row))

    let lastPages =
        File.ReadAllText(Path.Combine(__SOURCE_DIRECTORY__, "last-page-known.json"))
        |> Json.deserialize<Known list>
        |> orFail
        |> List.map (fun known ->
            let story =
                StoryJudge.readStories (Path.Combine(runs, known.Run))
                |> orFail
                |> List.find (fun story -> story.Scenario = known.Scenario && story.Seed = known.Seed)

            known.Id, (story.Pages |> List.find (fun page -> page.Number = known.Page - 1)))
        |> Map.ofList

    printfn "Four-word phrases of the page that the last page has:"

    for arm, rows in told |> List.groupBy fst do
        let share (text: Row -> string) = 100.0 * (rows |> List.averageBy (fun (_, row) -> ProseMetrics.echoRate [ text row ] row.Text))
        printfn $"  {arm}: {share (fun row -> lastPages[row.Story].Narration):F1}%% of the page, {share (fun row -> lastPages[row.Story].Beat):F1}%% of its beat"

    let sections =
        told
        |> List.groupBy (fun (_, row) -> row.Story)
        |> List.randomShuffleWith random
        |> List.mapi (fun index (story, rows) ->
            let rows = rows |> List.randomShuffleWith random |> List.mapi (fun at (arm, row) -> { Id = $"K{index + 1}.{at + 1}"; Arm = arm }, row.Text)
            let input = (told |> List.find (fun (_, row) -> row.Story = story) |> snd).Input
            let pages = rows |> List.map (fun (key, text) -> $"## {key.Id}\n{text}\n") |> String.concat "\n"
            List.map fst rows, $"# K{index + 1}\nTHE LAST PAGE: {lastPages[story].Narration}\n\nTHE PLAYER WROTE: {input}\n\n{pages}")

    Directory.CreateDirectory packet |> ignore
    File.WriteAllText(Path.Combine(packet, "pages.md"), sections |> List.map snd |> String.concat "\n")
    File.WriteAllText(keyFile, sections |> List.collect fst |> Json.serialize)
    printfn $"{sections.Length} rows, {told.Length} pages"
else
    let keys = File.ReadAllText keyFile |> Json.deserialize<Key list> |> orFail

    let readers =
        fsi.CommandLineArgs[3..]
        |> List.ofArray
        |> List.map (fun file -> Jsonl.read<Answer> file |> orFail |> List.map (fun answer -> answer.Id, answer) |> Map.ofList)

    for reader in readers do
        if Set.ofSeq reader.Keys <> (keys |> List.map _.Id |> Set.ofList) then
            failwith "the answers are not one for each page"

    for arm in order do
        let ids = keys |> List.filter (fun key -> key.Arm = arm) |> List.map _.Id

        for index, reader in List.indexed readers do
            let found = ids |> List.filter (fun id -> reader[id].Contradicts)
            let rows = found |> List.map (fun id -> id.Split('.')[0]) |> List.distinct
            let heavy = found |> List.filter (fun id -> reader[id].Weight >= 2) |> List.length
            printfn $"{arm}, reader {index + 1}: {found.Length} of {ids.Length} pages, on {rows.Length} rows; {heavy} of weight 2 or 3"

    match readers with
    | [ one; two ] ->
        let agree = keys |> List.filter (fun key -> one[key.Id].Contradicts = two[key.Id].Contradicts) |> List.length
        printfn $"the readers agree on {agree} of {keys.Length}"

        for arm in order do
            let both = keys |> List.filter (fun key -> key.Arm = arm && one[key.Id].Contradicts && two[key.Id].Contradicts)
            printfn $"  {arm}: both say so on {both.Length}"
    | _ -> ()
