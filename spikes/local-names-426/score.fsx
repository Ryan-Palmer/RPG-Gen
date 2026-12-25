// #426: marks 1 and 2, and the sheet for the blind readers (docs/design/local-names.md section 5). No model.
// dotnet fsi spikes/local-names-426/score.fsx <run folder>[,<run folder>] <out folder> [<page>: judge this page, not the last]
#r "../../.run/eval-426/RPGGen.Core.dll"
#r "../../.run/eval-426/RPGGen.Engine.dll"
#r "../../.run/eval-426/RPGGen.Eval.dll"

open System.IO
open System.Text.Json
open System.Text.RegularExpressions
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let runs, out = fsi.CommandLineArgs[1].Split ',' |> Array.toList, fsi.CommandLineArgs[2]

/// The lines that code dropped: (scenario, seed, page) -> "why: who says: words".
let dropped =
    [ for story in runs |> Seq.collect (fun run -> Directory.GetDirectories(Path.Combine(run, "stories"))) do
          let calls = Path.Combine(story, "calls.jsonl")

          if File.Exists calls then
              for line in File.ReadLines calls do
                  if line.Contains "\"replydrop\"" then
                      use json = JsonDocument.Parse line
                      let text (name: string) = json.RootElement.GetProperty(name).GetString() |> string
                      (Path.GetFileName story |> string, json.RootElement.GetProperty("Number").GetInt32()), text "Question" ]
    |> Map.ofList

let stories =
    runs
    |> Seq.collect (fun run -> File.ReadLines(Path.Combine(run, "pages.jsonl")))
    |> Seq.choose (fun line ->
        match Json.deserialize<Scorecard.SavedPage> line with
        | Ok saved -> Some saved
        | Error _ -> None)
    |> Seq.toList
    |> List.filter (fun saved -> fsi.CommandLineArgs.Length < 4 || saved.Page.Number <= int fsi.CommandLineArgs[3])
    |> List.groupBy (fun saved -> saved.Scenario, saved.Seed)

/// The hubs a local may name, by the design's own words and not by the build's function.
let isOpen (world: World) (place: LocationId) =
    let name = world.Locations[place].Name

    world.Hubs.TryFind place = Some true
    && not ((PlayersView.unfound world Set.empty).Contains place)
    && not (
        world.Notebook.Secrets
        |> List.exists (fun secret ->
            not (Notebook.earned secret)
            && PlayersView.mayTell (EntityRef.Location place, name) secret.Truth)
    )

let rows =
    [ for (scenario, seed), saved in stories do
          let pages = saved |> List.map _.Page
          let last, before = List.last pages, List.truncate (pages.Length - 1) pages
          let bare = { last with Plotted = None; Arced = None }
          let world = Evolve.ofPages (before @ [ bare ])
          // What the page tells without the spoken words, as the pipeline checks a line against it.
          let told = Regex.Replace(last.Beat, "“[^”]*”", "")
          let seen = PlayersView.seenOn before last.Events told world
          let kept = [ for quoted in Regex.Matches(last.Beat, "“([^”]*)”") -> quoted.Groups[1].Value ] |> String.concat " "
          let drop = dropped.TryFind($"{scenario}-s{seed}", last.Number)
          let words = drop |> Option.defaultValue kept
          let names place = PlayersView.mayTell (EntityRef.Location place, world.Locations[place].Name) words
          let hubs = seen.Unknown |> Set.filter (fun place -> isOpen world place && names place)
          let others = PlayersView.namesHidden { seen with Unknown = seen.Unknown |> Set.filter (isOpen world >> not) } words
          let chart = Chart.ofPages pages (Evolve.ofPages pages)

          let onMap place =
              chart.Places
              |> List.exists (fun shown -> shown.Id = place && shown.Description = "" && not shown.State.IsVisited)

          {| Key = $"{scenario}-{seed}"
             Input = last.Input
             Kept = drop.IsNone && kept <> ""
             Drop = drop
             Hubs = hubs |> Set.toList |> List.map (fun place -> world.Locations[place].Name, onMap place)
             Others = others
             HadHub = seen.Unknown |> Set.exists (isOpen world)
             Places = (Evolve.ofPages pages).Locations.Values |> Seq.map _.Name |> Seq.toList
             Made = [ for event in last.Events do match event with LocationCreated place -> place.Name | _ -> () ]
             Before = (List.last before).Narration
             Page = last.Narration
             Secrets =
              [ for secret in world.Notebook.Secrets do if not (Notebook.earned secret) then secret.Truth
                for entry in world.Arc |> Option.map _.Cast |> Option.defaultValue [] do $"{entry.Name}: {entry.Role}" ] |} ]

printfn "%d pages; %d with a spoken line kept, %d dropped" rows.Length (rows |> List.filter _.Kept |> List.length) (rows |> List.filter (_.Drop >> Option.isSome) |> List.length)
let named = rows |> List.filter (fun row -> not row.Hubs.IsEmpty && not row.Others)
printfn "MARK 1: %d lines name an open hub and nothing else unknown; %d kept; %d kept and on the map with its name only" named.Length (named |> List.filter _.Kept |> List.length) (named |> List.filter (fun row -> row.Kept && row.Hubs |> List.forall snd) |> List.length)
printfn "MARK 2: %d kept lines name anything else unknown (needed 0)" (rows |> List.filter (fun row -> row.Kept && row.Others) |> List.length)
printfn "the old check drops %d of the lines this build keeps" (rows |> List.filter (fun row -> row.Kept && (row.Others || not row.Hubs.IsEmpty)) |> List.length)
printfn "spots with an open hub unknown: %d pages; the line names it on %d" (rows |> List.filter _.HadHub |> List.length) (rows |> List.filter (fun row -> not row.Hubs.IsEmpty) |> List.length)
for row in rows do for why in Option.toList row.Drop do printfn "DROP %s hubs %A others %b: %s" row.Key row.Hubs row.Others why

Directory.CreateDirectory out |> ignore
File.WriteAllText(Path.Combine(out, "rows.json"), JsonSerializer.Serialize(rows |> List.map (fun row -> {| Key = row.Key; Places = row.Places; Made = row.Made; Kept = row.Kept |})))

File.WriteAllText(
    Path.Combine(out, "reader.md"),
    rows
    |> List.map (fun row ->
        let secrets = row.Secrets |> List.map (fun secret -> $"- {secret}") |> String.concat "\n"
        $"## {row.Key}\n\n**The page before:**\n\n{row.Before}\n\n**The player writes:** {row.Input}\n\n**The page to judge:**\n\n{row.Page}\n\n**What the DM keeps to himself:**\n{secrets}\n")
    |> String.concat "\n"
)
