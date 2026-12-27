/// The smoke run of the lands as places to begin (docs/design/somewhere-new.md sections 4 and 6): the blind packs and the marks. No model.
///   dotnet fsi read.fsx lines                                          the scenario files, from the openings themselves
///   dotnet fsi read.fsx pack <out folder> <run folder>...
///   dotnet fsi read.fsx score <out folder> <reader>...                 reads <reader>-openings.tsv and <reader>-plans.tsv
#load "../refs.fsx"

open System
open System.IO
open System.Security.Cryptography
open System.Text
open System.Text.Json.Nodes
open RPGGen.Core
open RPGGen.Engine

type Key =
    { Opening: int; Plan: int; Land: bool; Story: string; Places: string list; State: string list; Failed: int; Invariants: int; Seconds: float }

let tales = [ "compass"; "bell"; "greyhollow" ]
let hash (words: string) = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes words))

/// The two places the players set out for: the first two that the start tells of. With one only, the second is the start.
let asked (spec: Setup.OpeningSpec) =
    match spec.Nearby |> List.map _.Name with
    | first :: second :: _ -> [ first; second ]
    | [ first ] -> [ first; spec.StartName ]
    | [] -> failwith $"{spec.Bible.Title} tells of no place"

let script spec =
    match asked spec with
    | [ first; second ] ->
        let inLine (name: string) = if name.StartsWith "The " then $"the {name.Substring 4}" else name
        [ $"We go to {inLine first}."; "We ask somebody here what is going on."; $"We leave here and go to {inLine second}." ]
    | _ -> failwith "two places"

let planOf (arc: Arc) =
    let name (key: CastKey) = arc.Cast |> List.tryFind (fun entry -> entry.Key = key) |> Option.map _.Name |> Option.defaultValue "nobody"

    [ yield $"THE STORY: {arc.Throughline}"
      yield $"The question it answers: {arc.Ending}"
      yield $"It opens so: {arc.Opening.Situation}"
      for act in arc.Acts do
          let turn = arc.Beats |> List.tryFind (fun beat -> beat.Act = act.Number && beat.Turn) |> Option.map (fun beat -> $" It comes to this: {beat.What}") |> Option.defaultValue ""
          let owner = act.Front.Owner |> Option.map name |> Option.defaultValue "a danger that is nobody's plan"
          yield $"Act {act.Number}: {act.Question} Against them: {owner} ({act.Front.Wants}){turn}"
      yield "Its people, places and things:"
      for entry in arc.Cast do yield $"- {entry.Name}: {entry.Role}" ]
    |> String.concat "\n"

let specOf (scenario: string) =
    Samples.scenarioOpenings |> Map.tryPick (fun key spec -> if scenario = key || scenario = $"{key}-smoke" then Some(key, spec) else None)

let stories (run: string) =
    let node (line: string) = JsonNode.Parse line |> Option.ofObj |> Option.get
    let text (node: JsonNode) (name: string) = node[name] |> Option.ofObj |> Option.map string |> Option.get

    File.ReadLines(Path.Combine(run, "pages.jsonl"))
    |> Seq.map node
    |> Seq.map (fun line -> (text line "Scenario", int (text line "Seed")), Json.deserialize<Page> ((line["Page"] |> Option.ofObj |> Option.get).ToJsonString()) |> Result.defaultWith failwith)
    |> Seq.toList
    |> List.groupBy fst
    |> List.map (fun ((scenario, seed), pages) -> scenario, seed, pages |> List.map snd |> List.sortBy _.Number)

