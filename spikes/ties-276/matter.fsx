// #276, offline: how often a tie could matter: somebody who could have one is beside the party, and the player's turn is
// about that person (their name is in the words or the reading), or talks to them. No model. The talk words are a rough
// count for this spike only. NONE is not known here, so each count is a ceiling.
// Usage: dotnet fsi spikes/ties-276/matter.fsx <run folder> ...
#load "../refs.fsx"

open System.IO
open System.Text.RegularExpressions
open RPGGen.Core
open RPGGen.Eval

let talk = Regex(@"\b(ask|asks|say|says|tell|tells|talk|talks|speak|speaks|chat|greet|greets|thank|thanks|answer|answers|reply|replies|question|questions|persuade|persuades)\b|""", RegexOptions.IgnoreCase)

let rows =
    [ for run in fsi.CommandLineArgs |> Array.skip 1 do
          match Images.readSet (Path.Combine(run, "pages.jsonl")) with
          | Error _ -> ()
          | Ok stories ->
              for name, seed, pages in stories do
                  if pages |> List.exists (fun page -> (Evolve.pageEvents page) |> List.exists _.IsArcDrafted) then
                      let worlds = pages |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty

                      [ for page, world in List.zip pages (List.truncate pages.Length worlds) do
                            if page.Number > 0 && page.Round.IsNone then
                                let able = Ties.unasked world
                                let words = page.Input :: (page.Actions |> List.map _.Intent) |> String.concat " "
                                let about = able |> List.exists (fun person -> PlayersView.named person.Name words)
                                (not able.IsEmpty, about, about && talk.IsMatch words) ] ]

let line name (pick: bool * bool * bool -> bool) =
    let counts = rows |> List.map (List.filter pick >> List.length)
    let stories = counts |> List.filter (fun count -> count > 0) |> List.length
    printfn $"{name}: {List.sum counts} pages in {stories} stories"

printfn $"{rows.Length} stories with an arc, {rows |> List.sumBy _.Length} turn pages outside fights"
line "somebody who could have a tie is here" (fun (here, _, _) -> here)
line "and the turn is about them" (fun (_, about, _) -> about)
line "and it is talk" (fun (_, _, talk) -> talk)
