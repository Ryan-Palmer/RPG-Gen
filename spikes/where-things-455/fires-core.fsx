/// #455, #450, offline: how often play's own trigger (Core `Placed.asked`) asks, on the pages that fires.fsx counted. No model.
///   dotnet fsi spikes/where-things-455/fires-core.fsx <since> [<until>]
#load "../condition-sources-281/pages.fsx"

open System
open RPGGen.Core
open Pages

let since = fsi.CommandLineArgs[1]
let until = fsi.CommandLineArgs |> Array.tryItem 2 |> Option.defaultValue "3"

let turns =
    load (fun name -> name.StartsWith "2026" && String.CompareOrdinal(name, since) >= 0 && String.CompareOrdinal(name, until) < 0 && not (name.Contains "blind3" || name.Contains "-b3-"))
    |> List.filter _.Page.Round.IsNone
    |> List.distinctBy (fun turn -> turn.Scenario, turn.Page.Narration, turn.Page.Beat)

let asked = turns |> List.map (fun turn -> (Placed.asked turn.Before turn.Page.Actions turn.Page.Input turn.Page.Requested).Length)
let pages = asked |> List.filter ((<>) 0) |> List.length
printfn "%d pages; asked on %d (%.1f of 100), %d things" turns.Length pages (100.0 * float pages / float turns.Length) (List.sum asked)
