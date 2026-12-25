// #519: where a new thing is stored on a page that takes the heroes to another place. No model.
//   dotnet fsi spikes/new-place-519/count.fsx <runs folder> <out.jsonl>
#load "../refs.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

type Row =
    { Run: string
      Story: string
      Page: int
      Moved: bool
      /// The place the heroes came to was made on this page.
      Fresh: bool
      Thing: string
      /// What the op says: here, the place they left, the place they came to, another place, a person, a container.
      Said: string
      /// The thing was made before the heroes moved, by the order of the events.
      BeforeMove: bool
      /// Where the state has it: with them, the place they left, another place; "" when it lies in no place.
      Stored: string
      /// The places as "Name: description": left, come to, and where the thing is stored.
      Left: string
      Came: string
      StoredAt: string
      Input: string
      LastPage: string
      Beat: string
      Narration: string
      Ops: string list }

let opName (op: Op) = (Json.serialize op).Split('"')[1]

let rowsOf run (story: StoryJudge.Story) =
    let worlds = story.Pages |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty

    [ for before, page in List.zip (List.truncate story.Pages.Length worlds) story.Pages do
          // The page as its own events leave it: the plot step and the counter come later.
          let after = Evolve.fold before page.Events

          if page.Number > 0 then
              let made =
                  page.Events
                  |> List.indexed
                  |> List.choose (fun (index, event) ->
                      match event with
                      | ItemCreated item -> Some(index, item)
                      | _ -> None)

              let move = page.Events |> List.tryFindIndexBack _.IsPartyMoved
              let left, came = before.PartyLocation, after.PartyLocation
              let placeText id = after.Locations.TryFind id |> Option.map (fun place -> $"{place.Name}: {place.Description}") |> Option.defaultValue ""

              for op in page.Requested do
                  match op with
                  | CreateItem spec ->
                      match made |> List.tryFind (fun (_, item) -> item.Name = spec.Name && item.Description = spec.Description) with
                      | Some(index, item) ->
                          let (Destination text) = spec.Destination

                          { Run = run
                            Story = $"{story.Scenario}/{story.Seed}"
                            Page = page.Number
                            Moved = left <> came
                            Fresh = left <> came && not (before.Locations.ContainsKey came)
                            Thing = spec.Name
                            Said =
                              if text.Trim().ToLowerInvariant() = "here" then "here"
                              elif LocationId text = came then "the place they are at"
                              elif LocationId text = left then "the place they left"
                              elif after.Locations.ContainsKey(LocationId text) then "another place"
                              elif after.Characters.ContainsKey(CharacterId text) then "a person"
                              else "a container"
                            BeforeMove = move |> Option.exists (fun move -> index < move)
                            Stored =
                              match item.Holder with
                              | InLocation place when place = came -> "with them"
                              | InLocation place when place = left -> "the place they left"
                              | InLocation _ -> "another place"
                              | _ -> ""
                            Left = placeText left
                            Came = placeText came
                            StoredAt =
                              match item.Holder with
                              | InLocation place -> placeText place
                              | _ -> ""
                            Input = page.Input
                            LastPage = story.Pages |> List.tryFind (fun other -> other.Number = page.Number - 1) |> Option.map _.Narration |> Option.defaultValue ""
                            Beat = page.Beat
                            Narration = page.Narration
                            Ops = page.Requested |> List.map Json.serialize }
                      | None -> ()
                  | _ -> () ]

let folders = Directory.GetDirectories fsi.CommandLineArgs[1] |> Array.sort |> Array.toList

let read =
    [ for folder in folders do
          if File.Exists(Path.Combine(folder, "pages.jsonl")) then
              match StoryJudge.readStories folder with
              | Ok stories ->
                  let run = Path.GetFileName folder
                  Some(stories |> List.sumBy (fun story -> story.Pages |> List.filter (fun page -> page.Number > 0) |> List.length), stories |> List.collect (rowsOf run))
              | Error _ -> None ]

let known = read |> List.choose id
// A story played on from a saved one holds the saved pages again.
let rows = known |> List.collect snd |> List.distinctBy (fun row -> row.Narration, row.Thing)
File.WriteAllLines(fsi.CommandLineArgs[2], rows |> List.filter _.Moved |> List.map Json.serialize)
printfn $"runs read {known.Length}, not readable {read.Length - known.Length}; turn pages {known |> List.sumBy fst} (repeats counted); new things {rows.Length}, no repeats"

let table title (rows: Row list) =
    printfn $"\n{title}: {rows.Length} things on {rows |> List.distinctBy _.Narration |> List.length} pages"

    for (said, before, stored), group in rows |> List.countBy (fun row -> row.Said, row.BeforeMove, row.Stored) |> List.sortByDescending snd do
        let order = if before then ", made before the move" else ""
        printfn $"  {group, 5}  op says {said}{order} -> stored {stored}"

table "The heroes came to a place made on this page" (rows |> List.filter _.Fresh)
table "The heroes moved to a known place" (rows |> List.filter (fun row -> row.Moved && not row.Fresh))
table "The heroes did not move" (rows |> List.filter (_.Moved >> not))
