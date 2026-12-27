/// #469 step B, the probe (docs/design/region-plan.md section 6): what the plan is about, which lands the ties leave, and
/// which of four the model picks. On #327's 48 saved plans of today's prompt; no plan is written.
///   dotnet fsi probe.fsx <runs folder> <out folder> [--dry]
#load "../refs.fsx"
#load "../world-first-327/settings.fsx"

open System
open System.IO
open System.Net.Http
open System.Text.Json.Nodes
open System.Threading
open RPGGen.Core
open RPGGen.Core.Tables
open RPGGen.Core.Tables.Rows
open RPGGen.Engine

type Draft = { World: string; Repeat: int; Arm: string; Arc: Arc option }

let args = fsi.CommandLineArgs |> List.ofArray |> List.tail
let dry = List.contains "--dry" args
let text (name: string) (node: JsonNode) = match node[name] with null -> "" | value -> value.ToString()

/// Id, title and genre, where it starts.
let worlds =
    [ for id, spec in [ "compass", Samples.compass; "bell", Samples.drownedBell; "greyhollow", Samples.greyhollow ] do
          id, $"{spec.Bible.Title}: {spec.Bible.Genre}.", $"The story starts at {spec.StartName}. {spec.StartDescription}"
      for file in [ "worlds.json"; "worlds2.json" ] do
          for world in (nonNull (JsonNode.Parse(File.ReadAllText(Path.Combine(__SOURCE_DIRECTORY__, "../world-first-327", file))))).AsArray() |> Seq.choose Option.ofObj do
              text "Id" world, $"""{text "Title" world}: {text "Genre" world}.""", $"""The story starts at {text "StartName" world}. {text "StartDescription" world}""" ]

let plans =
    [ for line in File.ReadAllLines(Path.Combine(args[0], "20261224-183022-327-places-gate", "drafts.jsonl")) do
          let draft = Json.deserialize<Draft> line |> Result.defaultWith failwith
          match draft.Arc with
          | Some arc when draft.Arm = "H" -> draft, arc
          | _ -> () ]

let engine = Shared.create (new HttpClient(Timeout = TimeSpan.FromMinutes 5.0)) Llm.defaults
let rule = "You help plan a D&D storybook game. Judge only the words given, strictly by the question."

/// One question, its options with their answer words, asked in each of these orders: the mean share of each answer.
let ask (about: string) (asked: string) (options: (string * string) list) (orders: (string * string) list list) =
    let words = options |> List.map fst

    let prompt (order: (string * string) list) =
        [ yield about; yield asked
          for word, meaning in order do yield $"{word}: {meaning}"
          yield $"""Answer with one word: {String.Join(", ", List.map fst order)}.""" ]
        |> String.concat "\n"

    if dry then
        printfn "%s\n" (prompt orders.Head)
        words |> List.map (fun word -> word, 0.0), []
    else
        let each =
            orders
            |> List.map (fun order ->
                let odds, _ = (Shared.askOdds engine "landcheck" rule (prompt order) (List.map fst order) CancellationToken.None).Result
                words |> List.map (fun word -> word, odds |> Option.bind (Map.tryFind word) |> Option.defaultValue 0.0))

        words |> List.map (fun word -> word, each |> List.averageBy (List.find (fst >> (=) word) >> snd)), each

let both options = [ options; List.rev options ]
let best answers = answers |> List.maxBy snd |> fst

let settings =
    [ Setting.City, "the streets of a city"
      Setting.Coast, "sea coast or islands"
      Setting.Water, "rivers, lakes or marsh"
      Setting.Farm, "farms, orchards and villages"
      Setting.Mountain, "mountains or high hills"
      Setting.Under, "caves, mines or halls under the ground"
      Setting.Wild, "wild land with few people, such as forest, grassland, desert or ice" ]

let aims =
    [ AimKind.FindSomebody, "to find somebody"
      AimKind.GetThing, "to get a thing, or bring it back"
      AimKind.StopThing, "to stop something from happening"
      AimKind.GetOut, "to get out of somewhere"
      AimKind.WinOver, "to win somebody over"
      AimKind.FindOut, "to find out who did something, or what is going on" ]

/// The 20 lands that the marks were written for; 20 more were added while the probe waited.
let lands = List.truncate 20 Regions.regions

let natures =
    [ Nature.Heat, "heat or fire"; Nature.Cold, "cold or ice"; Nature.Dark, "darkness"; Nature.Sea, "the sea"; Nature.FreshWater, "fresh water"
      Nature.Dry, "dry land or dust"; Nature.Heights, "great heights"; Nature.Crowds, "crowds of people"; Nature.Empty, "empty, lonely land" ]

/// The settings of a world: each asked alone, YES at a mean of a half; the likeliest one where none is.
let settingsOf (genre: string) (start: string) =
    let odds =
        [ for setting, words in settings ->
              let mean, _ = ask $"THE WORLD: {genre} {start}" $"Is a large part of the land where this story starts {words}?" [ "YES", "a large part of it"; "NO", "none of it, or only a small part" ] (both [ "YES", "a large part of it"; "NO", "none of it, or only a small part" ])
              setting, snd mean.Head ]

    match odds |> List.filter (fun (_, yes) -> yes >= 0.5) with
    | [] -> [ fst (List.maxBy snd odds) ], odds
    | found -> List.map fst found, odds

