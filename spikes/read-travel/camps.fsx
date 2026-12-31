// Long rests in the saved stories (no model): who outside the party is wounded beside it, and what the picture of a rest shows.
#load "../refs.fsx"
open System
open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let rests =
    Directory.GetDirectories "I:/Repos/RPGGen/evals/runs"
    |> Array.filter (fun run -> not (run.Contains "blind") && File.Exists(Path.Combine(run, "pages.jsonl")))
    |> Array.Parallel.collect (fun run ->
        try
            let text = File.ReadAllLines(Path.Combine(run, "pages.jsonl"))
            if text |> Array.exists _.Contains("LongRestEnded") |> not then [||] else
            text
            |> Seq.choose (Json.deserialize<Scorecard.SavedPage> >> Result.toOption)
            |> Seq.toList
            |> List.groupBy (fun saved -> saved.Scenario, saved.Seed)
            |> List.collect (fun (_, saved) ->
                let pages = saved |> List.map _.Page |> List.sortBy _.Number
                if pages.Head.Number <> 0 then [] else
                List.zip pages (Evolve.empty :: Pacing.worldsOf pages |> List.truncate pages.Length)
                |> List.filter (fun (page, _) -> page.Events |> List.exists _.IsLongRestEnded))
            |> List.toArray
        with _ -> [||])
    |> Array.distinctBy (fun (page, _) -> page.Input, page.Narration)

printfn "%d pages with a long rest, %d on the road" rests.Length (rests |> Array.filter (fun (page, _) -> page.Events |> List.exists _.IsRoadTaken) |> Array.length)

for page, before in rests do
    for who in before.Characters.Values do
        if who.Location = before.PartyLocation && not (List.contains who.Id before.Party) && who.Life = Alive && who.Hp.Current < who.Hp.Max then
            printfn "WOUNDED %s (%A, %d of %d, %A) | %s" who.Name who.Attitude who.Hp.Current who.Hp.Max (Map.toList who.Conditions |> List.map fst) page.Input

let fought = rests |> Array.filter (fun (page, _) -> page.Events |> List.exists _.IsFightBegan)
printfn "%d rest pages begin a fight" fought.Length
for page, _ in fought do printfn "FIGHT %s | %s" page.Input (page.Narration.ReplaceLineEndings " ")

let sky = rests |> Array.filter (fun (page, _) -> page.Setting |> Option.exists _.UnderSky)
printfn "%d rest pages under the sky" sky.Length
for page, before in sky |> Array.truncate 45 do
    page.Shot |> Option.iter (fun shot -> printfn "SHOT %s | %s | %s" (Illustrate.partOfDay (Evolve.fold before page.Events).Clock) shot.Shot shot.Mood)

// The clock at the end of each rest page off the road, by the hour.
rests
|> Array.filter (fun (page, _) -> page.Events |> List.exists _.IsRoadTaken |> not)
|> Array.countBy (fun (page, before) ->
    let hour = World.minutes (Evolve.fold before page.Events).Clock % 1440 / 60
    hour, (page.Setting |> Option.exists _.UnderSky))
|> Array.sort
|> Array.iter (fun ((hour, sky), count) -> printfn "HOUR %02d %s %d" hour (if sky then "sky" else "-") count)
