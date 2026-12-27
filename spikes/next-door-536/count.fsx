// #536: places one open way from where the party stands or has been, that the map hides because the DM's arc made them and no
// page has named them. No model. Saved text goes to the screen only: do not commit it.
//   dotnet fsi spikes/next-door-536/count.fsx <first run> [<last run> [<pattern of the runs' names>]]
#load "../refs.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Core.PlayersView
open RPGGen.Eval

let first = fsi.CommandLineArgs[1]
let last = if fsi.CommandLineArgs.Length > 2 then fsi.CommandLineArgs[2] else "9"
let pattern = if fsi.CommandLineArgs.Length > 3 then fsi.CommandLineArgs[3] else ""

type Place =
    { Key: string
      Name: string
      Role: string
      Event: string // what of the arc happens or is learned there
      From: int
      Until: int option // the page that named it
      Entered: bool
      Tells: string list } // the arc's people and things not known yet that the name may tell

/// The places the map hides after these pages though an open way of a place they have been to leads there.
let nextDoor (pages: Page list) (world: World) =
    let seen = seen pages "" world
    let visited = pages |> Seq.collect _.Events |> Evolve.visited

    visited
    |> Seq.choose world.Locations.TryFind
    |> Seq.collect _.Exits
    |> Seq.filter (fun way -> seen.Unknown.Contains way.To && not (way.Tags.Contains "hidden"))
    |> Seq.map _.To
    |> Set.ofSeq

let stories =
    [ for dir in Directory.GetDirectories "I:/Repos/RPGGen/evals/runs" |> Array.sort do
          let run = Path.GetFileName dir

          if run >= first && run < last + "~" && System.Text.RegularExpressions.Regex.IsMatch(run, pattern) && File.Exists $"{dir}/pages.jsonl" then
              match StoryJudge.readStories dir with
              | Error _ -> eprintfn "not read: %s" run
              | Ok stories ->
                  for story in stories do
                      if story.Pages.Length >= 5 && story.Pages |> List.exists (_.Arced >> Option.isSome) then
                          run, story ]

let found =
    [ for run, story in stories do
          let after =
              [ for count in 1 .. story.Pages.Length do
                    let pages = List.truncate count story.Pages
                    let world = Evolve.ofPages pages
                    count - 1, world, nextDoor pages world ]

          let _, final, _ = List.last after

          run,
          story,
          after |> List.filter (fun (_, _, places) -> not places.IsEmpty) |> List.length,
          [ for id in after |> List.map (fun (_, _, places) -> places) |> Set.unionMany do
                let on =
                    after
                    |> List.filter (fun (_, _, places) -> places.Contains id)
                    |> List.map (fun (page, _, _) -> page)

                let entry =
                    final.Arc
                    |> Option.bind (fun arc ->
                        arc.Cast
                        |> List.tryFind (fun entry ->
                            match entry.Bound with
                            | Some(Location place, _) -> place = id
                            | _ -> false))

                let beats =
                    match final.Arc, entry with
                    | Some arc, Some entry ->
                        arc.Beats
                        |> List.choose (fun beat ->
                            if List.contains entry.Key beat.Needs then Some $"EVENT {beat.What}"
                            elif beat.Routes |> List.exists (fun route -> route.Via = Some entry.Key) then Some "clue"
                            else None)
                    | _ -> []

                { Key = $"{run}/{story.Scenario}/{story.Seed}"
                  Name = final.Locations[id].Name
                  Role = entry |> Option.map _.Role |> Option.defaultValue "?"
                  Event = String.concat " | " beats
                  From = List.head on
                  Until = if List.last on = story.Pages.Length - 1 then None else Some(List.last on + 1)
                  Entered = story.Pages |> Seq.collect _.Events |> Evolve.visited |> Set.contains id
                  Tells =
                    (let count = List.head on + 1
                     let pages = List.truncate count story.Pages
                     let world = Evolve.ofPages pages
                     let seen = seen pages "" world

                     seen.ArcMade
                     |> Seq.choose (fun entity ->
                         match entity with
                         | EntityRef.Character who when not (showsCharacter seen who) ->
                             world.Characters.TryFind who |> Option.map _.Name
                         | EntityRef.Item item when not (showsItem seen item) ->
                             world.Items.TryFind item |> Option.map _.Name
                         | _ -> None
                         |> Option.map (fun name -> entity, name))
                     // The arc's cast that is not made yet, by an id that nothing has.
                     |> Seq.append
                         [ for entry in world.Arc |> Option.map _.Cast |> Option.defaultValue [] do
                               if entry.Bound.IsNone && not entry.Kind.IsCastPlace then
                                   EntityRef.Item(ItemId "none"), entry.Name ]
                     |> Seq.filter (fun hidden -> mayTell hidden final.Locations[id].Name)
                     |> Seq.map snd
                     |> List.ofSeq) } ] ]

let places = found |> List.collect (fun (_, _, _, places) -> places)
let pages = found |> List.sumBy (fun (_, story, _, _) -> story.Pages.Length)

printfn
    "%d stories, %d pages; %d pages with a hidden place next door, in %d stories; %d places"
    found.Length
    pages
    (found |> List.sumBy (fun (_, _, count, _) -> count))
    (found |> List.filter (fun (_, _, count, _) -> count > 0) |> List.length)
    places.Length

printfn
    "a name that may tell a person or thing not known yet: %d"
    (places |> List.filter (_.Tells.IsEmpty >> not) |> List.length)

printfn
    "never named: %d; entered: %d; an event's own: %d"
    (places |> List.filter _.Until.IsNone |> List.length)
    (places |> List.filter _.Entered |> List.length)
    (places |> List.filter _.Event.Contains("EVENT") |> List.length)

for place in places do
    let until =
        match place.Until with
        | Some page -> $"to {page}"
        | None -> "end"

    printfn
        "%s\t%s\t%d %s\t%s\t%s\t%s"
        place.Name
        place.Key
        place.From
        until
        (String.concat ", " place.Tells)
        place.Role
        place.Event
