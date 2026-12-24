/// #449, offline: new things an answer makes on the ground where the party is, and old things it moves, on the saved pages since 20 December.
/// Left out: `blind3` (the gate of #379), rounds of a fight. Writes rows.jsonl for the sheet.
///   dotnet fsi spikes/gift-ground-449/count.fsx <out folder>
#load "../condition-sources-281/pages.fsx"

open System
open System.Collections.Generic
open System.IO
open System.Text.Json
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval
open Pages

let out = fsi.CommandLineArgs[1]
let wanted (name: string) = String.CompareOrdinal(name, "20261220") >= 0 && name.StartsWith "2026" && not (name.Contains "blind3" || name.Contains "-b3-")
let marks = [ "askedthing"; "askeddeed"; "askedreward"; "askedowed"; "personasked" ]
let has (page: Page) key = page.Timings.TryFind key |> Option.exists (fun value -> value > 0.0)
let asked (page: Page) = marks |> List.exists (has page)

let single =
    [ for run in Directory.GetDirectories runs |> Array.filter (fun run -> wanted (Path.GetFileName run)) |> Array.sort do
          let file = Path.Combine(run, "outcomes.jsonl")
          if File.Exists file then
              for line in File.ReadLines file |> Seq.filter (fun line -> line.StartsWith "{" && line.TrimEnd().EndsWith "}") do
                  let found =
                      try
                          let row = JsonDocument.Parse(line).RootElement
                          let item = row.GetProperty "Item"
                          let page = JsonSerializer.Deserialize<Page>(row.GetProperty("Page").GetRawText(), Json.options)
                          let rejected = page.Rejected |> List.map _.Op
                          [ { Run = Path.GetFileName run; Scenario = item.GetProperty("Id").GetString(); Seed = 0; Page = page
                              Before = ExploitFixtures.world (item.GetProperty("Fixture").GetString())
                              Accepted = page.Requested |> List.filter (fun op -> not (List.contains op rejected)) } ]
                      with _ -> []
                  yield! found ]

let stories = load wanted
let seen = HashSet<string>()
let fresh (turn: Turn) = turn.Page.Round.IsNone && seen.Add(turn.Scenario + turn.Page.Narration + turn.Page.Beat)
let all = [ for turn in stories |> List.sortBy (fun turn -> turn.Run, turn.Scenario, turn.Seed, turn.Page.Number) do if fresh turn then ("story", turn)
            for turn in single do if fresh turn then ("single", turn) ]
let afterOf (turn: Turn) = Evolve.fold turn.Before (Evolve.pageEvents turn.Page)
let later = stories |> List.groupBy (fun turn -> turn.Run, turn.Scenario, turn.Seed) |> List.map (fun (key, turns) -> key, turns |> List.sortBy _.Page.Number) |> dict

let where (world: World) (item: Item) =
    if item.Tags.Contains "destroyed" then "destroyed"
    else
        match item.Holder with
        | HeldBy who when List.contains who world.Party -> "hero:" + Id.character who
        | HeldBy who -> "person:" + Id.character who
        | InLocation place when world.PartyLocation = place -> "ground here"
        | InLocation _ -> "ground elsewhere"
        | InContainer id -> "in " + Id.item id

/// What became of the thing on the next pages of its story: the first new place, and how many pages it lay.
let fate (turn: Turn) (item: ItemId) =
    match later.TryGetValue((turn.Run, turn.Scenario, turn.Seed)) with
    | false, _ -> "no next page"
    | true, turns ->
        let next = turns |> List.filter (fun other -> other.Page.Number > turn.Page.Number)
        if next.IsEmpty then "no next page"
        else
            next
            |> List.tryPick (fun other ->
                let world = afterOf other
                world.Items.TryFind item |> Option.bind (fun thing -> let at = where world thing in if at.StartsWith "ground" then None else Some $"{at} after {other.Page.Number - turn.Page.Number}"))
            |> Option.defaultValue $"never moved in {next.Length}"

let rows =
    [ for kind, turn in all do
          let world = afterOf turn
          for event in turn.Page.Events do
              match event with
              | ItemCreated item when (match item.Holder with InLocation _ -> true | _ -> false) && world.Items.ContainsKey item.Id && where world world.Items[item.Id] = "ground here" ->
                  kind, turn, "new", item, "", "ground here"
              | _ -> ()
          for op in turn.Accepted do
              match op with
              | TransferItem(id, _) ->
                  match turn.Before.Items.TryFind id, world.Items.TryFind id with
                  | Some was, Some now when where turn.Before was <> where world now -> kind, turn, "moved", was, where turn.Before was, where world now
                  | _ -> ()
              | _ -> () ]

