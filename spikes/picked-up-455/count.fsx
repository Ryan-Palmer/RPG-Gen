/// #455, offline: every new thing a saved story page made since 20 December that lies where the party is when the page ends, with what
/// became of it later; and, beside it, the new things the answer put in a hero's hands. No model.
/// Left out: `blind3` runs, rounds of a fight, page 0, copies of a page.
///   dotnet fsi spikes/picked-up-455/count.fsx <out folder>      (build src/RPGGen.Eval first)
#load "../condition-sources-281/pages.fsx"

open System
open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval
open Pages

let out = fsi.CommandLineArgs[1]

let wanted (name: string) =
    String.CompareOrdinal(name, "20261220") >= 0
    && name.StartsWith "2026"
    && not (name.Contains "blind3" || name.Contains "-b3-")

let everything = load wanted

let turns =
    everything
    |> List.filter _.Page.Round.IsNone
    |> List.distinctBy (fun turn -> turn.Scenario, turn.Page.Narration, turn.Page.Beat)

let stories =
    everything
    |> List.groupBy (fun turn -> turn.Run, turn.Scenario, turn.Seed)
    |> List.map (fun (key, turns) -> key, turns |> List.sortBy _.Page.Number)
    |> Map.ofList

let afterOf (turn: Turn) = Evolve.fold turn.Before (Evolve.pageEvents turn.Page)

/// Where a thing is, for the party: with a hero (in a pack too), with somebody else, on the ground here or elsewhere.
let where (world: World) (id: ItemId) =
    match world.Items.TryFind id with
    | None -> "gone"
    | Some item when item.Tags.Contains "destroyed" -> "destroyed"
    | Some item ->
        match World.keeperOf world item, item.Holder with
        | Some who, _ when List.contains who world.Party -> "hero"
        | Some _, _ -> "person"
        | None, InLocation place when place = world.PartyLocation -> "here"
        | None, InContainer _ -> "container"
        | None, _ -> "elsewhere"

/// The rest of the story, page by page, as far as it speaks of the thing.
let later (turn: Turn) (item: Item) =
    stories[(turn.Run, turn.Scenario, turn.Seed)]
    |> List.filter (fun other -> other.Page.Number > turn.Page.Number)
    |> List.map (fun other ->
        let page = other.Page

        {| Page = page.Number
           Asked = Cues.namesThing page.Input item
           Told = Cues.namesThing (page.Beat + " " + page.Narration) item
           At = where (afterOf other) item.Id
           Impossible = page.Actions |> List.exists _.Kind.IsImpossible
           RefusedOp = page.Rejected |> List.exists (fun rejected -> (Json.serialize rejected.Op).Contains(Id.item item.Id))
           /// The names of later new things that could be this one made a second time.
           MadeAgain =
            page.Events
            |> List.choose (function
                | ItemCreated made when made.Id <> item.Id && Cues.namesThing made.Name item -> Some made.Name
                | _ -> None)
           Place = (let world = afterOf other in world.PartyLocation = turn.Before.PartyLocation)
           Input = page.Input
           Beat = page.Beat
           Narration = page.Narration |})
    // The text only of pages that speak of the thing; the rest only say where it is.
    |> List.map (fun page ->
        if page.Asked || page.Told || page.RefusedOp || not page.MadeAgain.IsEmpty then
            page
        else
            {| page with Input = ""; Beat = ""; Narration = "" |})

let rows =
    [ for turn in turns do
          let after = afterOf turn

          for event in turn.Page.Events do
              match event with
              | ItemCreated item ->
                  match where after item.Id with
                  | "here"
                  | "hero" as at ->
                      // A creature's or a person's own gear comes with them, not from an op.
                      let made =
                          turn.Accepted
                          |> List.tryPick (function
                              | CreateItem spec when spec.Name = item.Name -> Some spec
                              | _ -> None)

                      match made with
                      | Some spec -> turn, item, at, spec
                      | None -> eprintfn "no op: %s %s" at item.Name
                  | _ -> ()
              | _ -> () ]

let ground = rows |> List.filter (fun (_, _, at, _) -> at = "here")
let pagesOf list = list |> List.distinctBy (fun (turn: Turn, _, _, _) -> turn.Run, turn.Scenario, turn.Seed, turn.Page.Number) |> List.length
printfn "pages %d in %d stories; things left here %d on %d pages; made for a hero %d on %d pages" turns.Length stories.Count ground.Length (pagesOf ground) (rows.Length - ground.Length) (pagesOf (rows |> List.filter (fun (_, _, at, _) -> at = "hero")))

File.WriteAllLines(
    Path.Combine(out, "rows.jsonl"),
    rows
    |> List.map (fun (turn, item, at, spec) ->
        Json.serialize
            {| Run = turn.Run
               Scenario = turn.Scenario
               Seed = turn.Seed
               Page = turn.Page.Number
               Item = Id.item item.Id
               Name = item.Name
               Look = spec.Description
               Category = string spec.Category
               ValueCp = spec.ValueCp
               At = at
               Company = not (Asked.company turn.Before).IsEmpty
               Party = turn.Before.Party |> List.map (fun who -> turn.Before.Characters[who].Name)
               Input = turn.Page.Input
               Intents = turn.Page.Actions |> List.map _.Intent
               Beat = turn.Page.Beat
               Narration = turn.Page.Narration
               Ops = turn.Accepted |> List.map (fun op -> Json.serialize op)
               Later = later turn item |}))
