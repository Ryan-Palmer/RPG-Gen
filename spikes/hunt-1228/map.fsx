// What the map's slip says of a road against the journeys that code then plays (#365). No model.
#load "../story-bugs/saved.fsx"
open RPGGen.Core
let from = fsi.CommandLineArgs |> Array.tryItem 1 |> Option.defaultValue "20261220"
let stories =
    System.IO.Directory.GetDirectories "I:/Repos/RPGGen/evals/runs"
    |> Seq.filter (fun f -> System.IO.Path.GetFileName f >= from) |> Seq.sort
    |> Seq.collect (fun f -> match RPGGen.Eval.StoryJudge.readStories f with Ok s -> s |> List.map (fun s -> System.IO.Path.GetFileName f, s) | Error _ -> [])
    |> Array.ofSeq
let rows =
    stories |> Array.Parallel.collect (fun (run, story) ->
        try
            let pages = story.Pages |> List.indexed |> List.takeWhile (fun (i, p) -> i = p.Number) |> List.map snd
            [| for n in [ pages.Length; pages.Length / 2 ] |> List.distinct |> List.filter (fun n -> n > 0) do
                 let pages = List.truncate n pages
                 let world = Evolve.ofPages pages
                 if world.Combat.IsNone then
                     let chart = Chart.ofPages pages world
                     for place in chart.Places do
                         if place.MaySetOut then
                             let journey = Road.alone pages world place.Id
                             let stops =
                                 match journey with
                                 | None -> 0
                                 | Some j -> [ 1UL .. 60UL ] |> List.filter (fun seed -> Road.travel (Rng.forKey seed 1 "x") None pages world j |> List.exists _.IsRoadStopped) |> List.length
                             let length = journey |> Option.map (Road.marching world >> Road.onFoot)
                             yield run, $"{story.Scenario}/{story.Seed}", n, place, journey, length, stops |]
        with e -> [| |])
printfn "stories %d, places to set out for %d, journeys %d" stories.Length rows.Length (rows |> Array.filter (fun (_,_,_,_,j,_,_) -> j.IsSome) |> Array.length)
let show name keep =
    let found = rows |> Array.filter keep
    printfn "== %s: %d" name found.Length
    for run, story, n, place, j, length, stops in Array.truncate 12 found do
        printfn "  %s %s p%d %s far=%A may=%b real=%A stops=%d/60 path=%A" run story n (Id.location place.Id) place.FarOff place.MayBeStopped length stops (j |> Option.map (fun j -> j.Path |> List.map Id.location))
show "a stop that the slip rules out" (fun (_,_,_,p,_,_,s) -> s > 0 && not p.MayBeStopped)
show "a journey the slip does not tell" (fun (_,_,_,p,j,_,_) -> j.IsSome && p.FarOff.IsNone)
show "another length" (fun (_,_,_,p,j,l,_) -> j.IsSome && p.FarOff.IsSome && l <> p.FarOff)
show "said to be stopped, no journey" (fun (_,_,_,p,j,_,_) -> j.IsNone && p.MayBeStopped)
show "said anything may happen, never in 60" (fun (_,_,_,p,j,_,s) -> j.IsSome && p.MayBeStopped && s = 0)
