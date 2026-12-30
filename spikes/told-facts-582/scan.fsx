// #582 (docs/design/told-facts.md): what the storyteller would be told on every page of saved sheet runs, no model.
//   dotnet fsi spikes/told-facts-582/scan.fsx <out.txt> <run folder>...
// Prints each page whose facts or note differ from before. An act is joined to its refusal by its hero, as the saved page
// does not hold the pairs.
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/RPGGen.Core.dll"
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/RPGGen.Engine.dll"
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/RPGGen.Eval.dll"

open System
open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let out = fsi.CommandLineArgs[1]

let outcomes =
    fsi.CommandLineArgs
    |> Array.skip 2
    |> List.ofArray
    |> List.collect (fun run ->
        match Jsonl.read<MechanicsSheet.Outcome> (Path.Combine(run, "outcomes.jsonl")) with
        | Ok outcomes -> outcomes
        | Error error -> failwith error)

let told =
    [ for outcome in outcomes do
          let opening = (MechanicsScenes.scene outcome.Scene).Page

          for index, page in List.indexed outcome.Pages do
              let pages = opening :: List.take index outcome.Pages
              let before = Evolve.ofPages pages
              let inFight = before.Combat.IsSome || page.Events |> List.exists _.IsFightBegan

              if page.Narration <> "" && not inFight then
                  let after = Evolve.fold before page.Events
                  let shot = page.Shot |> Option.map _.Shot |> Option.defaultValue ""
                  let words = String.concat "\n" [ page.Beat; page.Summary; shot ]
                  let seen = PlayersView.seenOn pages page.Events words after

                  let played =
                      page.Actions
                      |> List.map (fun action ->
                          action,
                          page.Rolls
                          |> List.filter (function
                              | Refused(who, _) -> who = action.Actor
                              | roll -> roll.IsAttacked))

                  let was = Slice.playersFacts seen before after page.Events
                  let now = Slice.settledFacts seen before after page.Events
                  let note = SettledPrompts.note seen before after page.Events page.Rejected played (page.Input + "\n" + page.Beat)
                  $"{outcome.Id} r{outcome.Repeat}", page, List.except was now, List.except now was, note ]

let changed = told |> List.filter (fun (_, _, now, was, note) -> not (now.IsEmpty && was.IsEmpty) || note <> "")
let noted = told |> List.filter (fun (_, _, _, _, note) -> note <> "")

File.WriteAllLines(
    out,
    [ for id, page, now, was, note in changed do
          $"## {id} | {page.Input}"
          yield! was |> List.map ((+) "  - ")
          yield! now |> List.map ((+) "  + ")
          if note <> "" then
              yield! note.Trim().Split '\n' |> Array.skip 1 |> Array.map ((+) "  * ") ]
)

printfn "%d pages outside a fight; %d changed, %d with a note" told.Length changed.Length noted.Length
