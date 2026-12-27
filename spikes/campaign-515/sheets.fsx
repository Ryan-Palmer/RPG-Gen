// The files for the readers of the campaign run (docs/design/campaign-file.md, marks C1 to C6). No model.
// Usage, after `dotnet build RPGGen.slnx`: dotnet fsi spikes/campaign-515/sheets.fsx <out> <draw number> file=<run>,... made=<run>,...
// Writes <out>/stories/<code>.md, <out>/truth.md (the campaign's plan), key.json and counts.tsv: for each story its failed turns,
// broken rules and retries, the act ends, and for each of act 1's events its place, and by the log its page and where the party was.
#load "../refs.fsx"

open System
open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let args = fsi.CommandLineArgs
let out = args[1]
let draw = Random(int args[2])

let stories =
    [ for arm in args |> Array.skip 3 do
          let parts = arm.Split '='

          for run in parts[1].Split ',' do
              match Images.readSet (Path.Combine(run, "pages.jsonl")) with
              | Error error -> failwithf "%A" error
              | Ok found -> for _, seed, pages in found -> parts[0], Path.GetFileName run, seed, List.ofSeq pages ]
    |> List.sortBy (fun _ -> draw.Next())

Directory.CreateDirectory(Path.Combine(out, "stories")) |> ignore

let placeName (world: World) (id: LocationId) =
    world.Locations.TryFind id |> Option.map _.Name |> Option.defaultValue "?"

let rows =
    [ for index, (arm, run, seed, pages) in List.indexed stories do
          let code = $"S%02d{index + 1}"
          let world = Evolve.ofPages pages
          let arc = world.Arc.Value
          let events = StoryArc.beatsOf 1 arc |> List.sortBy (fun _ -> draw.Next())

          let text =
              [ for page in pages do
                    $"## Page {page.Number}"
                    if page.Input <> "" then $"THE PLAYER WROTE: {page.Input}"
                    ""
                    page.Narration
                    ""
                "# Planned events"
                for number, beat in List.indexed events do
                    $"{number + 1}. {beat.What}" ]

          File.WriteAllLines(Path.Combine(out, "stories", $"{code}.md"), text)

          let where =
              pages
              |> List.map (fun page -> page.Number, (Evolve.ofPages (pages |> List.filter (fun other -> other.Number <= page.Number))))
              |> List.map (fun (number, world) -> number, placeName world world.PartyLocation)

          $"\"{code}\": {{\"arm\": \"{arm}\", \"run\": \"{run}\", \"seed\": \"{seed}\"}}",
          [ $"{code}\t{arm}\t{seed}\tpages {pages.Length}\tended {arc.Acts |> List.choose _.Ended}"
            for number, beat in List.indexed events do
                let place =
                    StoryArc.placeOf arc beat |> Option.map (placeName world) |> Option.defaultValue "-"

                let kind = if beat.Turn then "big" else "small"
                let page = beat.Reached |> Option.map string |> Option.defaultValue "-"
                $"\t{number + 1}\t{kind}\tat {place}\tlog page {page}"
            String.Join(" ", where |> List.map (fun (number, name) -> $"{number}:{name}")) ] ]

File.WriteAllText(Path.Combine(out, "key.json"), "{" + String.concat ",\n " (rows |> List.map fst) + "}")
File.WriteAllLines(Path.Combine(out, "counts.tsv"), rows |> List.collect snd)

// The plan, from page 0 of the first story of the file.
stories
|> List.tryFind (fun (arm, _, _, _) -> arm = "file")
|> Option.iter (fun (_, _, _, pages) ->
    let world = Evolve.ofPages (List.truncate 1 pages)
    let arc = world.Arc.Value
    let name key = StoryArc.tryCast key arc |> Option.map _.Name |> Option.defaultValue "?"

    [ "# The plan"
      arc.Throughline
      yield! arc.Truth |> Option.toList |> List.map (fun truth -> $"What is really so: {truth}")
      ""
      "## Who, what and where"
      for entry in arc.Cast do
          let home =
              match StoryArc.entityOf entry with
              | Some(EntityRef.Character id) -> $" (at {placeName world world.Characters[id].Location})"
              | _ -> ""

          $"- {entry.Name}{home}: {entry.Role}"
      for act in arc.Acts do
          ""
          $"## Act {act.Number}: {act.Question}"
          for beat in StoryArc.beatsOf act.Number arc do
              $"- Event: {beat.What} It is learned by: {beat.Lead}"
              for route in beat.Routes do
                  let at = route.Via |> Option.map name |> Option.defaultValue "anywhere"
                  $"  - Clue at {at}: {route.Text}" ]
    |> fun lines -> File.WriteAllLines(Path.Combine(out, "truth.md"), lines))

printfn $"{stories.Length} stories in {out}"
