// New places for the measurement after step B (#507): as spots.fsx, but no truth that an earlier step used, and nobody of
// the party fallen or unable to act. No model.
//   dotnet fsi spikes/earned-507/spots2.fsx <first day> <used.txt: truths, a line each> <out folder>
#load "../refs.fsx"

open System
open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

type Spot =
    { Id: string
      Run: string
      Story: string
      Truth: string
      People: string list
      Pages: Page list }

let from, out = fsi.CommandLineArgs[1], fsi.CommandLineArgs[3]
let used = File.ReadAllLines fsi.CommandLineArgs[2] |> Set.ofArray

/// The first page from the earning one on, three at most, after which somebody can answer and the truth is in the notes.
let spotOf run story (pages: Page list) (worlds: World list) (secret: Secret) =
    let earned = secret.EarnedOn.Value

    [ earned .. min (earned + 2) (pages.Length - 1) ]
    |> List.tryPick (fun last ->
        let before = List.truncate (last + 1) pages
        let world = worlds[last]
        let company = Asked.company (PlayersView.world before world)
        let closed = world.Arc |> Option.exists _.Closed.IsSome
        let allStand = world.Party |> List.forall (fun id -> Sheet.canAct world.Characters[id])

        if
            company.IsEmpty
            || world.Combat.IsSome
            || closed
            || not allStand
            || not (List.contains secret.Truth (Notebook.waiting world))
        then
            None
        else
            Some
                { Id = ""
                  Run = run
                  Story = story
                  Truth = secret.Truth
                  People = company |> List.map (fun person -> $"{person.Name} ({person.Concept})")
                  Pages = before })

let folders =
    Directory.GetDirectories "I:/Repos/RPGGen/evals/runs"
    |> Array.sort
    |> Array.toList
    |> List.filter (fun folder ->
        let name = Path.GetFileName folder
        String.CompareOrdinal(name, from) >= 0 && name.StartsWith "2026" && File.Exists(Path.Combine(folder, "pages.jsonl")))

let spots =
    folders
    |> List.collect (fun folder ->
        match Images.readSet (Path.Combine(folder, "pages.jsonl")) with
        | Error _ -> []
        | Ok stories ->
            [ for scenario, seed, pages in stories do
                  match (try Some(Pacing.worldsOf pages) with _ -> None) with
                  | None -> ()
                  | Some worlds ->
                      let final = List.last worlds
                      let leads = final.Arc |> Option.map (fun arc -> arc.Beats |> List.map _.Lead) |> Option.defaultValue []

                      for secret in final.Notebook.Secrets do
                          if secret.EarnedOn.IsSome && not (List.contains secret.Truth leads) && not (used.Contains secret.Truth) then
                              yield! spotOf (Path.GetFileName folder) $"{scenario} s{seed}" pages worlds secret |> Option.toList ])
    |> List.distinctBy _.Truth
    |> List.mapi (fun index spot -> { spot with Id = $"m{index + 1}" })

Directory.CreateDirectory out |> ignore
File.WriteAllLines(Path.Combine(out, "spots.jsonl"), spots |> List.map Json.serialize)

let sheet =
    [ for spot in spots do
          let people = String.concat "\n" (spot.People |> List.map (fun person -> $"- {person}"))
          let last = spot.Pages |> List.skip (max 0 (spot.Pages.Length - 2))
          $"# {spot.Id}\nTRUTH: {spot.Truth}\nPEOPLE THERE:\n{people}\n\n"
          for page in last do
              $"## Page {page.Number}\nPlayer: {page.Input}\n\n{page.Narration.Trim()}\n\n" ]

File.WriteAllText(Path.Combine(out, "spots.md"), String.concat "" sheet)
let stories = spots |> List.distinctBy (fun spot -> spot.Run, spot.Story) |> List.length
printfn $"{folders.Length} runs, {spots.Length} places in {stories} stories"
