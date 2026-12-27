// The five marks that need no model, on the plans of #561's run (docs/design/plan-people.md). Its runner saved the names, kinds, roles and
// pronouns of the cast, the fronts' wants and the events; not the cast's wants, the leads or the routes.
// Run: dotnet fsi spikes/plan-people-323/test-plans.fsx <folder of N.jsonl, T1.jsonl, T2.jsonl> <folder for the readers' sheets>
#load "../refs.fsx"
#load "../act-journey/openings.fsx"
#load "checks.fsx"

open System
open System.IO
open System.Text.Json
open RPGGen.Core
open Openings

let folder, sheets = fsi.CommandLineArgs[1], fsi.CommandLineArgs[2]
let spikes = Path.Combine(__SOURCE_DIRECTORY__, "..")

let specs =
    [ for file in [ "act-journey/shut/worlds.json"; "event-place-469/worlds-k.json"; "event-place-469/worlds-l.json" ] do
          for world in JsonDocument.Parse(File.ReadAllText(Path.Combine(spikes, file))).RootElement.EnumerateArray() do
              written world ]
    |> Map.ofList

let text (name: string) (node: JsonElement) =
    match node.TryGetProperty name with
    | true, value when value.ValueKind = JsonValueKind.String -> string (value.GetString())
    | _ -> ""

let list (name: string) (node: JsonElement) =
    match node.TryGetProperty name with
    | true, value when value.ValueKind = JsonValueKind.Array -> List.ofSeq (value.EnumerateArray())
    | _ -> []

let kinds = Map [ "CastPerson", CastPerson; "CastCreature", CastCreature; "CastPlace", CastPlace; "CastThing", CastThing ]
let pronouns = Map [ "She", Pronouns.She; "He", Pronouns.He; "They", Pronouns.They; "It", Pronouns.It ]

let planOf (world: World) (node: JsonElement) : Event list =
    let start = world.Locations[world.PartyLocation].Name

    let cast =
        list "Cast" node
        |> List.mapi (fun index entry ->
            let name, kind = text "Name" entry, kinds[text "Kind" entry]
            let met = world.Characters.Values |> Seq.tryFind (fun someone -> StoryArc.sameName someone.Name name)

            { Key = CastKey $"k{index + 1}"
              Kind = kind
              Name = name
              Role = text "Role" entry
              Wants = None
              Bound =
                if name = start then Some(Location world.PartyLocation, 0)
                else met |> Option.map (fun someone -> Character someone.Id, 0)
              Safe = false
              Hub = None
              Pronouns = pronouns.TryFind(text "Pronouns" entry) })

    let keyOf name = cast |> List.tryFind (fun entry -> entry.Name = name) |> Option.map _.Key

    [ ArcDrafted
          { Throughline = text "Throughline" node
            Ending = text "Ending" node
            Opening = { Place = CastKey "k1"; Situation = text "Situation" node; Present = [] }
            Acts =
              list "Fronts" node
              |> List.mapi (fun index front ->
                  { Number = index + 1
                    Question = if index = 0 then text "Question" node else ""
                    Front =
                      { Name = text "Name" front
                        Owner = keyOf (text "Owner" front)
                        Wants = text "Wants" front
                        Steps = []
                        Pace = ClockPace.Steady
                        TimeBound = false }
                    Began = None
                    Ended = None
                    Detailed = false })
            Beats =
              list "Events" node
              |> List.mapi (fun index event ->
                  { Key = BeatKey $"a{index + 1}"
                    Act = event.GetProperty("Act").GetInt32()
                    What = text "What" event
                    Lead = ""
                    Turn = event.GetProperty("Turn").GetBoolean()
                    Needs = []
                    Routes = []
                    Opened = None
                    Pushed = None
                    Reached = None
                    Lost = None })
            Cast = cast
            Closed = None } ]

