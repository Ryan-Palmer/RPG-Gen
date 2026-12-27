// A thing made a second time while somebody who is not there still holds the first. No model.
//   dotnet fsi spikes/hunt-1227/twice.fsx [from] [--show]
#load "../story-bugs/saved.fsx"

open System.IO
open RPGGen.Core

let from = fsi.CommandLineArgs |> Array.tryItem 1 |> Option.defaultValue "20261224"
let isShown = fsi.CommandLineArgs |> Array.contains "--show"

let turns =
    Directory.GetDirectories "I:/Repos/RPGGen/evals/runs"
    |> Seq.filter (fun folder -> Path.GetFileName folder >= from)
    |> Seq.sort
    |> Seq.collect (fun folder ->
        match RPGGen.Eval.StoryJudge.readStories folder with
        | Ok found -> found |> List.map (fun story -> Path.GetFileName folder, story)
        | Error _ -> [])
    |> Seq.collect Saved.turns
    |> Seq.distinctBy (fun turn -> turn.Page.Number, turn.Page.Input, turn.Page.Narration)
    |> List.ofSeq

let found =
    [ for turn in turns do
          for event in turn.Page.Events do
              match event with
              // Not the standard gear that a new foe comes with.
              | ItemCreated item when
                  (match item.Holder with
                   | HeldBy who -> List.contains who turn.Before.Party
                   | _ -> true)
                  ->
                  let first =
                      turn.Before.Items.Values
                      |> Seq.tryFind (fun other ->
                          other.Name = item.Name
                          && match other.Holder with
                             | HeldBy who ->
                                 not (List.contains who turn.Before.Party)
                                 && turn.Before.Characters[who].Location <> turn.Before.PartyLocation
                             | _ -> false)

                  match first with
                  | Some first -> turn, item, first
                  | None -> ()
              | _ -> () ]

printfn $"{turns.Length} turn pages, {found.Length} things made again"

for turn, item, first in found do
    let named = turn.Page.Input.ToLowerInvariant().Contains(item.Name.ToLowerInvariant())
    printfn $"{turn.Run} {turn.Story} p{turn.Page.Number} {item.Name} kind {item.Kind.IsWeapon} in the player's words {named}"
    if isShown then printfn $"    {turn.Page.Input}\n    now {item.Holder}, first {first.Holder}"
