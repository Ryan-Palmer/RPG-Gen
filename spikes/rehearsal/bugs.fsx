// The rehearsal as a hunt for bugs (30 December): each story with the log beside every page, for one reader each. No model.
//   dotnet fsi spikes/rehearsal/bugs.fsx <out folder> <run folder>...
// Writes <out>/<scenario>-<seed>/story.md and brief.md. A build of this checkout must read the saved pages.
#load "../story-bugs/saved.fsx"

open System
open System.IO
open RPGGen.Core

let flat (value: obj) = (sprintf "%A" value).ReplaceLineEndings " " |> fun text -> Text.RegularExpressions.Regex.Replace(text, @"\s+", " ")
let cut length (text: string) = if text.Length > length then text.Substring(0, length) + "..." else text

let isPrivate (event: Event) =
    let name = (flat event).Split(' ')[0]
    [ "Beat"; "Notebook"; "Arc"; "Act"; "Cast"; "Dc"; "Map"; "Look"; "Way"; "Hooks"; "Night"; "PlaceJudged"; "HubJudged"; "KindJudged"; "SellsNothing"; "ShopSet"; "Region"; "Seconds" ]
    |> List.exists name.StartsWith

/// Where everybody and everything stands after a page.
let state (world: World) =
    let things who =
        world.Items.Values
        |> Seq.filter (fun item -> item.Holder = HeldBy who && not (item.Tags.Contains "destroyed"))
        |> Seq.map (fun item -> if item.Quantity > 1 then $"{item.Name} x{item.Quantity}" else item.Name)
        |> String.concat ", "

    let line (one: Character) = $"{one.Name}: {one.Hp.Current}/{one.Hp.Max} {flat one.Life}"
    let others = world.Characters.Values |> Seq.filter (fun one -> not (List.contains one.Id world.Party)) |> List.ofSeq
    let here, away = others |> List.partition (fun one -> one.Location = world.PartyLocation)
    let name place = World.placeName world place

    [ $"Party at: {name world.PartyLocation}. Ways out: "
      + (world.Locations[world.PartyLocation].Exits |> List.map (fun exit -> name exit.To) |> String.concat ", ")
      for hero in world.Party |> List.choose world.Characters.TryFind do
          $"{line hero}, {hero.Purse} gold; has {things hero.Id}"
      let present = here |> List.map (fun one -> $"{line one} {flat one.Attitude}") |> String.concat "; "
      $"Here: {present}"
      let absent = away |> List.map (fun one -> $"{one.Name} ({flat one.Life}, at {name one.Location})") |> String.concat "; "
      $"Elsewhere: {absent}"
      let lying = world.Items.Values |> Seq.filter (fun item -> item.Holder = InLocation world.PartyLocation) |> Seq.map _.Name |> String.concat ", "
      $"Things lying here: {lying}" ]

let out = fsi.CommandLineArgs[1]

for run in fsi.CommandLineArgs |> Array.skip 2 do
    match RPGGen.Eval.StoryJudge.readStories run with
    | Error error -> failwith $"{run}: {error}"
    | Ok stories ->
        for story in stories do
            let folder = Path.Combine(out, $"{story.Scenario}-{story.Seed}")
            Directory.CreateDirectory folder |> ignore
            let turns = Saved.turns (Path.GetFileName run, story)
            let opening = story.Pages.Head

            let lines =
                [ $"# {story.Scenario} {story.Seed}\n\n## Page 0 (the opening)\n\nTHE PAGE:\n{opening.Narration}\n\nTHE LOG AFTER IT:"
                  yield! state turns.Head.Before
                  for turn in turns do
                      $"\n## Page {turn.Page.Number}\n\nTHE PLAYER WROTE:\n{turn.Page.Input}\n\nDICE:"
                      for roll in turn.Page.Rolls do "- " + cut 260 (flat roll)
                      "\nTHE PAGE:\n" + turn.Page.Narration
                      "\nCHANGES IN THE LOG:"
                      for event in Evolve.pageEvents turn.Page |> List.filter (isPrivate >> not) do "- " + cut 200 (flat event)
                      for refused in turn.Page.Rejected do "- refused: " + cut 200 (flat refused)
                      "\nTHE LOG AFTER IT:"
                      yield! state turn.After ]

            File.WriteAllLines(Path.Combine(folder, "story.md"), lines)
            File.Copy(Path.Combine(__SOURCE_DIRECTORY__, "bugs-reader.md"), Path.Combine(folder, "brief.md"), true)
            printfn "%s %d pages, %d KB" folder turns.Length ((FileInfo(Path.Combine(folder, "story.md"))).Length / 1024L)
