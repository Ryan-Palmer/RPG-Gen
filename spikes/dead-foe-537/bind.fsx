// #537: the plan's people and creatures already made under their name but for "the", and so not tied to the plan: how many, and what came of it.
// No model.  dotnet fsi spikes/dead-foe-537/bind.fsx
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
            | Ok stories ->
                [| for scenario, seed, pages in stories do
                       if pages |> List.exists (fun page -> page.Number > 0) then
                           yield $"{run} {scenario} s{seed}", pages |]
            | Error _ -> [||]
        with _ -> [||])

let entriesOf (world: World) =
    (world.Arc |> Option.map _.Cast |> Option.toList |> List.concat) @ (world.Sides |> List.collect _.Cast)

/// Each person the story made whose name is an unbound entry's, as `Names.nameKey` reads it, but not as the plan does.
let missed (story: string, pages: Page list) =
    pages
    |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty
    |> List.pairwise
    |> List.zip pages
    |> List.collect (fun (page, (before, after)) ->
        let waiting = entriesOf before |> List.filter (fun entry -> entry.Bound.IsNone && (entry.Kind = CastPerson || entry.Kind = CastCreature))

        [ for event in page.Events do
              match event with
              | CharacterCreated one when one.Kind = NonPlayer ->
                  for entry in waiting do
                      if Names.nameKey entry.Name = Names.nameKey one.Name && not (StoryArc.sameName entry.Name one.Name) then
                          let later = pages |> List.filter (fun other -> other.Number > page.Number)

                          let again =
                              later
                              |> List.tryFind (fun other ->
                                  other.Events
                                  |> List.exists (function
                                      | CharacterCreated other -> Names.nameKey other.Name = Names.nameKey entry.Name
                                      | _ -> false))

                          let final = Evolve.ofPages pages
                          yield page.Narration, $"{story} p{page.Number}: {one.Name} for {entry.Name}; made again p{again |> Option.map _.Number}; {final.Characters[one.Id].Life}"
              | _ -> () ])

// The tied ones, for the share.
let withPlan = stories |> Array.filter (fun (_, pages) -> not (entriesOf (Evolve.ofPages pages)).IsEmpty)
let found = withPlan |> Array.toList |> List.collect missed |> List.distinctBy fst
printfn $"stories {stories.Length}, with a plan {withPlan.Length}; missed {found.Length}"
for _, text in found do printfn $"%s{text}"

/// The Sentry's page 21 as it would have been told, had page 9 tied it to the plan: what the notes to the storyteller ask for.
let sentry = stories |> Array.find (fun (name, _) -> name = "20261225-191404-435-last-greyhollow-1 greyhollow-long s1") |> snd
let before21 = sentry |> List.filter (fun page -> page.Number < 21)
let key = (entriesOf (Evolve.ofPages before21) |> List.find (fun entry -> entry.Name = "The Iron Sentry")).Key

let tied =
    before21
    |> List.map (fun page ->
        if page.Number = 9 then
            { page with Events = page.Events @ [ CastBound(key, EntityRef.Character(CharacterId "iron-sentry"), 9) ] }
        else
            page)

for name, pages in [ "as it was", before21; "tied on page 9", tied ] do
    let world = Evolve.ofPages pages
    let notes = RPGGen.Engine.NotebookPrompts.notebookNote world pages false false
    let asks = notes.Split '\n' |> Array.filter (fun line -> line.StartsWith "IF THE ACTION" || line.StartsWith "THE STORY'S NEXT")
    printfn $"%s{name}: {asks.Length} lines ask for it"
    for line in asks do printfn "  %s" line
    printfn $"  beats the plan's own rule (StoryArc.lost) then gives up: %A{StoryArc.lost world |> List.map _.Key}"
