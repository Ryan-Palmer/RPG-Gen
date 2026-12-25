// #486 offline: the real losses, to be read; and the clues written for a holder already lost, by where they came from.
// Prints words of saved eval stories (the sample worlds).
// Usage: bash spikes/heal-486/run.sh .run/heal-build read.fsx
#load "count.fsx"
open RPGGen.Core
open Count
for story in stories do
    let worlds = Pacing.worldsOf story
    for index in 1 .. worlds.Length - 1 do
        let was = waiting worlds[index - 1] |> Map.ofList
        for (truth, text), site in waiting worlds[index] do
            match was.TryFind(truth, text), lost worlds[index] site with
            | Some held, Some how when held = site && (lost worlds[index - 1] site).IsNone ->
                let page = story[index]
                printfn "\n== %s, page %d, %A" how index site
                printfn "TRUTH %s\nCLUE %s" truth text
                printfn "OTHERS %A" (worlds[index].Notebook.Secrets |> List.filter (fun s -> s.Truth = truth) |> List.collect _.Clues |> List.map (fun c -> c.Site, c.FoundOn.IsSome))
                printfn "INPUT %s\nBEAT %s" page.Input page.Beat
            | _ -> ()

let origin =
    stories
    |> Array.Parallel.collect (fun story ->
        let worlds = Pacing.worldsOf story
        [| for (truth, text), site in worlds |> List.collect waiting |> List.distinctBy fst do
               let first = worlds |> List.findIndex (fun world -> waiting world |> List.exists (fst >> (=) (truth, text)))
               match lost worlds[first] site with
               | Some how ->
                   let arc = worlds[first].Arc |> Option.exists (fun arc -> arc.Beats |> List.exists (fun beat -> beat.Lead = truth))
                   let couldOnce = worlds |> List.truncate first |> List.exists (fun world ->
                       (match site with
                        | WithPerson id -> (World.tryCharacter id world).IsSome
                        | OnThing id -> (World.tryItem id world).IsSome
                        | _ -> false) && (lost world site).IsNone)
                   let lostBeat = worlds[first].Arc |> Option.exists (fun arc -> arc.Beats |> List.exists (fun beat -> beat.Lead = truth && beat.Lost.IsSome))
                   (if arc then "act's plan" else "plotter"), how, (if couldOnce then "was good earlier" else "never good"), lostBeat
               | None -> () |])
printfn "\norigin of clues whose holder was lost when they entered the notebook:"
origin |> Array.countBy id |> Array.sortByDescending snd |> Array.iter (printfn "  %A")
let lostOpen = stories |> Array.sumBy (fun story -> let world = Evolve.ofPages story in match world.Arc with None -> 0 | Some arc -> Notebook.openSecrets (World.parked world) world.Notebook |> List.filter (fun s -> arc.Beats |> List.exists (fun b -> b.Lead = s.Truth && b.Lost.IsSome)) |> List.length)
printfn "open secrets of a lost beat at a story's end: %d" lostOpen
