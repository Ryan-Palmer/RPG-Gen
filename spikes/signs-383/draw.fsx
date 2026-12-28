// The unseen set (#383): saved pages of stories from before code told ways (#469), where this build's own rule would tell
// one in a sentence of sounds, noises or lights. One page for each story; ids only. No model.
//   dotnet fsi spikes/signs-383/draw.fsx <runs folder> <first run stamp> <last run stamp> <how many> <out file>
#load "../story-bugs/saved.fsx"
open System
open System.IO
open RPGGen.Core

let args = fsi.CommandLineArgs
let isPresence (words: string) = [ "ounds of movement"; "commotion"; "noises"; "lights moving" ] |> List.exists words.Contains

let pages =
    [ for run, story in Saved.stories args[1] do
          if String.CompareOrdinal(run, args[2]) > 0 && String.CompareOrdinal(run, args[3]) < 0 then
              let turns = Saved.turns (run, story)
              for turn in turns do
                  let before = turns |> List.takeWhile (fun one -> one.Page.Number < turn.Page.Number) |> List.map _.Page
                  let rolls = turn.Page.Rolls
                  if turn.Page.Number > 1 && turn.Before.Combat.IsNone && turn.After.Combat.IsNone then
                      match WayClue.tell turn.Before before rolls None with
                      | Some(_, words) when isPresence words -> run, story.Scenario, story.Seed, turn.Page.Number, turn.Page.Beat
                      | _ -> () ]
    |> List.distinctBy (fun (_, _, _, _, beat) -> beat)

let shuffled = Array.ofList pages
Random(3835).Shuffle shuffled
let set = shuffled |> List.ofArray |> List.distinctBy (fun (run, scenario, seed, _, _) -> run, scenario, seed)
printfn $"{pages.Length} pages, {set.Length} stories"
set |> List.countBy (fun (_, scenario, _, _, _) -> scenario) |> List.sortByDescending snd |> List.truncate 12 |> printfn "%A"
set |> List.truncate (int args[4]) |> List.map (fun (run, scenario, seed, page, _) -> $"{run}\t{scenario}\t{seed}\t{page}") |> fun lines -> File.WriteAllLines(args[5], lines)
