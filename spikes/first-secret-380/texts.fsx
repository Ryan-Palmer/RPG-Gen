// Needs the build of 2090e37ea: the change itself is out (docs/design/first-secret.md).
// #380 step 1, offline: the first secret of each new plan as this build writes it once it is earned, and as v2 wrote it.
//   dotnet fsi spikes/first-secret-380/texts.fsx <runs folder> <first run stamp> <out.jsonl>     (after building src/RPGGen.Eval)
// `now.fsx` picks the plans; the story's state is the one after the page that earned the secret.
#load "../refs.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let runs, since, out = fsi.CommandLineArgs[1], fsi.CommandLineArgs[2], fsi.CommandLineArgs[3]

type Row =
    { Run: string
      Story: string
      Lead: string
      Old: string
      New: string
      What: string
      Needs: string list
      /// What the pages so far say of them: every sentence that holds a name of theirs.
      Said: string list }

let ofStory run story (pages: Page list) =
    let worlds =
        pages |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty |> List.tail

    worlds
    |> List.tryPick (fun world -> List.tryHead world.Notebook.Secrets)
    |> Option.bind (fun first ->
        List.zip pages worlds
        |> List.tryPick (fun (page, world) ->
            let isEarned = world.Notebook.Secrets |> List.exists (fun secret -> secret.Truth = first.Truth && Notebook.earned secret)

            world.Arc
            |> Option.filter (fun _ -> isEarned)
            |> Option.bind (fun arc ->
                arc.Beats
                |> List.tryFind (fun beat -> beat.Lead = first.Truth)
                |> Option.map (fun beat ->
                    let needed = beat.Needs |> List.choose (fun key -> StoryArc.tryCast key arc)
                    let place = needed |> List.tryFind (fun entry -> entry.Kind = CastPlace) |> Option.map _.Name

                    let old =
                        match place with
                        | Some name when not (first.Truth.Contains(name, System.StringComparison.OrdinalIgnoreCase)) ->
                            $"{first.Truth} It points to {name}."
                        | _ -> first.Truth

                    let beings = needed |> List.filter (fun entry -> StoryArc.canAct entry.Kind)

                    let said =
                        pages
                        |> List.takeWhile (fun other -> other.Number <= page.Number)
                        |> List.collect (fun other ->
                            other.Narration.ReplaceLineEndings(" ").Split([| ". "; "! "; "? " |], System.StringSplitOptions.None)
                            |> List.ofArray
                            |> List.filter (fun sentence -> beings |> List.exists (fun entry -> sentence.Contains entry.Name))
                            |> List.map (fun sentence -> $"page {other.Number}: {sentence}"))

                    { Run = run
                      Story = story
                      Lead = first.Truth
                      Old = old
                      New = StoryArc.earnedTruth world first.Truth
                      What = beat.What
                      Needs = beings |> List.map (fun entry -> $"{entry.Name}: {entry.Role}")
                      Said = said }))))

let saved folder =
    let file = Path.Combine(folder, "pages.jsonl")

    if not (File.Exists file) then
        []
    else
        File.ReadLines file
        |> Seq.choose (Json.deserialize<Scorecard.SavedPage> >> Result.toOption)
        |> Seq.toList
        |> List.groupBy (fun saved -> $"{saved.Scenario}-s{saved.Seed}")
        |> List.choose (fun (story, pages) ->
            ofStory (string (Path.GetFileName folder)) story (pages |> List.map _.Page |> List.sortBy _.Number))

let rows =
    Directory.GetDirectories runs
    |> Array.filter (fun folder -> string (Path.GetFileName folder) >= since)
    |> Array.Parallel.collect (saved >> List.toArray)
    |> Array.toList
    |> List.distinctBy _.Lead

File.WriteAllLines(out, rows |> List.map Json.serialize)
printfn $"{rows.Length} plans whose first secret is an earned lead; {rows |> List.filter (fun row -> row.New <> row.Old) |> List.length} say whom it has to do with"
