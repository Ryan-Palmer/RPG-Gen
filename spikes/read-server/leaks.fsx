// Every saved story run through the players' view, the bound book and each trader's counter: what throws, and which of the
// DM's words are in them that no page told. No model.
//   dotnet build tests/RPGGen.Server.Tests, then: dotnet fsi spikes/read-server/leaks.fsx [first run stamp] [show]
// Prints words of the stories only with `show`: use it for our eval runs alone.
#I "../../tests/RPGGen.Server.Tests/bin/Debug/net11.0"
#r "FSharp.SystemTextJson.dll"
#r "FsToolkit.ErrorHandling.dll"
#r "Giraffe.dll"
#r "RPGGen.Core.dll"
#r "RPGGen.Engine.dll"
#r "RPGGen.Server.dll"
open System
open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Server

type Line = { Scenario: string; Seed: int; Page: Page }

let from = fsi.CommandLineArgs |> Array.tryItem 1 |> Option.defaultValue "20261220"
let show = fsi.CommandLineArgs |> Array.contains "show"

let header id : StoryHeader =
    { LogVersion = Store.currentLogVersion
      Id = id
      Title = "A tale"
      Seed = 1UL
      Created = DateTimeOffset.UnixEpoch
      Parent = None
      Style = None
      Difficulty = None
      Follows = None }

let stories =
    Directory.GetDirectories "I:/Repos/RPGGen/evals/runs"
    |> Seq.filter (fun run -> not (run.Contains "blind") && String.Compare(Path.GetFileName run, from) > 0 && File.Exists(Path.Combine(run, "pages.jsonl")))
    |> Seq.collect (fun run ->
        File.ReadAllLines(Path.Combine(run, "pages.jsonl"))
        |> Array.filter ((<>) "")
        |> Array.choose (fun line -> try Json.deserialize<Line> line |> Result.toOption with _ -> None)
        |> Array.groupBy (fun line -> line.Scenario, line.Seed)
        |> Array.map (fun ((scenario, seed), lines) ->
            $"{Path.GetFileName run}/{scenario}/{seed}", lines |> Array.map _.Page |> List.ofArray))

let plain (text: string) = Text.straighten(text).ToLowerInvariant().Trim().TrimEnd('.')

/// What only the DM's side knows, with its kind.
let secrets (pages: Page list) (world: World) =
    let made = PlayersView.ofArc pages
    [ for person in world.Characters.Values do
          if person.Kind = NonPlayer || made.Contains(EntityRef.Character person.Id) then
              "concept", person.Concept
      match world.Arc with
      | Some arc ->
          for entry in arc.Cast do
              "role", entry.Role
      | None -> ()
      for lore in world.Lore do
          "lore", lore
      for KeyValue(_, value) in world.Facts do
          "fact", value
      for item in world.Items.Values do
          if item.Tags.Contains "hidden" then "hidden item", item.Description ]
    |> List.map (fun (kind, text) -> kind, plain text)
    |> List.filter (fun (_, text) -> text.Length >= 16)
    |> List.distinct

let looks (person: Character) = plain person.Visual + "|" + plain person.Description

let attempt what work =
    try Ok(work ())
    with error -> Error(what, error.Message)

let all = List.ofSeq stories

let found =
    [ for name, pages in all do

          let world = Evolve.ofPages pages
          let told = pages |> List.map (fun page -> plain $"{page.Input} {page.Summary} {page.Narration}") |> String.concat " "
          let shown = world.Characters.Values |> Seq.map looks |> String.concat "|"
          let story: Store.Story = { Header = header "20260101-000000-a-tale"; Pages = pages }

          match attempt "view" (fun () -> StoryView.ofStory story) with
          | Error(what, why) -> name, "THROWS " + what, why
          | Ok view ->
              let json = plain (Json.serialize view)

              for kind, text in secrets pages world do
                  if json.Contains text && not (told.Contains text) then
                      name, (if shown.Contains text then kind + ", also a look" else kind), text

              match attempt "book" (fun () -> Bound.served "I:/none" view) with
              | Error(what, why) -> name, "THROWS " + what, why
              | Ok _ -> ()

              for person in view.People do
                  let one = world.Characters[CharacterId person.Id]
                  if one.Tags.Contains "hidden" && person.Fate = "here" then name, "hidden is here", person.Name
                  if person.Met > person.LastSeen then name, "met after last seen", person.Name
                  if person.MetAt = "" || person.LastSeenAt = "" then name, "no place", person.Name
                  if person.Trades && person.Fate <> "here" then name, "trades from afar", person.Name

              for person in view.People |> List.filter _.Trades do
                  match attempt "terms" (fun () ->
                      Trade.terms world (CharacterId person.Id)
                          { Receiver = world.Party.Head
                            Stock = world.Shops[CharacterId person.Id].Stock |> Map.map (fun _ _ -> 1)
                            Goods = Map.empty
                            Sold = Map.empty
                            Coin = 0 }) with
                  | Error(what, why) -> name, "THROWS " + what, why
                  | Ok(Error why) -> name, "terms refused", why
                  | Ok(Ok _) -> () ]

printfn "%d stories" all.Length
for kind, all in found |> List.groupBy (fun (_, kind, _) -> kind) do
    printfn "%s: %d (%d different)" kind all.Length (all |> List.distinctBy (fun (_, _, text) -> text)).Length
    if show || kind.StartsWith "THROWS" then
        for text, some in all |> List.groupBy (fun (_, _, text) -> text) |> List.truncate 25 do
            let one, _, _ = some.Head
            printfn "   %s  [%s]" (text.Substring(0, min 150 text.Length)) one
