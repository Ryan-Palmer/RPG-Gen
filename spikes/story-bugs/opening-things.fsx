// The things in an opening's event (#386): in the cast (code could make them) or only words. No model.
//   dotnet fsi spikes/story-bugs/opening-things.fsx <runs folder>
#load "saved.fsx"

open System.Text.RegularExpressions
open RPGGen.Core

let openings =
    [ for _, story in Saved.stories fsi.CommandLineArgs[1] do
          match story.Pages with
          | first :: _ when first.Number = 0 && first.Events |> List.exists _.IsArcDrafted ->
              let world = Evolve.ofPages [ first ]
              match world.Arc with
              | Some arc when arc.Opening.Situation <> "" -> first, world, arc
              | _ -> ()
          | _ -> () ]
    |> List.distinctBy (fun (first, _, arc) -> arc.Opening.Situation, first.Narration)

// A rough count only: the things these events are about.
let thing = Regex(@"\b(crate|chest|box|skiff|boat|gondola|sack|satchel|cart|wreck\w*|barrel|bell|chain|bundle|net|lantern|compass|stones)\b", RegexOptions.IgnoreCase)

let kinds =
    [ for _, world, arc in openings do
          let event = arc.Opening.Situation
          let cast = arc.Cast |> List.filter (fun entry -> entry.Kind = CastThing && PlayersView.named entry.Name event)
          let here = world.Items.Values |> Seq.exists (fun item -> item.Holder = InLocation world.PartyLocation && PlayersView.named item.Name event)
          if not (thing.IsMatch event) && cast.IsEmpty then "no such thing"
          elif here then "in the state"
          elif not cast.IsEmpty then "in the cast, not made"
          else "only words" ]

printfn $"{openings.Length} openings: %A{List.countBy id kinds}"
