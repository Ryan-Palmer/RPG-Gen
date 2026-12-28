/// #459, step 1: the readers' packets and the keeper's rows, drawn by dice. dotnet fsi packets.fsx <out folder>
/// The rows are not in v2: build commit d2653a19f to run it.
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/RPGGen.Core.dll"
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/RPGGen.Engine.dll"
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/RPGGen.Eval.dll"
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/FSharp.SystemTextJson.dll"

open System
open System.IO
open RPGGen.Core
open RPGGen.Core.Tables
open RPGGen.Core.Tables.Rows
open RPGGen.Engine
open RPGGen.Eval

let out = fsi.CommandLineArgs[1]
let rng = Random 459
let pick (list: 'a list) = list[rng.Next list.Length]

let shuffled (random: Random) list = list |> List.map (fun item -> random.Next(), item) |> List.sortBy fst |> List.map snd

let stories =
    [ "20261227-163452-somewhere-lands"; "20261227-165436-somewhere-rest" ]
    |> List.collect (fun run ->
        File.ReadLines $"I:/Repos/RPGGen/evals/runs/{run}/pages.jsonl"
        |> Seq.choose (Json.deserialize<Scorecard.SavedPage> >> Result.toOption)
        |> Seq.toList
        |> List.groupBy _.Scenario
        |> List.map (fun (scenario, saved) ->
            let region = Regions.regions |> List.find (fun row -> scenario.StartsWith row.Id)
            scenario, region, saved |> List.map _.Page |> List.sortBy _.Number))

let beside (settings: Setting list) =
    let fitting = stories |> List.filter (fun (_, region, _) -> region.Settings |> List.exists (fun setting -> List.contains setting settings))
    // A story with a page after goes first, as the marks ask for one.
    let longer = fitting |> List.filter (fun (_, _, pages) -> pages.Length > 1)
    let scenario, _, pages = pick (if longer.IsEmpty then fitting else longer)
    let number = if pages.Length > 1 then rng.Next(0, pages.Length - 1) else 0
    let world = pages |> List.filter (fun page -> page.Number <= number) |> Evolve.ofPages
    let bible = world.Bible

    let party =
        world.Party
        |> List.map (fun id ->
            let hero = world.Characters[id]
            let things = World.itemsHeldBy id world |> List.map _.Name |> String.concat ", "
            let what = hero.Class |> Option.defaultValue "companion"
            $"- {hero.Name}, {what}. Carries: {things}")
        |> String.concat "\n"

    let after =
        if pages.Length > number + 1 then
            pages[number + 1].Narration
        else
            "(This story has no later page.)"

    scenario,
    number,
    $"**The world:** {bible.Title}. {bible.Genre}. {bible.Tone}\n\n**The party:**\n{party}\n\n**The page before:**\n\n{pages[number].Narration}\n\n**The page after** (if they had not taken the side path):\n\n{after}"

let settingsOf (land: Terrain option) =
    match land with
    | Some Terrain.Rough -> [ Setting.Mountain; Setting.Wild ]
    | _ -> [ Setting.Farm; Setting.Water ]

let sights = OnTheRoad.met |> List.filter (fun row -> row.Kind = MetKind.Sight && row.Told.IsSome) |> shuffled rng |> List.truncate 6

let places =
    [ for row in ShutWays.shutWays do
          row.Id, "row", row.Place, row.See, beside row.Settings
      for sight in sights do
          sight.Id, "sight", "", sight.Text, beside (settingsOf sight.Land) ]
    |> shuffled rng
    |> List.mapi (fun index place -> $"P{index + 1:D2}", place)

let private distances = places |> List.map (fun (key, _) -> key, pick [ "one mile"; "two miles"; "three miles" ]) |> Map.ofList
let miles key = distances[key]

for reader in [ 1; 2 ] do
    let text =
        places
        |> shuffled (Random(4590 + reader))
        |> List.map (fun (key, (_, _, _, see, (_, _, story))) ->
            $"# {key}\n\n{story}\n\n**The side path.** A side way leaves their road, and {miles key} along it they come to this:\n\n> {see}\n")
        |> String.concat "\n\n"
    File.WriteAllText(Path.Combine(out, $"reader-{reader}.md"), text)

File.WriteAllLines(Path.Combine(out, "key.tsv"), places |> List.map (fun (key, (id, kind, _, _, (scenario, page, _))) -> $"{key}\t{id}\t{kind}\t{scenario}\t{page}"))

let partyOf (story: string) =
    let start = story.IndexOf "**The party:**"
    story[start .. story.IndexOf "**The page before" - 1].Trim()

let rowText (row: ShutWay) =
    let clues = row.Clues |> List.mapi (fun index clue -> $"- Clue {index + 1}: {clue}") |> String.concat "\n"
    $"- See: {row.See}\n- Effect: {row.Effect}\n- Note: {row.Note}\n{clues}\n- Beyond: {row.Beyond}. {row.BeyondSee}\n- Find: {row.Find}\n- Past: {row.Past}"

places
|> List.choose (fun (key, (id, kind, _, _, (_, _, story))) ->
    if kind = "row" then
        ShutWays.shutWays |> List.find (fun row -> row.Id = id) |> rowText |> sprintf "# %s\n\n%s\n\n%s\n" key (partyOf story) |> Some
    else
        None)
|> String.concat "\n"
|> fun text -> File.WriteAllText(Path.Combine(out, "keeper.md"), text)

File.WriteAllText(
    Path.Combine(out, "ways.md"),
    places
    |> List.choose (fun (key, (id, kind, _, _, _)) ->
        ShutWays.shutWays
        |> List.tryFind (fun row -> kind = "row" && row.Id = id)
        |> Option.map (fun row -> $"# {key}\n" + (row.Ways |> List.map (fun way -> $"- {way.Deed}: {way.Text}") |> String.concat "\n")))
    |> String.concat "\n\n"
)