let worldAfter (pages: Page list) = pages |> List.fold (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty

let hereAfter (pages: Page list) =
    let world = worldAfter pages
    world.Locations[world.PartyLocation].Name

let args = fsi.CommandLineArgs |> List.ofArray |> List.tail

match args with
| [ "lines" ] ->
    let writeWith (lines: Setup.OpeningSpec -> string list) (set: string) (keys: string list) =
        let folder = Path.Combine("evals", "scenarios", set)
        Directory.CreateDirectory folder |> ignore
        for key in keys do
            let lines = lines Samples.scenarioOpenings[key] |> List.map Json.serialize |> String.concat ",\n    "
            File.WriteAllText(Path.Combine(folder, $"{key}-smoke.json"), $"{{\n  \"opening\": \"{key}\",\n  \"script\": [\n    {lines}\n  ]\n}}\n")

    let write = writeWith script
    write "somewhere-tales" tales
    let lands = Samples.scenarioOpenings |> Map.keys |> Seq.filter (fun key -> not (List.contains key ("lone" :: tales))) |> List.ofSeq
    // The first six by the hash; the rule that gave each its kind of start is the same order (section 6).
    write "somewhere-lands" (lands |> List.sortBy (fun key -> hash ("somewhere-new" + key)) |> List.truncate 6)
    // After the pass: the other ten, their openings alone.
    writeWith (fun _ -> []) "somewhere-rest" (lands |> List.sortBy (fun key -> hash ("somewhere-new" + key)) |> List.skip 6)

| [ "rest"; out; run ] ->
    Directory.CreateDirectory out |> ignore

    [ for index, (scenario, _, pages) in List.indexed (stories run) do
          let _, spec = (specOf scenario).Value
          let heroes = spec.Party |> List.map (fun hero -> $"- {hero.Name}: {hero.Concept}") |> String.concat "\n"
          $"## {index + 1}\n\nTHE WORLD: {spec.Bible.Title}. {spec.Bible.Genre}. Magic: {spec.Bible.Magic}. Limits: {spec.Bible.Limits}.\n\nTHE HEROES:\n{heroes}\n\nWHERE IT STARTS: {spec.StartName}. {spec.StartDescription}\n\nTHE FIRST PAGE:\n\n{pages.Head.Narration}\n" ]
    |> fun parts -> File.WriteAllLines(Path.Combine(out, "openings.md"), parts)

    for index, (scenario, _, pages) in List.indexed (stories run) do
        printfn "%d %s, %d broken invariants" (index + 1) scenario (Invariants.checkPage Evolve.empty pages.Head |> List.length)

| "pack" :: out :: runs ->
    let all =
        [ for run in runs do
              for scenario, seed, pages in stories run do
                  match specOf scenario with
                  | Some(key, spec) -> key, spec, $"{key}-{seed}", pages
                  | None -> failwith $"no opening for {scenario}" ]

    let order (salt: string) = all |> List.sortBy (fun (_, _, story, _) -> hash (salt + story)) |> List.mapi (fun index (_, _, story, _) -> story, index + 1) |> Map.ofList
    let first, second = order "openings", order "plans"
    Directory.CreateDirectory out |> ignore

    let world (spec: Setup.OpeningSpec) =
        let heroes = spec.Party |> List.map (fun hero -> $"- {hero.Name}: {hero.Concept}") |> String.concat "\n"
        $"THE WORLD: {spec.Bible.Title}. {spec.Bible.Genre}. Magic: {spec.Bible.Magic}. Limits: {spec.Bible.Limits}.\n\nTHE HEROES:\n{heroes}\n\nWHERE IT STARTS: {spec.StartName}. {spec.StartDescription}"

    all
    |> List.sortBy (fun (_, _, story, _) -> first[story])
    |> List.map (fun (_, spec, story, pages) ->
        let places = asked spec
        let told =
            pages
            |> List.map (fun page ->
                match page.Number with
                | 0 -> $"THE FIRST PAGE:\n\n{page.Narration}"
                | 1 -> $"THE PLAYERS (FIRST: {places[0]}): {page.Input}\n\n{page.Narration}"
                | 3 -> $"THE PLAYERS (SECOND: {places[1]}): {page.Input}\n\n{page.Narration}"
                | _ -> $"THE PLAYERS: {page.Input}\n\n{page.Narration}")
            |> String.concat "\n\n"
        $"## {first[story]}\n\n{world spec}\n\n{told}\n")
    |> fun parts -> File.WriteAllLines(Path.Combine(out, "openings.md"), parts)

    let planned (_, spec: Setup.OpeningSpec, story: string, pages: Page list) =
        let arc = pages.Head.Events |> List.tryPick (function ArcDrafted arc -> Some arc | _ -> None)
        let plan = arc |> Option.map planOf |> Option.defaultValue "NO PLAN"
        $"## {second[story]}\n\nTHE WORLD: {spec.Bible.Title}. {spec.Bible.Genre}. It starts at {spec.StartName}.\n\n{plan}\n"

    File.WriteAllLines(Path.Combine(out, "plans.md"), all |> List.sortBy (fun (_, _, story, _) -> second[story]) |> List.map planned)

    [ for key, spec, story, pages in all ->
          { Opening = first[story]
            Plan = second[story]
            Land = not (List.contains key tales)
            Story = story
            Places = asked spec
            State = [ 1; 3 ] |> List.map (fun turn -> if pages.Length > turn then hereAfter (List.truncate (turn + 1) pages) else "no page")
            Failed = 4 - pages.Length
            Invariants = pages |> List.indexed |> List.sumBy (fun (index, page) -> Invariants.checkPage (worldAfter (List.truncate index pages)) page |> List.length)
            Seconds = pages.Head.Timings |> Map.toList |> List.sumBy snd } ]
    |> List.map Json.serialize
    |> fun lines -> File.WriteAllLines(Path.Combine(out, "key.jsonl"), lines)

    printfn "%d stories in the pack" all.Length

| "score" :: out :: readers ->
    let keys = File.ReadAllLines(Path.Combine(out, "key.jsonl")) |> List.ofArray |> List.map (Json.deserialize<Key> >> Result.defaultWith failwith)

    let read (file: string) =
        File.ReadAllLines(Path.Combine(out, file))
        |> List.ofArray
        |> List.filter (String.IsNullOrWhiteSpace >> not)
        |> List.map (fun line -> let cells = line.Split '\t' |> Array.map _.Trim() in int cells[0], cells)
        |> Map.ofList

    let read = [ for reader in readers -> reader, read $"{reader}-openings.tsv", read $"{reader}-plans.tsv" ]
    let count land rule = keys |> List.filter (fun key -> key.Land = land && rule key) |> List.length
    let mark (name: string) (words: string) passed = printfn "%s %s: %s" (if passed then "pass" else "FAIL") name words

    for reader, openings, plans in read do
        let yes (cell: int) (key: Key) = openings[key.Opening][cell] = "YES"
        let hangs (key: Key) = plans[key.Plan][1] = "YES"
        mark "N1" $"{reader}: opening works {count true (yes 1)} of 6 lands, {count false (yes 1)} of 6 tales (5)" (count true (yes 1) >= 5)
        mark "N2" $"{reader}: keeps to the world {count true (yes 2)} of 6 lands, {count false (yes 2)} of 6 tales (6)" (count true (yes 2) = 6)
        mark "N5" $"{reader}: hangs together {count true hangs} of 6 lands, {count false hangs} of 6 tales (4, and at most 1 fewer)" (count true hangs >= 4 && count true hangs >= count false hangs - 1)
        printfn "     R %s: would go on playing %d lands, %d tales" reader (count true (yes 5)) (count false (yes 5))

    let same (one: string) (other: string) = Slug.ofPlace one = Slug.ofPlace other
    let moves land = [ for key in keys do if key.Land = land then for turn in [ 0; 1 ] -> key, turn ]
    // The page counts when every reader has the party there or on the way, as #484 counted it.
    let pageThere (key: Key, turn: int) = read |> List.forall (fun (_, openings, _) -> openings[key.Opening][3 + turn] <> "NO")
    let stateThere (key: Key, turn: int) = same key.State[turn] key.Places[turn]
    let before (key: Key, turn: int) = if turn = 0 then specOf (key.Story.Substring(0, key.Story.LastIndexOf '-')) |> Option.map (fun (_, spec) -> spec.StartName) |> Option.get else key.State[0]
    let elsewhere move = not (stateThere move) && not (same (fst move).State[snd move] (before move))
    let right land = moves land |> List.filter (fun move -> pageThere move && stateThere move) |> List.length
    let astray land = moves land |> List.filter elsewhere |> List.length
    mark "N3" $"page and state both right {right true} of 12 land moves, {right false} of 12 tale moves (6, and at most 2 fewer)" (right true >= 6 && right true >= right false - 2)
    mark "N4" $"state goes elsewhere {astray true} of 12 land moves, {astray false} of 12 tale moves (1)" (astray true <= 1)
    let bad land = keys |> List.filter (fun key -> key.Land = land) |> List.sumBy (fun key -> key.Failed + key.Invariants) |> (+) (6 - count land (fun _ -> true)) // a start that failed left no story
    mark "N6" $"failed starts or turns, broken invariants: {bad true} in the lands, {bad false} in the tales (0)" (bad true = 0)
    for key in keys |> List.sortBy (fun key -> not key.Land, key.Story) do
        let kinds = read |> List.map (fun (_, _, plans) -> plans[key.Plan][2]) |> String.concat " / "
        printfn "     %s: start %.0f s; %s; asked %A, state %A" key.Story key.Seconds kinds key.Places key.State
| _ -> failwith "lines, pack or score"
