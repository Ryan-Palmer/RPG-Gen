/// Two checks for docs/design/deed-turns.md, no model. (1) Does a moment ever stand on another page than its act's end?
/// (2) When a last act's moment is in reach (all but one of its smaller events over), who of the story's danger is with the party?
/// dotnet fsi spikes/deed-turns/danger-place.fsx <folder> ...
#load "../refs.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Engine

let read (folder: DirectoryInfo) : (string * Page list) list =
    try
        match Store.load (Store.StoriesRoot folder.Parent.FullName) folder.Name with
        | Ok story -> [ (folder.Name, story.Pages) ]
        | Error _ ->
            RPGGen.Eval.StoryJudge.readStories folder.FullName
            |> Result.defaultValue []
            |> List.map (fun story -> folder.Name, List.ofSeq story.Pages)
    with _ -> []

let mutable stories, moments, apart = 0, 0, 0

for root in fsi.CommandLineArgs |> Array.skip 1 do
    for file in Directory.EnumerateFiles(root, "pages.jsonl", SearchOption.AllDirectories) do
        for name, pages in read (DirectoryInfo(Path.GetDirectoryName file)) |> List.filter (snd >> List.isEmpty >> not) do
            let worlds = Pacing.worldsOf pages |> Array.ofList
            stories <- stories + 1

            match worlds[worlds.Length - 1].Arc with
            | None -> ()
            | Some arc ->
                for beat in arc.Beats |> List.filter (fun beat -> beat.Turn && beat.Reached.IsSome) do
                    moments <- moments + 1
                    let ended = StoryArc.tryAct beat.Act arc |> Option.bind _.Ended
                    if ended <> beat.Reached then
                        apart <- apart + 1
                        printfn "apart: %s act %d told %A ended %A" name beat.Act beat.Reached ended

                let last = arc.Acts.Length

                for index in 1 .. worlds.Length - 1 do
                    let world = worlds[index - 1]

                    match world.Arc with
                    | Some now when StoryArc.current now |> Option.exists (fun act -> act.Number = last) ->
                        let beats = now.Beats |> List.filter (fun beat -> beat.Act = last)
                        let smaller = beats |> List.filter (_.Turn >> not)
                        let over = smaller |> List.filter (StoryArc.waiting >> not)

                        match beats |> List.tryFind (fun beat -> beat.Turn && StoryArc.waiting beat) with
                        | Some turn when not smaller.IsEmpty && over.Length >= smaller.Length - 1 ->
                            let here keys =
                                now.Cast
                                |> List.filter (fun entry -> List.contains entry.Key keys && entry.Kind <> CastPlace && StoryArc.present world entry)
                                |> List.map (fun entry -> entry.Key)

                            let owner act = (StoryArc.tryAct act now) |> Option.bind _.Front.Owner |> Option.toList
                            printfn "in reach: %s p%d: this act's owner %A, any act's owner %A, needed by the moment %A" name pages[index].Number (here (owner last)) (here (now.Acts |> List.collect (fun act -> owner act.Number))) (here turn.Needs)
                        | _ -> ()
                    | _ -> ()

printfn "stories %d, moments told %d, act's end on another page %d" stories moments apart
