/// #582: how many typed lines of saved play have a companion who is with the party, and on how many the question who stays
/// would be asked (`Escorted.unsure`), of how many people. No model; prints counts alone.
///   dotnet fsi spikes/stays-582/count.fsx <first run, as 20261220>
#load "../story-bugs/saved.fsx"

open System
open System.IO
open RPGGen.Core
open RPGGen.Eval

let first = fsi.CommandLineArgs[1]

let ofStory (run, story: StoryJudge.Story) =
    [ for turn in Saved.turns (run, story) do
          let world = turn.Before
          let companions = world.Party |> List.filter (fun id -> world.Characters[id].Joined.IsSome)

          if world.Combat.IsNone && not companions.IsEmpty then
              (Escorted.unsure world turn.Page.Input).Length ]

let asked =
    Directory.GetDirectories "I:/Repos/RPGGen/evals/runs"
    |> Array.filter (fun run -> String.CompareOrdinal(Path.GetFileName run, first) >= 0)
    |> Array.Parallel.collect (fun run ->
        try
            match StoryJudge.readStories run with
            | Ok found ->
                found
                |> List.collect (fun story ->
                    try
                        ofStory (Path.GetFileName run, story)
                    with _ ->
                        [])
                |> List.toArray
            | Error _ -> [||]
        with _ ->
            [||])

printfn "lines out of a fight with a companion there: %d" asked.Length

for count, lines in asked |> Array.countBy id |> Array.sort do
    printfn "people asked about %d: %d lines" count lines