let name (arc: Arc) (key: CastKey) = arc.Cast |> List.tryFind (fun entry -> entry.Key = key) |> Option.map _.Name |> Option.defaultValue "nobody"

let planOf (arc: Arc) =
    [ yield $"THE STORY: {arc.Throughline}"
      yield $"The question it answers: {arc.Ending}"
      for act in arc.Acts do
          let turn = arc.Beats |> List.tryFind (fun beat -> beat.Act = act.Number && beat.Turn) |> Option.map (fun beat -> $" It comes to this: {beat.What}") |> Option.defaultValue ""
          yield $"Act {act.Number}: {act.Question}{turn}"
      let owner = arc.Acts.Head.Front.Owner |> Option.map (name arc) |> Option.defaultValue "nobody"
      yield $"Against them in act 1: {owner}, who wants this: {arc.Acts.Head.Front.Wants}" ]
    |> String.concat "\n"

let seedOf (id: string) = id |> Seq.fold (fun total letter -> (total * 31 + int letter) % 1_000_003) 4690

/// The lands of the right setting, best first: none whose Never holds the nature, the aim before Has, then by the seed.
/// Beside them the land that the ties put last: one refused, if there is one.
let cut (found: Setting list) (aim: AimKind) (nature: Nature option) (seed: string) =
    let ties (row: RegionRow) = row.Ties.Value
    let rows = lands |> List.filter (fun row -> row.Settings |> List.exists (fun setting -> List.contains setting found))
    let refused, left = rows |> List.partition (fun row -> nature |> Option.exists (fun nature -> List.contains nature (ties row).Never))
    let rng = Random(seedOf seed)
    let order = Map [ for row in lands -> row.Id, rng.Next() ]
    let serves (row: RegionRow) = (if List.contains aim (ties row).Aims then 0 else 1), (if nature |> Option.exists (fun nature -> List.contains nature (ties row).Has) then 0 else 1), order[row.Id]
    let ranked = List.sortBy serves left
    ranked, (List.sortBy serves refused @ [ if ranked.Length > 4 then List.last ranked ]) |> List.tryHead

let numbers = [ "1"; "2"; "3"; "4" ]

/// Each order starts one further on, and the number goes with the place in the list: so a leaning to the first shows.
let choose (plan: string) (offered: RegionRow list) =
    let turned = [ for start in 0 .. offered.Length - 1 -> List.skip start offered @ List.truncate start offered ]

    turned
    |> List.map (fun rows ->
        let options = rows |> List.mapi (fun index row -> numbers[index], $"{row.Land}")
        let mean, _ = ask plan "The first act happens in one land, near where the story starts. In which of these lands would this story be hardest for the heroes, or mean the most?" options [ options ]
        rows[int (best mean) - 1].Id, rows |> List.mapi (fun index row -> row.Id, snd mean[index]))

let clock = Diagnostics.Stopwatch.StartNew()
let write (file: string) (line: obj) = if not dry then File.AppendAllText(Path.Combine(args[1], file), Json.serialize line + "\n")
if not dry then Directory.CreateDirectory args[1] |> ignore

let ofWorld =
    [ for id, genre, start in (if dry then List.truncate 1 worlds else worlds) do
          let found, odds = settingsOf genre start
          let _, labelled, _ = Settings.worlds |> List.find (fun (other, _, _) -> other = id)
          write "worlds.jsonl" {| World = id; Found = found |> List.map string; Labelled = labelled |> List.map string; Odds = odds |> List.map (fun (setting, yes) -> string setting, yes) |}
          id, found ]
    |> Map.ofList

for draft, arc in (if dry then List.truncate 1 plans else plans) do
    let before = clock.Elapsed.TotalSeconds
    let plan = planOf arc
    let found = ofWorld.TryFind draft.World |> Option.defaultValue [ Setting.City ]
    let aimWords = aims |> List.mapi (fun index (_, words) -> string (index + 1), words)
    let aimOdds, _ = ask plan "What must the heroes do in this story, more than anything else?" aimWords (both aimWords)
    let aim = fst aims[int (best aimOdds) - 1]
    let natureWords = [ yield "0", "none of these"; yield! natures |> List.mapi (fun index (_, words) -> string (index + 1), words) ]
    let natureOdds, _ = ask plan "Is the thing, person or danger at the heart of this story made of one of these, or bound to it?" natureWords (both natureWords)
    let nature = match int (best natureOdds) with 0 -> None | number -> Some(fst natures[number - 1])
    let ranked, last = cut found aim nature $"{draft.World}{draft.Repeat}"
    let offered = List.truncate 4 ranked
    let picks = choose plan offered
    // The pick is the highest mean over the orders, not a count of firsts.
    let pick = offered |> List.sortByDescending (fun row -> picks |> List.averageBy (snd >> List.find (fst >> (=) row.Id) >> snd)) |> List.tryHead

    write "plans.jsonl"
        {| World = draft.World; Repeat = draft.Repeat; Plan = plan; Aim = string aim; AimOdds = aimOdds; Nature = nature |> Option.map string; NatureOdds = natureOdds
           Left = ranked |> List.map _.Id; Offered = offered |> List.map _.Id; ByOrder = picks |> List.map fst; Odds = picks |> List.map snd
           Pick = pick |> Option.map _.Id; Last = last |> Option.map _.Id; Seconds = clock.Elapsed.TotalSeconds - before |}

printfn "%d plans, %.0f s" plans.Length clock.Elapsed.TotalSeconds
