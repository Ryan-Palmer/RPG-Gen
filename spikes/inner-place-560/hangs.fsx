// #560, part 2: of the places that a page makes and does not go into, joined to where the party is: how many have something else of the same page in them. Counts only. No model.
//   dotnet fsi spikes/inner-place-560/hangs.fsx
#load "../story-bugs/saved.fsx"
open System.IO
open RPGGen.Core
let found =
    Directory.GetDirectories "I:/Repos/RPGGen/evals/runs"
    |> Seq.filter (fun folder -> Path.GetFileName folder >= "20261208" && Path.GetFileName folder < "2027")
    |> Seq.collect (fun folder -> match RPGGen.Eval.StoryJudge.readStories folder with Ok found -> found |> List.map (fun story -> Path.GetFileName folder, story) | Error _ -> [])
    |> Seq.collect Saved.turns
    |> Seq.distinctBy (fun turn -> turn.Page.Input, turn.Page.Narration)
    |> Seq.collect (fun turn ->
        let moved = turn.After.PartyLocation <> turn.Before.PartyLocation
        turn.Page.Events
        |> List.indexed
        |> List.choose (function
            | nth, LocationCreated place when not moved && turn.Before.Combat.IsNone && not (turn.Before.Locations.ContainsKey place.Id) && not (place.Name.StartsWith "Roadside") ->
                let (LocationId id) = place.Id
                let others = turn.Page.Events |> List.indexed |> List.filter (fun (other, event) -> other <> nth && (sprintf "%A" event).Contains $"\"{id}\"")
                Some(others |> List.map (fun (_, event) -> (sprintf "%A" event).Split([| ' '; '\n' |])[0]) |> List.distinct |> List.sort)
            | _ -> None))
    |> List.ofSeq
printfn "%d places not gone into, party did not move" found.Length
found |> List.countBy id |> List.sortByDescending snd |> List.iter (fun (kinds, count) -> printfn "%4d %A" count kinds)
