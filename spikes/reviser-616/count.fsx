// #616: each event that a reviser reworded, over every saved story, with why it was asked and what became of the event. No model.
//   dotnet fsi spikes/reviser-616/count.fsx <out.tsv>      (after dotnet build src/RPGGen.Eval)
// The texts are of played stories, some of them private: keep the output out of the repo.
#load "../story-bugs/saved.fsx"

open System.IO
open RPGGen.Core

let line (text: string) =
    text.Replace("\t", " ").Replace("\r", " ").Replace("\n", " ")

/// The reworded events of one page: the edits are read one after another, since two may touch one event.
let reworded (ends: World) (turn: Saved.Turn) =
    ((Evolve.fold turn.Before turn.Page.Events, []), turn.Page.Arced |> Option.defaultValue [])
    ||> List.fold (fun (world, found) event ->
        let row =
            match event, world.Arc with
            | ArcEdited(RewordBeat(key, what), cause), Some arc ->
                StoryArc.tryBeat key arc
                |> Option.map (fun old ->
                    let last = ends.Arc |> Option.bind (StoryArc.tryBeat key)
                    let reached = last |> Option.bind _.Reached |> Option.map string |> Option.defaultValue "-"
                    let kept = last |> Option.exists (fun beat -> beat.What = what)
                    $"{turn.Run}\t{turn.Story}\t{turn.Page.Number}\t{key}\t{old.Turn}\t{cause}\t{line old.What}\t{line what}\t{reached}\t{kept}")
            | _ -> None

        Evolve.fold world [ event ], found @ Option.toList row)
    |> snd

let rows =
    [ for run, story in Saved.stories "I:/Repos/RPGGen/evals/runs" do
          match Saved.turns (run, story) with
          | [] -> ()
          | turns -> yield! turns |> List.collect (reworded (List.last turns).After) ]

File.WriteAllLines(fsi.CommandLineArgs[1], rows)
printfn $"{rows.Length} reworded events"
