// #519: the saved pages with a new thing, their ops applied again by the real rules (`Decide.applyInOrder`): which things
// come to lie somewhere else than the saved page put them? No model.
//   dotnet fsi spikes/new-place-519/replay.fsx <runs folder> <key.jsonl of the blind set>
// Only the accepted ops that make a thing, a place or a person, or move the party, on the world before the page.
#load "../refs.fsx"

open System
open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

type Row = { Run: string; Story: string; Page: int; Thing: string }
type Key = { Item: int; Group: string; Row: Row }

type Turned = { Run: string; Story: string; Page: int; Thing: string; Text: string; Fresh: bool; Saved: Holder; Now: Holder; Came: LocationId }

let key: Key list = Jsonl.read fsi.CommandLineArgs[2] |> Result.defaultWith failwith

let context: Decide.Context =
    { Rng = Rng.seeded 7UL
      AttackedThisPage = Set.empty
      Denials = None
      MayStopFighting = Set.empty
      RoundPage = false
      Budget = Decide.Budget.Unchecked }

let same (one: Item) (other: Item) = one.Name = other.Name && one.Description = other.Description

let checkedPage run (story: StoryJudge.Story) (before: World) (page: Page) =
    let made = page.Events |> List.choose (function ItemCreated item -> Some item | _ -> None)

    if page.Number = 0 || made.IsEmpty then
        None
    else
        let refused = page.Rejected |> List.map _.Op
        let ops = page.Requested |> List.filter (fun op -> not (List.contains op refused) && (op.IsCreateItem || op.IsCreateLocation || op.IsMoveParty || op.IsCreateCharacter))
        let after = Evolve.fold before page.Events
        let applied = Decide.applyInOrder context before ops
        let now = applied.Events |> List.choose (function ItemCreated item -> Some item | _ -> None)

        Some
            [ for item in made do
                  match now |> List.tryFind (same item) with
                  | Some again ->
                      { Run = run
                        Story = $"{story.Scenario}/{story.Seed}"
                        Page = page.Number
                        Thing = item.Name
                        Text = page.Narration
                        Fresh = not (before.Locations.ContainsKey after.PartyLocation)
                        Saved = item.Holder
                        Now = again.Holder
                        Came = after.PartyLocation }
                  | None -> () ]

let all =
    [ for folder in Directory.GetDirectories fsi.CommandLineArgs[1] |> Array.sort do
          if File.Exists(Path.Combine(folder, "pages.jsonl")) then
              match StoryJudge.readStories folder with
              | Error _ -> ()
              | Ok stories ->
                  for story in stories do
                      let worlds = story.Pages |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty

                      for before, page in List.zip (List.truncate story.Pages.Length worlds) story.Pages do
                          yield! checkedPage (Path.GetFileName folder) story before page |> Option.defaultValue [] ]

let things = all |> List.distinctBy (fun row -> row.Text, row.Thing)
let turned = things |> List.filter (fun row -> row.Now <> row.Saved)
let right, odd = turned |> List.partition (fun row -> row.Fresh && row.Now = InLocation row.Came)
printfn $"new things applied again {things.Length}; now stored elsewhere {turned.Length}: in the new place the heroes are in {right.Length}, anything else {odd.Length}"
for row in odd |> List.truncate 40 do printfn $"  {row.Run} {row.Story} p{row.Page} {row.Thing}: {row.Saved} -> {row.Now}; the heroes are at {row.Came}, made on this page {row.Fresh}"

for group, items in key |> List.groupBy _.Group do
    let found = items |> List.map (fun item -> item, turned |> List.exists (fun row -> (row.Run, row.Story, row.Page, row.Thing) = (item.Row.Run, item.Row.Story, item.Row.Page, item.Row.Thing) && row.Now = InLocation row.Came))
    printfn $"blind set, {group}: moved {found |> List.filter snd |> List.length} of {items.Length}"
    if group.StartsWith "Rule" then
        for item, moved in found do
            if not moved then printfn $"  not moved: {item.Item} {item.Row.Run} {item.Row.Story} p{item.Row.Page} {item.Row.Thing}"

for row in things do
    if row.Thing = "Scavenger's Journal" && row.Run.Contains "stories2-head" then printfn $"the journal: {row.Saved} -> {row.Now}"
