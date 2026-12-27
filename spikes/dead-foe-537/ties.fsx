// #537, mark 2: every saved page tied again with this build's rule. No tie a story has may be lost or changed; the new ones are listed.
// No model.  dotnet fsi spikes/dead-foe-537/ties.fsx
#load "../refs.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Eval

let runs = "I:/Repos/RPGGen/evals/runs"

let stories =
    Directory.GetDirectories runs
    |> Array.map (fun folder -> Path.GetFileName folder, Path.Combine(folder, "pages.jsonl"))
    |> Array.filter (snd >> File.Exists)
    |> Array.Parallel.collect (fun (run, file) ->
        try
            match Images.readSet file with
            | Ok stories -> [| for scenario, seed, pages in stories -> $"{run} {scenario} s{seed}", pages |]
            | Error _ -> [||]
        with _ -> [||])

let entriesOf (world: World) =
    (world.Arc |> Option.map _.Cast |> Option.toList |> List.concat) @ (world.Sides |> List.collect _.Cast)

let isBeing (entry: CastEntry) = entry.Kind = CastPerson || entry.Kind = CastCreature

type Found =
    { Text: string
      Kept: int
      Changed: string list
      New: string list
      Already: string list }

let nameOf (world: World) entity =
    match entity with
    | EntityRef.Character id -> world.Characters.TryFind id |> Option.map _.Name |> Option.defaultValue "?"
    | _ -> "?"

/// One page: the ties `bind` makes from its events now, beside the ones it saved; and the entries unbound after it whose
/// being is in the world already (`namesake`), where the old rule and the new one differ.
let onPage (story: string) (before: World) (page: Page) =
    // As in play: the page's own events, on the plan as it stood.
    let world = Evolve.fold before page.Events
    let unbound = entriesOf world |> List.filter (fun entry -> isBeing entry && entry.Bound.IsNone) |> List.map (fun entry -> entry.Key, entry) |> Map.ofList

    let ties events =
        events
        |> List.choose (function
            | CastBound(key, (EntityRef.Character _ as entity), _) when unbound.ContainsKey key -> Some(key, entity)
            | _ -> None)

    let made = page.Events |> List.choose (function CharacterCreated one -> Some(EntityRef.Character one.Id) | _ -> None)
    let saved = ties (Evolve.pageEvents page) |> List.filter (fun (_, entity) -> List.contains entity made)
    let now = ties (StoryArc.bind world page.Number page.Events)
    let show (key, entity) = $"{story} p{page.Number}: {nameOf world entity} for {unbound[key].Name}"

    let already =
        unbound.Values
        |> Seq.toList
        |> List.choose (fun entry ->
            let old =
                world.Characters.Values
                |> Seq.tryFind (fun one -> one.Kind = NonPlayer && StoryArc.sameName one.Name entry.Name)
                |> Option.map (fun one -> EntityRef.Character one.Id)

            match StoryArc.namesake world entry with
            | found when found = old -> None
            | found -> Some $"{story} p{page.Number}: {entry.Name}: {old |> Option.map (nameOf world)} -> {found |> Option.map (nameOf world)}")

    { Text = page.Narration
      Kept = saved |> List.filter (fun tie -> List.contains tie now) |> List.length
      Changed = saved |> List.filter (fun tie -> not (List.contains tie now)) |> List.map show
      New = now |> List.filter (fun tie -> not (List.contains tie saved)) |> List.map show
      Already = already }

let found =
    stories
    |> Array.Parallel.collect (fun (story, pages) ->
        pages
        |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty
        |> List.truncate pages.Length
        |> List.zip pages
        |> List.map (fun (page, before) -> onPage story before page)
        |> List.toArray)
    |> Array.toList
    |> List.distinctBy _.Text

printfn $"ties kept {found |> List.sumBy _.Kept}; changed or lost {found |> List.sumBy _.Changed.Length}; new {found |> List.sumBy _.New.Length}"
for one in found do
    for text in one.Changed do printfn "CHANGED %s" text
    for text in one.New do printfn "NEW %s" text

let isLost (text: string) = not (text.Contains ": None ->" || text.Contains ":  ->")
let already = found |> List.collect _.Already
printfn $"already in the world, now found under another article: {already.Length} pages; where the old rule had found somebody else: {already |> List.filter isLost |> List.length}"
for text in already |> List.filter isLost do printfn "OTHER %s" text
