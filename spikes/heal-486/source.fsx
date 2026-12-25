// #486, no model: who wrote the clues that a person or a thing held while they waited: the act's plan or the plotter. Saved eval stories.
// And eight leads and events of plans, to read side by side.
open System.IO
open RPGGen.Core
open RPGGen.Eval

let stories =
    Directory.GetDirectories "I:/Repos/RPGGen/evals/runs"
    |> Array.filter (fun run -> File.Exists(Path.Combine(run, "pages.jsonl")))
    |> Array.Parallel.collect (fun run ->
        try
            match Images.readSet (Path.Combine(run, "pages.jsonl")) with
            | Ok stories -> [| for _, _, story in stories -> List.ofSeq story |]
            | Error _ -> [||]
        with _ ->
            [||])
    |> Array.filter (fun story -> not story.IsEmpty && story.Head.Number = 0 && story.Length > 6)
    |> Array.sortByDescending _.Length
    |> Array.distinctBy (fun story -> story |> List.truncate 3 |> List.map _.Narration)

let held =
    stories
    |> Array.Parallel.collect (fun story ->
        [| let worlds = Pacing.worldsOf story
           let leads = worlds |> List.collect (fun world -> world.Arc |> Option.map (fun arc -> arc.Beats |> List.map _.Lead) |> Option.defaultValue []) |> Set.ofList

           yield!
               [ for world in worlds do
                     for secret in world.Notebook.Secrets do
                         for clue in secret.Clues do
                             if clue.Site.IsWithPerson || clue.Site.IsOnThing then
                                 leads.Contains secret.Truth, secret.Truth, clue.Text, clue.Site.IsWithPerson ]
               |> List.distinct |])

printfn "%d stories; held clues by (the plan wrote it, with a person): %A" stories.Length (held |> Array.countBy (fun (plan, _, _, person) -> plan, person))

let beats =
    Images.readSet fsi.CommandLineArgs[1]
    |> Result.map (fun stories ->
        [ for _, _, story in stories do
              match (Evolve.ofPages [ List.head (List.ofSeq story) ]).Arc with
              | Some arc -> yield! arc.Beats |> List.truncate 1
              | None -> () ])
    |> Result.defaultValue []

for beat in beats |> List.truncate 8 do
    printfn "\nWHAT: %s\nLEAD: %s" beat.What beat.Lead
