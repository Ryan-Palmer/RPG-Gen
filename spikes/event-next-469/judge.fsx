// docs/design/event-one-thing.md, step 1 again: the chosen wording (tune.fsx "shows", YES at 0.9 in both orders) on the pages of
// the first two probes (spikes/event-469), which it was not chosen on. "count" builds the set and asks nothing.
// dotnet fsi spikes/event-next-469/judge.fsx [count]
#load "../refs.fsx"
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/FSharp.Control.TaskSeq.dll"

open System
open System.IO
open System.Net.Http
open System.Text.Json
open System.Threading
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let private here = __SOURCE_DIRECTORY__
let private first = Path.Combine(here, "../event-469")
let private runs = "I:/Repos/RPGGen/evals/runs"

type Item =
    { Id: string
      What: string
      Line: string
      Page: string
      Told: bool }

let private lines (file: string) =
    [ for line in File.ReadAllLines(Path.Combine(first, file)) do
          if line.Trim() <> "" then
              line ]

let private cardsOf (file: string) =
    dict
        [ for card in JsonDocument.Parse(File.ReadAllText(Path.Combine(first, file))).RootElement.EnumerateArray() ->
              card.GetProperty("Card").GetInt32(), card.Clone() ]

let private addedOf (file: string) (field: string) =
    dict
        [ for line in lines file do
              let row = JsonDocument.Parse(line).RootElement
              row.GetProperty("Card").GetInt32(), row.GetProperty(field).GetString() ]

// Both readers' column, by its name, for each card; None when they differ or one of them said part.
let private readersOf (file: string) (one: string) (two: string) =
    let header = (lines file).Head.Split '\t'
    let at name = Array.findIndex ((=) name) header

    [ for line in (lines file).Tail do
          let cells = line.Split '\t'

          cells[0],
          match cells[at one], cells[at two] with
          | "YES", "YES" -> Some true
          | "NO", "NO" -> Some false
          | _ -> None ]
    |> dict

let private stories = Collections.Generic.Dictionary<string, _>()

let private pageOf (card: JsonElement) =
    let text (name: string) = card.GetProperty(name).GetString()
    let run = text "Run"

    if not (stories.ContainsKey run) then
        match Images.readSet (Path.Combine(runs, run, "pages.jsonl")) with
        | Error error -> failwithf "%A" error
        | Ok found -> stories[run] <- List.ofSeq found

    stories[run]
    |> List.pick (fun (scenario, seed, pages) ->
        if scenario = text "Scenario" && string seed = text "Seed" then
            pages |> Seq.tryFind (fun page -> page.Number = card.GetProperty("Page").GetInt32())
        else
            None)

let private item (id: string) (card: JsonElement) (added: string) (told: bool) : Item =
    let page = pageOf card

    { Id = id
      What = card.GetProperty("What").GetString()
      Line = page.Input
      Page =
        if added = "" then
            page.Narration
        else
            $"{page.Narration}\n\n{added}"
      Told = told }

// The first probe: the page before the added paragraph (paper.tsv, cards P1 to P30), and the two together
// (told when either part was told by both readers; untold when both parts were untold by both).
let private probeOne =
    let cards = cardsOf "set.json"
    let added = addedOf "out.jsonl" "Told"
    let before = readersOf "paper.tsv" "told1" "told2"
    let paragraph = readersOf "verdicts.tsv" "told1" "told2"

    [ for KeyValue(number, card) in cards do
          let page = before[$"P{number}"]

          match page with
          | Some told -> yield item $"one-{number}" card "" told
          | None -> ()

          match page, paragraph[string number] with
          | Some true, _
          | _, Some true -> yield item $"one-{number}-added" card added[number] true
          | Some false, Some false -> yield item $"one-{number}-added" card added[number] false
          | _ -> () ]

// The second probe: the page with its added paragraph, where both readers found it told. Where they found the
// paragraph did not tell it, nobody judged the page before it, so the card is left out.
let private probeTwo =
    let cards = cardsOf "set2.json"
    let added = addedOf "out2.jsonl" "Paragraph"

    [ for KeyValue(number, told) in readersOf "read2.tsv" "told1" "told2" do
          if told = Some true then
              let card = int number
              yield item $"two-{card}-added" cards[card] added[card] true ]

let private items = probeOne @ probeTwo

printfn
    "told %d, not told %d"
    (items |> List.filter _.Told |> List.length)
    (items |> List.filter (not << _.Told) |> List.length)

let private http = new HttpClient(Timeout = TimeSpan.FromMinutes 5.0)

let private engine =
    { Shared.create http Llm.defaults with
        Notebook = true }

let private rule =
    "You read one page of a D&D storybook and what its players wrote. You know only what they say. A planned event has happened on a page when the page shows it take place, begin, or be so, in the page's own words and details. A person or thing in it may go by another description. Only a sign that it may come is not it."

let private question (item: Item) (order: string list) =
    let options =
        Map
            [ "YES", "the page shows it, or its start"
              "NO", "the page does not show it: it is missing, or there is only a hint" ]

    String.concat
        "\n"
        ([ $"The players wrote: {item.Line}"
           $"The page:\n{item.Page}"
           ""
           $"The planned event: {item.What}"
           "Does this page show the planned event happen, or its start?"
           "" ]
         @ QuestionPrompts.optionLines options order
         @ [ QuestionPrompts.oneWord order ])

if fsi.CommandLineArgs.Length = 1 then
    let rows =
        [ for item in items do
              let odds =
                  (Shared.yesNoOdds engine "toldcheck" rule (question item) CancellationToken.None).Result

              yield
                  {| Id = item.Id
                     Told = item.Told
                     Yes = odds |> List.map (Option.map (fun map -> map["YES"]) >> Option.toNullable)
                     Called = Odds.allAtLeast 0.9 [ "YES"; "NO" ] "YES" odds |} ]

    File.WriteAllLines(Path.Combine(here, "judge.jsonl"), [ for row in rows -> JsonSerializer.Serialize row ])

    for told in [ true; false ] do
        let pages = rows |> List.filter (fun row -> row.Told = told)
        printfn "told %b: called told %d of %d" told (pages |> List.filter _.Called |> List.length) pages.Length

    for row in rows do
        if row.Told <> row.Called then
            printfn "miss: %s, readers %b, yes %A" row.Id row.Told row.Yes
