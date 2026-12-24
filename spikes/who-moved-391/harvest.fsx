// #384 and #391, offline (no model): every saved exploration page with who was where before it, its beat, and what the state
// did with the party. Writes pages.json (git-ignored folder) and prints the counts of the state's side only; who really
// went is for the blind readers.
// Usage, after `dotnet build RPGGen.slnx`: dotnet fsi spikes/who-moved-391/harvest.fsx <out folder> <runs folder> <first stamp>
#load "../refs.fsx"

open System
open System.IO
open System.Text.Json
open RPGGen.Core
open RPGGen.Engine

let out = Directory.CreateDirectory(fsi.CommandLineArgs[1]).FullName
let runs, first = fsi.CommandLineArgs[2], fsi.CommandLineArgs[3]

type Row =
    { Id: string
      Run: string
      Story: string
      Page: int
      Here: string
      HereIs: string
      Exits: string list
      Others: string list
      Party: string list
      Lying: string list
      People: string list
      Earlier: string list
      Input: string
      Beat: string
      Narration: string
      Summary: string
      Actors: string list
      Made: string list
      Entered: string option
      MovedTo: string option
      ByQuestion: bool
      Asked: bool
      /// People here whom an op moves to where they already are.
      Still: string list
      Dropped: bool
      /// People here whom the page took somewhere else, and people and things it made at "here" after the party moved.
      Left: string list
      MadeThere: string list }

let saved (line: string) =
    try
        let root = (JsonDocument.Parse line).RootElement

        match root.TryGetProperty "Page" with
        | true, page when page.ValueKind = JsonValueKind.Object ->
            Json.deserialize<Page>(page.GetRawText())
            |> Result.toOption
            |> Option.map (fun page -> $"""{root.GetProperty "Scenario"}/{root.GetProperty "Seed"}""", page)
        | _ -> None
    with _ ->
        None

let rowOf run story (world: World) (earlier: Page list) (page: Page) =
    let after = Evolve.fold world page.Events
    let place id = after.Locations.TryFind id |> Option.map _.Name |> Option.defaultValue (Id.location id)
    let who id = world.Characters.TryFind id |> Option.map _.Name |> Option.defaultValue (Id.character id)
    let here = world.Locations[world.PartyLocation]
    let timed key = page.Timings.TryFind key |> Option.exists (fun value -> value > 0.0)

    let moves =
        page.Events
        |> List.choose (function
            | PartyMoved(toward, _) -> Some toward
            | _ -> None)

    { Id = ""
      Run = run
      Story = story
      Page = page.Number
      Here = here.Name
      HereIs = here.Description
      Exits = here.Exits |> List.map (fun way -> $"{way.Label} -> {place way.To}")
      Others = world.Locations.Values |> Seq.filter (fun other -> other.Id <> here.Id) |> Seq.map _.Name |> Seq.toList
      Party = world.Party |> List.map who
      Lying = world.Party |> List.filter (fun id -> world.Characters[id].Life <> Alive) |> List.map who
      People = World.present world |> List.filter (fun person -> person.Kind = NonPlayer) |> List.map _.Name
      Earlier = earlier |> List.rev |> List.truncate 3 |> List.rev |> List.map _.Summary
      Input = page.Input
      Beat = page.Beat
      Narration = page.Narration
      Summary = page.Summary
      Actors = page.Actions |> List.map (fun action -> $"{who action.Actor}: {action.Intent}")
      Made = page.Requested |> List.choose (function CreateLocation made when not made.PartyEntersNow -> Some made.Name | _ -> None)
      Entered = page.Requested |> List.tryPick (function CreateLocation made when made.PartyEntersNow -> Some made.Name | _ -> None)
      MovedTo = moves |> List.tryLast |> Option.filter (fun toward -> toward <> here.Id) |> Option.map place
      ByQuestion = timed "movemade"
      Asked = timed "movecheck"
      Still =
        page.Requested
        |> List.choose (function
            | MoveCharacter(id, Place toward) when
                (world.Characters.TryFind id |> Option.exists (fun person -> person.Kind = NonPlayer && person.Location = here.Id))
                && (toward.ToLowerInvariant() = "here" || toward = Id.location here.Id)
                -> Some(who id)
            | _ -> None)
      Dropped = timed "shapedropped"
      Left =
        World.present world
        |> List.filter (fun person ->
            person.Kind = NonPlayer
            && after.Characters.TryFind person.Id
               |> Option.exists (fun now -> now.Location <> person.Location || now.Life = Dead || now.Kind <> NonPlayer))
        |> List.map _.Name
      MadeThere =
        [ if after.PartyLocation <> world.PartyLocation then
              for change in page.Events do
                  match change with
                  | CharacterCreated made when made.Location = after.PartyLocation -> made.Name
                  | ItemCreated made when made.Holder = InLocation after.PartyLocation -> made.Name
                  | _ -> () ] }