let results =
    [ for arm in [ "T1"; "T2"; "N" ] do
          for line in File.ReadAllLines(Path.Combine(folder, arm + ".jsonl")) do
              let node = JsonDocument.Parse(line).RootElement

              if text "Failed" node = "" then
                  let id = text "World" node

                  let world =
                      match Setup.opening specs[id] with
                      | Ok events -> Evolve.fold Evolve.empty events
                      | Error problems -> failwithf "%A" problems

                  let plan = planOf world node
                  id, world, plan, Recast.people world [] plan ]

let plain = results |> List.map (fun (_, world, before, after) -> world, before, after)
Checks.report plain

// Mark 5: plans of different worlds that share a word of a person's own name.
let nameWords plan =
    Checks.castOf plan
    |> List.filter Checks.isSingle
    |> List.collect (fun entry -> Checks.words entry.Name)
    |> List.filter (fun word -> word.Length > 3 && not (Names.isGeneric (word.ToLowerInvariant())))
    |> Set.ofList

let repeats pick =
    let sets = results |> List.map (fun (id, _, before, after) -> id, nameWords (pick (before, after)))
    let pairs = [ for index, (one, first) in List.indexed sets do for other, second in List.skip (index + 1) sets do if one <> other then Set.intersect first second ]
    let shared = pairs |> List.filter (fun both -> not both.IsEmpty)
    let most = shared |> List.collect List.ofSeq |> List.countBy id |> List.sortByDescending snd |> List.truncate 6
    $"{shared.Length} of {pairs.Length} pairs ({100.0 * float shared.Length / float pairs.Length:F1}%%): %A{most}"

printfn $"share a name word, as written: {repeats fst}"
printfn $"share a name word, recast: {repeats snd}"

// The readers' sheets: every plan where somebody changed, once as written and once recast, one version in each of two sheets.
Directory.CreateDirectory sheets |> ignore
let changed = results |> List.filter (fun (_, _, before, after) -> before <> after)

let sheet (id: string) (number: int) (plan: Event list) =
    let arc = plan |> List.pick (function ArcDrafted arc -> Some arc | _ -> None)
    let spec = specs[id]
    let nameOf key = StoryArc.tryCast key arc |> Option.map _.Name |> Option.defaultValue "nobody"

    String.concat
        "\n"
        [ yield $"## Plan {number}"
          yield $"World: {spec.Bible.Genre}. {spec.Bible.Tone}. The story starts at {arc.Cast.Head.Name}."
          yield $"- What it is about: {arc.Throughline}"
          yield $"- What it asks: {arc.Ending}"
          yield $"- As the book opens: {arc.Opening.Situation}"
          for act in arc.Acts do yield $"- Act {act.Number}: {act.Front.Name}. {nameOf (act.Front.Owner |> Option.defaultValue (CastKey String.Empty))} wants: {act.Front.Wants}"
          for beat in arc.Beats do yield $"- It happens: {beat.What}"
          yield "- People:"
          for entry in arc.Cast do
              if entry.Kind = CastPerson then
                  let known = entry.Pronouns |> Option.map Pronouns.written |> Option.defaultValue "-"
                  yield $"  - {entry.Name} ({known}): {entry.Role}"
          yield "" ]

let order = changed |> List.indexed |> List.sortBy (fun (index, _) -> (index * 37 + 11) % 101)

for name, flip in [ "a", 0; "b", 1 ] do
    let rows = order |> List.mapi (fun place (index, (id, _, before, after)) -> let isNew = (index + flip) % 2 = 0 in sheet id (place + 1) (if isNew then after else before), $"{place + 1}\t{index}\t{id}\t{isNew}")
    File.WriteAllText(Path.Combine(sheets, $"sheet-{name}.md"), rows |> List.map fst |> String.concat "\n")
    File.WriteAllLines(Path.Combine(sheets, $"key-{name}.tsv"), rows |> List.map snd)

printfn $"sheets of {changed.Length} plans"
