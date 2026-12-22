// #286: the tuning clocks (evals/dangers/clocks-tune.json, the 93 fills two readers agreed on) and part B's 40 cases
// (evals/scenarios/dangers/: 17 foe clocks, 23 stand-offs), each a scenario that plays on from its saved page.
// Usage: dotnet fsi spikes/dangers-286/cases.fsx <cases-raw.json of pickpages.fsx>
#load "../refs.fsx"

open System.IO
open System.Text.Json
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let root = Path.Combine(__SOURCE_DIRECTORY__, "..", "..")
let runs = "I:/Repos/RPGGen/evals/runs"

type Row = { Story: string; Page: int; Clock: string; Reader1: string; Reader2: string }

let rows =
    File.ReadAllLines(Path.Combine(__SOURCE_DIRECTORY__, "labels.tsv"))
    |> Array.skip 1
    |> Array.map (fun line -> line.Split '\t')
    |> Array.map (fun part -> { Story = part[0]; Page = int part[1]; Clock = part[2]; Reader1 = part[3]; Reader2 = part[4] })
    |> Array.filter (fun row -> row.Reader1 = row.Reader2 && row.Reader1 <> "UNSURE")

type Case = { Story: string; Page: int; Pages: int }

let raw =
    match Json.deserialize<Case list> (File.ReadAllText fsi.CommandLineArgs[1]) with
    | Ok cases -> cases
    | Error error -> failwith error

let wanted = Set.ofSeq (Seq.append (rows |> Seq.map (fun r -> r.Story.Split('/')[0])) (raw |> Seq.map (fun c -> c.Story.Split('/')[0])))

let stories =
    wanted
    |> Set.toArray
    |> Array.Parallel.collect (fun run ->
        match Images.readSet (Path.Combine(runs, run, "pages.jsonl")) with
        | Error error -> failwith error
        | Ok set -> [| for name, seed, pages in set -> $"{run}/{name}-s{seed}", pages |])
    |> Map.ofArray

let upTo page (pages: Page list) = pages |> List.filter (fun p -> p.Number <= page)

let clocks =
    [ for index, row in Array.indexed rows do
          let now = upTo row.Page stories[row.Story]
          let world = Evolve.ofPages now
          let clock = world.Notebook.Clocks |> List.find (fun clock -> clock.Name = row.Clock)
          let place = world.Locations[world.PartyLocation]

          row, world, now,
          {| Id = $"q{index + 1:D2}"; Name = clock.Name; Steps = clock.Steps; Place = place.Name
             PlaceText = place.Description; LastPage = (List.last now).Summary; Foe = (row.Reader1 = "FOE") |} ]

let write (path: string) value =
    File.WriteAllText(path, JsonSerializer.Serialize(value, JsonSerializerOptions(WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping)).Replace("\r\n", "\n") + "\n")

write (Path.Combine(root, "evals/dangers/clocks-tune.json")) [ for _, _, _, item in clocks -> item ]
printfn "tuning clocks: %d, %d foe" clocks.Length (clocks |> List.filter (fun (_, _, _, item) -> item.Foe) |> List.length)

let folder = Path.Combine(root, "evals/scenarios/dangers")
Directory.CreateDirectory folder |> ignore

let scenario (id: string) (index: int) (story: string) (page: int) =
    let run, rest = story.Split('/')[0], story.Split('/')[1]
    let cut = rest.LastIndexOf "-s"
    let name, seed = rest.Substring(0, cut), int (rest.Substring(cut + 2))

    write
        (Path.Combine(folder, id + ".json"))
        {| opening = name.Split('-')[0]
           persona = (if index % 2 = 0 then "cooperative" else "passive")
           turns = 6
           from = {| Run = run; Scenario = name; Seed = seed; Page = page |} |}

/// The start as the run will have it: the last page without its plot step, then the notebook moved with no answers.
let ready (pages: Page list) =
    let last = List.last pages
    let start = List.truncate (pages.Length - 1) pages @ [ { last with Plotted = None; Arced = None } ]
    let before = (Evolve.ofPages start).Notebook
    let moved = Notebook.advance start Notebook.noAnswers
    let after = List.truncate (pages.Length - 1) pages @ [ { last with Plotted = Some moved; Arced = None } ]
    before, after

let playable =
    [ for row, world, now, item in clocks do
          let front = world.Arc |> Option.exists (fun arc -> arc.Acts |> List.exists (fun act -> act.Front.Name = row.Clock))
          let up = world.Party |> List.exists (fun id -> world.Characters[id].Life = Alive)
          let left = stories[row.Story].Length - now.Length

          if item.Foe && not front && up && left >= 1 then
              let before, after = ready now
              let world = Evolve.ofPages after
              let fills = Dangers.filled before world |> List.exists (fun clock -> clock.Name = row.Clock)
              let may = Dangers.mayBegin after world
              let room = not (Dangers.blocks world).IsEmpty
              row, fills, may, room ]

for row, fills, may, room in playable do
    printfn "clock %-55s p%-3d fills again %b, may begin %b, room %b" row.Story row.Page fills may room

let standOffs =
    raw
    |> List.filter (fun case -> stories.ContainsKey case.Story)
    |> List.filter (fun case ->
        let _, after = ready (upTo case.Page stories[case.Story])

        match Dangers.question after with
        | Some(Dangers.Threatens _) -> true
        | _ -> false)

printfn "foe clocks playable: %d; stand-offs within the limits: %d of %d" playable.Length standOffs.Length raw.Length

playable |> List.truncate 17 |> List.iteri (fun index (row, _, _, _) -> scenario $"clock-{index + 1:D2}" index row.Story row.Page)
standOffs |> List.truncate 23 |> List.iteri (fun index case -> scenario $"foe-{index + 1:D2}" index case.Story case.Page)
