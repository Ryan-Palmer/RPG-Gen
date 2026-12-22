// #288 offline (no model): the missed pages with a won looking roll, by what the player aimed at (misses-labels.txt).
// Usage, from the repo root after `dotnet build RPGGen.slnx`: dotnet fsi spikes/act-one-288/wins.fsx
#load "../refs.fsx"
open System.IO
open RPGGen.Core
open RPGGen.Eval
let looking = [ "Investigation"; "Perception"; "Insight"; "History"; "Arcana"; "Religion"; "Nature"; "Survival"; "Medicine" ]
let labels =
    File.ReadAllLines "spikes/act-one-288/misses-labels.txt"
    |> Array.filter (fun l -> l.StartsWith "2026")
    |> Array.map (fun l ->
        let p = l.Split(' ')
        p[0], p[1])
    |> dict
let mutable cache = Map.empty
for KeyValue(key, aim) in labels do
    let k = key.Split('|')
    let stories =
        match cache.TryFind k[0] with
        | Some s -> s
        | None ->
            match Images.readSet (Path.Combine("I:/Repos/RPGGen/evals/runs", k[0], "pages.jsonl")) with
            | Ok s -> cache <- cache.Add(k[0], s); s
            | Error e -> failwithf "%A" e
    let _, _, story = stories |> Seq.find (fun (n, s, _) -> n = k[1] && string s = k[2])
    let story = List.ofSeq story
    let i = story |> List.findIndex (fun p -> string p.Number = k[3])
    let before = Evolve.ofPages (List.truncate i story)
    let page = story[i]
    let checks =
        page.Rolls |> List.choose (function Checked(a, c, dc, _, ok) when looking |> List.exists ((sprintf "%A" c).Contains) -> Some(sprintf "%A" c, dc, ok) | _ -> None)
    let outcome = if checks |> List.exists (fun (_,_,ok) -> ok) then "won" elif checks.IsEmpty then "none" else "lost"
    let offers = Notebook.cluesOnOffer before page.Number
    printfn "%s %s %s offers=%d" aim outcome key offers.Length
    if outcome = "won" && aim <> "E" then
        for _, clue in offers do
            let site =
                match clue.Site with
                | AtPlace p -> "place " + before.Locations[p].Name
                | WithPerson c -> "person " + before.Characters[c].Name
                | OnThing t -> "thing " + before.Items[t].Name
                | Anywhere how -> "anywhere: " + how
            printfn "     CLUE (%s) %s" site clue.Text
        printfn "     INPUT %s" (page.Input.Replace("\n", " "))
        printfn "     CHECKS %A" checks
        printfn "     PAGE %s" (page.Beat.Replace("\n", " "))
