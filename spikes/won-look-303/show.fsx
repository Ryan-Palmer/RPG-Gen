// #303 offline: the named pages in full, narration included. Usage: dotnet fsi spikes/won-look-303/show.fsx <owed|empty|ops>
#load "../refs.fsx"
open System.IO
open RPGGen.Core
open RPGGen.Eval
let want = fsi.CommandLineArgs[1]
let picked =
    File.ReadAllLines "spikes/won-look-303/labels.txt" |> List.ofArray |> List.filter _.StartsWith("2026")
    |> List.choose (fun line ->
        let parts = line.Split " ; "
        let one, two = parts[1].Split ' ', parts[2].Split ' '
        let id, group = let head = parts[0].Split ' ' in head[0], head[1]
        let hit (codes: string array) =
            match want with
            | "ops" -> group = "WON-MISS" && codes[4] = "O"
            | "owed" -> group = "WON-MISS" && codes[2] <> "E" && codes[3] = "Y"
            | _ -> group <> "LOST-FOUND" && (codes[1] = "N" || codes[1] = "K") && codes[0] <> "O"
        if hit one || hit two then Some id else None)
for run, ids in picked |> List.groupBy (fun id -> (id.Split '|')[0]) do
    match Images.readSet (Path.Combine("I:/Repos/RPGGen/evals/runs", run, "pages.jsonl")) with
    | Error problem -> failwithf "%A" problem
    | Ok stories ->
        for id in ids do
            let key = id.Split '|'
            let _, _, pages = stories |> List.find (fun (story, seed, _) -> story = key[1] && string seed = key[2])
            let page = pages |> List.find (fun page -> string page.Number = key[3])
            let before = pages |> List.takeWhile (fun other -> other.Number < page.Number) |> Evolve.ofPages
            printfn "## %s" id
            for _, clue in Notebook.cluesOnOffer before page.Number do printfn "OFFER: %s" clue.Text
            printfn "INPUT: %s\nBEAT: %s\nTOLD: %s" page.Input page.Beat (page.Narration.ReplaceLineEndings " ")
            for event in page.Events do
                match event with
                | LoreAdded _ | FactSet _ | ItemCreated _ | TagSet _ -> printfn "EVENT: %s" ((sprintf "%A" event).ReplaceLineEndings " " |> fun text -> text.Substring(0, min 260 text.Length))
                | _ -> ()
            printfn ""
