// #457, offline (no model): a hero's own thing that goes to another hero, on every saved page, and whether anybody spoke of it
// (`LetGo.tells` over the player's words, the acts and the plan).
//   dotnet fsi spikes/bread-sword-457/between.fsx <runs folder> [<first day, yyyyMMdd>]
#load "saved.fsx"

open System
open RPGGen.Core
open RPGGen.Engine
open Saved

let since = if fsi.CommandLineArgs.Length > 2 then fsi.CommandLineArgs[2] else "20261208"

type Handover =
    { Saved: Saved
      Page: Page
      Item: Item
      Giver: Character
      Taker: Character
      Told: bool }

let texts (page: Page) = page.Input :: page.Beat :: (page.Actions |> List.map _.Intent)

let pages = all |> List.filter (fun saved -> saved.Run >= since) |> List.choose (fun saved -> saved.Page |> Option.map (fun page -> saved, page))

let handovers =
    [ for saved, page in pages do
          let world = saved.Before
          let holderOf = Denials.holderOf world Set.empty

          for event in Evolve.pageEvents page do
              match event with
              | ItemTransferred(id, toward) ->
                  let taker =
                      match toward with
                      | HeldBy who -> Some who
                      | InContainer box -> holderOf (Id.item box)
                      | InLocation _ -> None

                  match world.Items.TryFind id, holderOf (Id.item id), taker with
                  | Some item, Some giver, Some taker when
                      giver <> taker && List.contains giver world.Party && List.contains taker world.Party
                      ->
                      { Saved = saved
                        Page = page
                        Item = item
                        Giver = world.Characters[giver]
                        Taker = world.Characters[taker]
                        Told = LetGo.tells (texts page) item }
                  | _ -> ()
              | _ -> () ]

let told, untold = handovers |> List.partition _.Told
let distinct (some: Handover list) = some |> List.distinctBy (fun found -> found.Page.Input, found.Page.Beat, found.Item.Id) |> List.length

printfn "since %s: %d pages read; a hero's thing to another hero %d (%d distinct): spoken of %d (%d), not spoken of %d (%d)" since pages.Length handovers.Length (distinct handovers) told.Length (distinct told) untold.Length (distinct untold)

for name, some in [ "UNTOLD", untold; "TOLD", told ] do
    for found in some |> List.distinctBy (fun found -> found.Page.Input, found.Page.Beat, found.Item.Id) do
        printfn "%s %s %s | %s: %s -> %s\n    IN %s\n    ACTS %s\n    PLAN %s" name found.Saved.Run found.Saved.Key found.Item.Name found.Giver.Name found.Taker.Name found.Page.Input (found.Page.Actions |> List.map _.Intent |> String.concat " ## ") found.Page.Beat
