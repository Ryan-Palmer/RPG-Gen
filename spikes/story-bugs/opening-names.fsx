// #433: when the opening's event becomes page 0's record, does it name anything of the arc's that page 0 left out? No model.
//   dotnet fsi spikes/story-bugs/opening-names.fsx <runs folder>
#load "saved.fsx"

open RPGGen.Core

let openings =
    [ for run, story in Saved.stories fsi.CommandLineArgs[1] do
          match story.Pages with
          | first :: _ when first.Number = 0 && first.Events |> List.exists _.IsArcDrafted ->
              let world = Evolve.ofPages [ first ]

              match world.Arc with
              | Some arc when arc.Opening.Situation <> "" -> $"{run} {story.Scenario}/{story.Seed}", first, world, arc
              | _ -> ()
          | _ -> () ]
    |> List.distinctBy (fun (_, first, _, arc) -> arc.Opening.Situation, first.Narration)

let leaks =
    [ for name, first, world, arc in openings do
          let event = arc.Opening.Situation
          let made = arc.Cast |> List.map _.Name |> List.filter (fun one -> PlayersView.named one event)
          let left = made |> List.filter (fun one -> not (PlayersView.named one first.Narration))
          if PlayersView.namesHidden (PlayersView.seen [ first ] "" world) event then "hidden", name, event, left
          elif not left.IsEmpty then "cast only", name, event, left ]

printfn $"openings with an event: {openings.Length}; %A{leaks |> List.countBy (fun (kind, _, _, _) -> kind)}"
for kind, name, event, left in leaks |> List.truncate 60 do printfn $"{kind} | {name} | {left} | {event}"
let past = openings |> List.filter (fun (_, _, _, arc) -> arc.Opening.Situation.Length > 300)
printfn $"over 300 characters: {past.Length}"
