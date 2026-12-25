// #486 offline: which worlds the saved runs hold with a notebook, counts by title only.
// Usage: bash spikes/heal-486/run.sh .run/heal-build worlds.fsx
open System.IO
open RPGGen.Core
open RPGGen.Eval

let rows =
    Directory.GetDirectories "I:/Repos/RPGGen/evals/runs"
    |> Array.filter (fun run -> File.Exists(Path.Combine(run, "pages.jsonl")))
    |> Array.Parallel.collect (fun run ->
        try
            match Images.readSet (Path.Combine(run, "pages.jsonl")) with
            | Ok stories ->
                [| for _, _, story in stories do
                       let story = List.ofSeq story
                       if not story.IsEmpty && story.Head.Number = 0 then
                           let world = Evolve.ofPages story
                           let held = world.Notebook.Secrets |> List.exists (fun secret -> secret.Clues |> List.exists (fun clue -> clue.Site.IsWithPerson || clue.Site.IsOnThing))
                           world.Bible.Title, held, Path.GetFileName run |]
            | Error _ -> [||]
        with _ -> [||])

for title, group in rows |> Array.groupBy (fun (title, _, _) -> title) |> Array.sortByDescending (snd >> _.Length) do
    let _, _, run = Array.last group
    printfn "%5d stories, %4d with a holder  %-40s %s" group.Length (group |> Array.filter (fun (_, held, _) -> held) |> Array.length) title run