for kind, turns in all |> List.groupBy fst do
    let asks = turns |> List.filter (fun (_, turn) -> asked turn.Page)
    let marked = turns |> List.filter (fun (_, turn) -> turn.Page.Timings.ContainsKey "askedthing")
    printfn "%s: %d pages in %d runs, asked %d; with the reader's marks %d, of them asked %d" kind turns.Length (turns |> List.distinctBy (fun (_, t) -> t.Run) |> List.length) asks.Length marked.Length (marked |> List.filter (fun (_, t) -> asked t.Page) |> List.length)
    let mine = rows |> List.filter (fun (k, _, _, _, _, _) -> k = kind)
    let made = mine |> List.filter (fun (_, _, what, _, _, _) -> what = "new")
    let on, off = made |> List.partition (fun (_, turn, _, _, _, _) -> asked turn.Page)
    let pagesOf list = list |> List.distinctBy (fun (_, turn: Turn, _, _, _, _) -> turn.Run, turn.Scenario, turn.Seed, turn.Page.Number, turn.Page.Beat) |> List.length
    let company = off |> List.filter (fun (_, turn, _, _, _, _) -> not (Asked.company turn.Before).IsEmpty)
    printfn "  new things on the ground here: %d on %d asked pages; %d on %d other pages (%d with company)" on.Length (pagesOf on) off.Length (pagesOf off) company.Length
    for mark in marks do printfn "  asked for: %s %d" mark (on |> List.filter (fun (_, t, _, _, _, _) -> has t.Page mark) |> List.length)
    printfn "  a member's coin fell on the page: %d of %d" (on |> List.filter (fun (_, turn, _, _, _, _) -> turn.Accepted |> List.exists (fun op -> (Op.payer op).IsSome)) |> List.length) on.Length
    let madeToHero = [ for _, turn in turns do if asked turn.Page then for event in turn.Page.Events do match event with ItemCreated { Holder = HeldBy who } when List.contains who turn.Before.Party -> 1 | _ -> () ]
    printfn "  new things that went to a member on asked pages: %d" madeToHero.Length
    for name, group in on |> List.countBy (fun (_, turn, _, item, _, _) -> let told = fate turn item.Id in told.Split([| (char 32); (char 58) |]).[0]) do printfn "  fate %s: %d" name group

    let moved = mine |> List.filter (fun (_, turn, what, _, _, _) -> what = "moved" && asked turn.Page)
    let first (text: string) = text.Split([| (char 32); (char 58) |]).[0]
    for (a, b), n in moved |> List.countBy (fun (_, _, _, _, a, b) -> first a, first b) |> List.sortByDescending snd do printfn "  moved %s -> %s: %d" a b n

let plan (page: Page) = page.Beat :: (page.Actions |> List.map _.Intent)
File.WriteAllLines(
    Path.Combine(out, "rows.jsonl"),
    [ for kind, turn, what, item, from, toward in rows do
          let untold = LetGo.dropUntold turn.Before turn.Page.Input (plan turn.Page) turn.Accepted |> snd |> List.exists (fun no -> match no.Op with TransferItem(id, _) -> id = item.Id | _ -> false)
          Json.serialize
              {| kind = kind; run = turn.Run; scenario = turn.Scenario; seed = turn.Seed; page = turn.Page.Number; asked = asked turn.Page
                 marks = marks |> List.filter (has turn.Page); what = what; item = Id.item item.Id; name = item.Name; from = from; toward = toward
                 fate = (if what = "new" then fate turn item.Id else ""); ruleA = untold; company = not (Asked.company turn.Before).IsEmpty; named = Cues.namesThing (String.concat " " (turn.Page.Input :: plan turn.Page)) item
                 party = turn.Before.Party |> List.map (fun who -> turn.Before.Characters[who].Name)
                 input = turn.Page.Input; beat = turn.Page.Beat; narration = turn.Page.Narration
                 ops = turn.Accepted |> List.filter (fun op -> op.IsCreateItem || op.IsTransferItem || op.IsChangeGold) |> List.map Json.serialize |} ])
