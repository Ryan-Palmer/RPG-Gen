/// #450, offline: after a put-down that the state missed, which later lines name the thing, and has the party moved on by then? No model.
///   dotnet fsi spikes/where-things-455/after.fsx <key.jsonl> <1-based numbers,...>
#load "../condition-sources-281/pages.fsx"

open System.IO
open System.Text.Json
open RPGGen.Core
open Pages

let lines = File.ReadAllLines fsi.CommandLineArgs[1]

for number in fsi.CommandLineArgs[2].Split ',' |> Array.map int do
    let row = JsonDocument.Parse(lines[number - 1]).RootElement
    let text (name: string) = row.GetProperty(name).GetString() |> string
    let page = row.GetProperty("Page").GetInt32()
    let story =
        load ((=) (text "Run"))
        |> List.filter (fun turn -> turn.Scenario = text "Scenario" && turn.Seed = row.GetProperty("Seed").GetInt32())
    let start = story |> List.find (fun turn -> turn.Page.Number = page)
    let item = start.Before.Items.Values |> Seq.find (fun item -> Id.item item.Id = text "Item")
    let leftThatPage = (Evolve.fold start.Before (Evolve.pageEvents start.Page)).PartyLocation <> start.Before.PartyLocation
    let later = story |> List.filter (fun turn -> turn.Page.Number > page)
    printfn "%d %s, %d later pages, party moved on the same page: %b" number item.Name later.Length leftThatPage
    for turn in later do
        let acts = turn.Page.Actions |> List.exists (fun act -> Cues.namesThing act.Intent item)
        if Cues.namesThing turn.Page.Input item || acts then
            printfn "   p%d %s | %s" turn.Page.Number (if turn.Before.PartyLocation = start.Before.PartyLocation then "same place" else "MOVED ON") (turn.Page.Input.Substring(0, min 170 turn.Page.Input.Length))
