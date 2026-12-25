// Places in saved stories where the party has earned a truth and somebody is there to ask (#507, steps A and B). No model.
//   dotnet fsi spikes/earned-507/spots.fsx <first day> <out folder>
// `seen`: the truths that the count's readers read (answers/key.tsv), for the wording. `unseen`: the others.
#load "rows.fsx"

open System
open System.IO
open RPGGen.Core
open RPGGen.Eval

type Spot =
    { Id: string
      Run: string
      Story: string
      Truth: string
      People: string list
      /// What the player of the saved story wrote next.
      Next: string option
      Pages: Page list }

let from, out = fsi.CommandLineArgs[1], fsi.CommandLineArgs[2]

let read =
    File.ReadAllLines(Path.Combine(__SOURCE_DIRECTORY__, "answers", "key.tsv"))
    |> Array.map (fun line -> (line.Split '\t')[4])
    |> Set.ofArray

/// The first page from the earning one on, three at most, after which somebody can answer and the truth is in the notes.
let spotOf run story (pages: Page list) (worlds: World list) (secret: Secret) =
    let earned = secret.EarnedOn.Value

    [ earned .. min (earned + 2) (pages.Length - 1) ]
    |> List.tryPick (fun last ->
        let before = List.truncate (last + 1) pages
        let world = worlds[last]
        let company = Asked.company (PlayersView.world before world)
        let closed = world.Arc |> Option.exists _.Closed.IsSome

        if company.IsEmpty || world.Combat.IsSome || closed || not (List.contains secret.Truth (Notebook.recentlyEarned world before)) then
            None
        else
            Some
                { Id = ""
                  Run = run
                  Story = story
                  Truth = secret.Truth
                  People = company |> List.map (fun person -> $"{person.Name} ({person.Concept})")
                  Next = pages |> List.tryItem (last + 1) |> Option.filter _.Round.IsNone |> Option.map _.Input
                  Pages = before })

let spots =
    Directory.GetDirectories "I:/Repos/RPGGen/evals/runs"
    |> Array.sort
    |> Array.toList
    |> List.filter (fun folder ->
        let name = Path.GetFileName folder
        String.CompareOrdinal(name, from) >= 0 && Char.IsDigit name[0] && File.Exists(Path.Combine(folder, "pages.jsonl")))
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
                          if secret.EarnedOn.IsSome && not (List.contains secret.Truth leads) then
                              yield! spotOf (Path.GetFileName folder) $"{scenario} s{seed}" pages worlds secret |> Option.toList ])
    |> List.distinctBy _.Truth

Directory.CreateDirectory out |> ignore

for name, some in [ "seen", spots |> List.filter (fun spot -> read.Contains spot.Truth); "unseen", spots |> List.filter (fun spot -> not (read.Contains spot.Truth)) ] do
    let some = some |> List.mapi (fun index spot -> { spot with Id = $"{name[0]}{index + 1}" })
    File.WriteAllLines(Path.Combine(out, $"{name}.jsonl"), some |> List.map RPGGen.Engine.Json.serialize)

    let sheet =
        [ for spot in some do
              let people = String.concat "\n" (spot.People |> List.map (fun person -> $"- {person}"))
              let last = spot.Pages |> List.skip (max 0 (spot.Pages.Length - 2))
              $"# {spot.Id}\nTRUTH: {spot.Truth}\nPEOPLE THERE:\n{people}\n\n"
              for page in last do
                  $"## Page {page.Number}\nPlayer: {page.Input}\n\n{page.Narration.Trim()}\n\n" ]

    File.WriteAllText(Path.Combine(out, $"{name}.md"), String.concat "" sheet)
    printfn $"{name}: {some.Length} spots in {some |> List.distinctBy (fun spot -> spot.Run, spot.Story) |> List.length} stories"
