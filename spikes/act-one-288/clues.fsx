// #288 step 2, offline (no model): the act 1 pages that waited for a clue, by where the clue stood on that page, and
// how often a clue on offer was found.
// Usage, after `dotnet build RPGGen.slnx`: dotnet fsi spikes/act-one-288/clues.fsx <fewest pages>
#load "../refs.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Eval

let fewest = fsi.CommandLineArgs[1] |> int

/// Per act 1 turn page that waited for a clue: the story, why, and whether a clue of the aim was found on it.
let rows (story: string) (pages: Page list) =
    let worlds = pages |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty
    let steps = List.zip3 (List.truncate pages.Length worlds) pages (List.tail worlds)

    let firstEnd =
        pages
        |> List.tryPick (fun page ->
            StoryArc.eventsOf page
            |> List.tryPick (fun event ->
                match event with
                | ActEnded(1, _) -> Some page.Number
                | _ -> None))

    [ for before: World, page: Page, after: World in steps do
          if
              page.Number > 0
              && page.Round.IsNone
              && before.Arc.IsSome
              && not (World.partyDead before)
              && firstEnd |> Option.forall (fun ended -> page.Number <= ended)
              && not (StoryArc.waits before)
          then
              match StoryArc.aim before with
              | Some beat when beat.Opened.IsNone ->
                  let found =
                      StoryArc.secretOf after.Notebook beat
                      |> Option.exists (fun secret -> secret.Clues |> List.exists (fun clue -> clue.FoundOn = Some page.Number))

                  let why =
                      match StoryArc.secretOf before.Notebook beat with
                      | None -> "no secret in the notebook yet (too few clues sited, or no free slot)"
                      | Some secret ->
                          let mine =
                              Notebook.cluesOnOffer before page.Number
                              |> List.filter (fun (_, clue) -> secret.Clues |> List.exists (fun held -> held.Text = clue.Text))

                          let unfound = secret.Clues |> List.filter _.FoundOn.IsNone

                          if not mine.IsEmpty then
                              "a clue was on offer on the page"
                          elif unfound |> List.exists (fun clue -> Notebook.reachable before clue.Site) then
                              "a clue within reach, resting after a find"
                          else
                              "no unfound clue within reach"

                  yield story, why, found
              | _ -> () ]

let all =
    [ for folder in Directory.GetDirectories "I:/Repos/RPGGen/evals/runs" do
          let file = Path.Combine(folder, "pages.jsonl")

          if File.Exists file && not (folder.Contains "-223-") then
              match Images.readSet file with
              | Error _ -> ()
              | Ok stories ->
                  for name, seed, pages in stories do
                      if pages.Length >= fewest && (Evolve.ofPages pages).Arc.IsSome then
                          yield! rows $"{Path.GetFileName folder}/{name}/{seed}" pages ]

printfn "%d pages waiting for a clue, %d stories" all.Length (all |> List.map (fun (story, _, _) -> story) |> List.distinct |> List.length)

for why, found in all |> List.groupBy (fun (_, why, _) -> why) |> List.sortByDescending (snd >> List.length) do
    printfn "%5d (%2d%%) %s; a clue found on %d" found.Length (100 * found.Length / all.Length) why (found |> List.filter (fun (_, _, hit) -> hit) |> List.length)
