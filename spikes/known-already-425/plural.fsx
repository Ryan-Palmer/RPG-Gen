// #425: the plan's people and creatures whom a page made under the same name but for a last "s" ("The Silent Sentinels", "Silent Sentinel"): how many. No model.
//   dotnet fsi spikes/known-already-425/plural.fsx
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

let single (name: string) = (Names.nameKey name).Split ' ' |> Array.map (fun word -> word.TrimEnd 's') |> String.concat " "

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
                      if single entry.Name = single one.Name && Names.nameKey entry.Name <> Names.nameKey one.Name then
                          let later = pages |> List.filter (fun other -> other.Number > page.Number)

                          let again =
                              later
                              |> List.tryFind (fun other ->
                                  other.Events
                                  |> List.exists (function
                                      | CharacterCreated other -> single other.Name = single entry.Name
                                      | _ -> false))

                          let final = Evolve.ofPages pages
                          yield page.Narration, $"{story} p{page.Number}: {one.Name} for {entry.Name}; made again p{again |> Option.map _.Number}; {final.Characters[one.Id].Life}"
              | _ -> () ])

// The tied ones, for the share.
let withPlan = stories |> Array.filter (fun (_, pages) -> not (entriesOf (Evolve.ofPages pages)).IsEmpty)
let found = withPlan |> Array.toList |> List.collect missed |> List.distinctBy fst
printfn $"stories {stories.Length}, with a plan {withPlan.Length}; missed {found.Length}"
for _, text in found do printfn $"%s{text}"

