// The wrong cases for whom an event waits: is the person its only hold, on how many pages that end there, and did it come?
// And who made each parted person, and on which page. dotnet fsi spikes/log-behind/waits.fsx <cases.tsv> (run, story, page, id, tag)
#load "../refs.fsx"
open System
open System.IO
open RPGGen.Core
open RPGGen.Eval
for line in File.ReadAllLines fsi.CommandLineArgs[1] do
    match line.Split '\t' with
    | [| run; story; page; idText; tag |] ->
        let id, number = CharacterId idText, int page
        match StoryJudge.readStories $"I:/Repos/RPGGen/evals/runs/{run}" with
        | Error _ -> ()
        | Ok found ->
            let one = found |> List.find (fun one -> $"{one.Scenario}/{one.Seed}" = story)
            let worlds = one.Pages |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty |> List.tail |> Array.ofList
            let isThem entry = StoryArc.entityOf entry = Some(Character id)
            let made = worlds |> Array.findIndex (fun world -> world.Characters.ContainsKey id)
            let opening = worlds[0].Arc |> Option.exists (fun arc -> arc.Cast |> List.exists isThem)
            let plan = worlds |> Array.exists (fun world -> world.Arc |> Option.exists (fun arc -> arc.Cast |> List.exists isThem))
            if tag.StartsWith "k" then printfn $"{tag}\tmade p{made}\tof the plan {plan}\tat the start {opening}"
            else
                let holds index =
                    let read = List.truncate (index + 1) one.Pages
                    StoryArc.atParty worlds[index]
                    |> List.choose (fun beat ->
                        match StoryArc.awaited worlds[index] read beat with
                        | some when List.exists isThem some -> Some(beat.Key, some.Length = 1)
                        | _ -> None)
                let held = [ for index in 0 .. worlds.Length - 1 do for key, alone in holds index do key, index, alone ]
                for key, some in held |> List.groupBy (fun (key, _, _) -> key) do
                    let last = some |> List.map (fun (_, index, _) -> index) |> List.max
                    let given = one.Pages |> List.tryFind (fun page -> page.Events |> List.exists (function BeatGiven(other, _) -> other = key | _ -> false)) |> Option.map _.Number
                    let pages = some |> List.map (fun (_, index, _) -> string index) |> String.concat ","
                    let alone = some |> List.filter (fun (_, _, alone) -> alone) |> List.length
                    printfn $"{tag}\t{run} {story} {idText} seen p{number} of {worlds.Length - 1}\tevent {key}: held pages {pages}; the only person on {alone}; came {given}"
    | _ -> ()