let rows =
    Directory.GetDirectories runs
    |> Array.filter (fun folder -> String.CompareOrdinal(Path.GetFileName folder, first) >= 0)
    |> Array.filter (fun folder -> File.Exists(Path.Combine(folder, "pages.jsonl")) && File.Exists(Path.Combine(folder, "scorecard.json")))
    |> Array.Parallel.collect (fun folder ->
        let run = Path.GetFileName folder

        File.ReadAllLines(Path.Combine(folder, "pages.jsonl"))
        |> Array.toList
        |> List.choose saved
        |> List.groupBy fst
        |> List.map (fun (key, pages) -> key, pages |> List.map snd |> List.sortBy _.Number)
        |> List.filter (fun (_, pages) ->
            (pages |> List.distinctBy _.Number).Length = pages.Length && pages.Head.Number = 0)
        |> List.collect (fun (story, pages) ->
            pages
            |> List.mapFold
                (fun (world, earlier) page ->
                    let known = world
                    ((page, known, List.rev earlier), (Evolve.fold world (Evolve.pageEvents page), page :: earlier)))
                (Evolve.empty, [])
            |> fst
            |> List.filter (fun (page, world, _) ->
                page.Number > 0
                && page.Round.IsNone
                && world.Combat.IsNone
                && page.Beat <> ""
                && page.Interpreted.IsSome
                && not (World.partyDead world)
                && not (page.Events |> List.exists (function FightBegan _ | RoadTaken _ | RoadStopped _ -> true | _ -> false)))
            |> List.map (fun (page, world, earlier) -> rowOf run story world earlier page))
        |> List.toArray)
    // The same words twice are a replayed page, not a second one.
    |> Array.distinctBy (fun row -> row.Input, row.Beat)
    |> Array.sortBy (fun row -> row.Run, row.Story, row.Page)
    |> Array.mapi (fun index row -> { row with Id = $"p{index + 1:D5}" })

File.WriteAllText(Path.Combine(out, "pages.json"), JsonSerializer.Serialize(rows, JsonSerializerOptions(WriteIndented = false)))
let count (test: Row -> bool) = rows |> Array.filter test |> Array.length
printfn $"{rows.Length} pages in {rows |> Array.distinctBy (fun row -> row.Run, row.Story) |> Array.length} stories of {rows |> Array.distinctBy _.Run |> Array.length} runs"
printfn $"party of two or more, all up: {count (fun row -> row.Party.Length > 1 && row.Lying.IsEmpty)}"
printfn $"moved {count _.MovedTo.IsSome}; by the question {count _.ByQuestion}; asked {count _.Asked}; not moved {count _.MovedTo.IsNone}; of those a place was made {count (fun row -> row.MovedTo.IsNone && not row.Made.IsEmpty)}; a move dropped {count (fun row -> row.MovedTo.IsNone && row.Dropped)}"
rows |> Array.countBy _.Party.Length |> Array.iter (printfn "party size %A")
