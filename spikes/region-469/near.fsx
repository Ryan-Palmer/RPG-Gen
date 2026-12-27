/// #469 step B, the second shape (docs/design/region-plan.md section 9): can each land lie near where a world's story starts,
/// and what each saved plan is about. The choosing is near-score.fsx's, without a model.
///   dotnet fsi near.fsx <482's run folder> <out folder> [--dry]
#load "../refs.fsx"

open System
open System.IO
open System.Net.Http
open System.Text.Json.Nodes
open System.Threading
open RPGGen.Core
open RPGGen.Core.Tables
open RPGGen.Core.Tables.Rows
open RPGGen.Engine

type Draft = { World: string; Arm: string; Story: int; Arc: Arc option }

let args = fsi.CommandLineArgs |> List.ofArray |> List.tail
let dry = List.contains "--dry" args
let text (name: string) (node: JsonNode) = match node[name] with null -> "" | value -> value.ToString()

let bell = Samples.drownedBell
let worlds =
    [ for folder, file in [ "another-story-482", "worlds.json"; "world-first-327", "worlds.json"; "world-first-327", "worlds2.json" ] do
          for world in (nonNull (JsonNode.Parse(File.ReadAllText(Path.Combine(__SOURCE_DIRECTORY__, "..", folder, file))))).AsArray() |> Seq.choose Option.ofObj do
              if folder = "another-story-482" || List.contains (text "Id" world) [ "canopy"; "dyers"; "glacier"; "springs"; "underland" ] then
                  text "Id" world, $"""{text "Title" world}: {text "Genre" world}. The story starts at {text "StartName" world}. {text "StartDescription" world}"""
      "bell", $"{bell.Bible.Title}: {bell.Bible.Genre}. The story starts at {bell.StartName}. {bell.StartDescription}" ]

let plans =
    [ for line in File.ReadAllLines(Path.Combine(args[0], "drafts.jsonl")) do
          let draft = Json.deserialize<Draft> line |> Result.defaultWith failwith
          match draft.Arc with
          | Some arc when draft.Arm = "K" || draft.Story <= 2 -> draft, arc
          | _ -> () ]

let engine = Shared.create (new HttpClient(Timeout = TimeSpan.FromMinutes 5.0)) Llm.defaults
let rule = "You help plan a D&D storybook game. Judge only the words given, strictly by the question."

/// Each order's odds of the answers, with the options turned round in the second.
let ask (about: string) (asked: string) (options: (string * string) list) =
    [ options; List.rev options ]
    |> List.map (fun order ->
        let prompt = [ yield about; yield asked; yield! order |> List.map (fun (word, meaning) -> $"{word}: {meaning}"); yield $"""Answer with one word: {String.Join(", ", List.map fst order)}.""" ] |> String.concat "\n"
        if dry then printfn "%s\n" prompt
        let odds = if dry then None else fst (Shared.askOdds engine "landcheck" rule prompt (List.map fst order) CancellationToken.None).Result
        options |> List.map (fun (word, _) -> odds |> Option.bind (Map.tryFind word) |> Option.defaultValue 0.0))

let aims =
    [ AimKind.FindSomebody, "to find somebody"; AimKind.GetThing, "to get a thing, or bring it back"; AimKind.StopThing, "to stop something from happening"
      AimKind.GetOut, "to get out of somewhere"; AimKind.WinOver, "to win somebody over"; AimKind.FindOut, "to find out who did something, or what is going on" ]

let natures =
    [ Nature.Heat, "heat or fire"; Nature.Cold, "cold or ice"; Nature.Dark, "darkness"; Nature.Sea, "the sea"; Nature.FreshWater, "fresh water"
      Nature.Dry, "dry land or dust"; Nature.Heights, "great heights"; Nature.Crowds, "crowds of people"; Nature.Empty, "empty, lonely land" ]

let planOf (arc: Arc) =
    let owner = arc.Acts.Head.Front.Owner |> Option.bind (fun key -> arc.Cast |> List.tryFind (fun entry -> entry.Key = key)) |> Option.map _.Name |> Option.defaultValue "nobody"
    [ yield $"THE STORY: {arc.Throughline}"
      yield $"The question it answers: {arc.Ending}"
      for act in arc.Acts do
          let turn = arc.Beats |> List.tryFind (fun beat -> beat.Act = act.Number && beat.Turn) |> Option.map (fun beat -> $" It comes to this: {beat.What}") |> Option.defaultValue ""
          yield $"Act {act.Number}: {act.Question}{turn}"
      yield $"Against them in act 1: {owner}, who wants this: {arc.Acts.Head.Front.Wants}" ]
    |> String.concat "\n"

/// The option with the most odds over both orders.
let best (each: float list list) = each |> List.transpose |> List.map List.average |> List.indexed |> List.maxBy snd |> fst

let clock = Diagnostics.Stopwatch.StartNew()
let write (file: string) (line: obj) = if not dry then File.AppendAllText(Path.Combine(args[1], file), Json.serialize line + "\n")
if not dry then
    if Directory.Exists args[1] then failwith "that run is there already"
    Directory.CreateDirectory args[1] |> ignore

for draft, arc in (if dry then List.truncate 1 plans else plans) do
    let plan = planOf arc
    let aim = ask plan "What must the heroes do in this story, more than anything else?" (aims |> List.mapi (fun index (_, words) -> string (index + 1), words))
    let nature = ask plan "Is the thing, person or danger at the heart of this story made of one of these, or bound to it?" (("0", "none of these") :: (natures |> List.mapi (fun index (_, words) -> string (index + 1), words)))
    write "plans.jsonl"
        {| World = draft.World; Way = draft.Arm; Story = draft.Story; Plan = plan; Aim = string (fst aims[best aim]); AimOdds = aim
           Nature = (match best nature with 0 -> "" | number -> string (fst natures[number - 1])); NatureOdds = nature |}

printfn "%d plans, %.0f s" plans.Length clock.Elapsed.TotalSeconds

for id, told in (if dry then List.truncate 1 worlds else worlds) do
    for row in (if dry then List.truncate 1 Regions.regions else Regions.regions) do
        let before = clock.Elapsed.TotalSeconds
        let near =
            ask $"THE WORLD: {told}\nANOTHER LAND: {row.Land}" "Could this land lie a few days' journey from where the story starts?"
                [ "YES", "it belongs in this world, and such ground and weather could be that near"; "NO", "it does not belong in this world, or its ground or weather could not be that near" ]
        write "near.jsonl" {| World = id; Land = row.Id; Yes = near |> List.map List.head; Seconds = clock.Elapsed.TotalSeconds - before |}

printfn "%d worlds, %d lands, %.0f s" worlds.Length Regions.regions.Length clock.Elapsed.TotalSeconds
