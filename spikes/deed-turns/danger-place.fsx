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

let stories =
    [ for root in fsi.CommandLineArgs |> Array.skip 1 do
          for file in Directory.EnumerateFiles(root, "pages.jsonl", SearchOption.AllDirectories) do
              yield! read (DirectoryInfo(Path.GetDirectoryName file)) |> List.filter (snd >> List.isEmpty >> not) ]
    |> Seq.map (fun (name, pages) -> name, pages, Pacing.worldsOf pages |> Array.ofList)
    |> Seq.map (fun (name, pages, worlds) ->
        match worlds[worlds.Length - 1].Arc with
        | None -> [], []
        | Some arc ->
            let moments =
                arc.Beats
                |> List.filter (fun beat -> beat.Turn && beat.Reached.IsSome)
                |> List.map (fun beat -> (StoryArc.tryAct beat.Act arc |> Option.bind _.Ended) = beat.Reached)

            let last = arc.Acts.Length

            let inReach =
                List.zip (List.tail pages) (worlds |> Array.take (worlds.Length - 1) |> List.ofArray)
                |> List.choose (fun (page, world) ->
                    world.Arc
                    |> Option.filter (fun now -> StoryArc.current now |> Option.exists (fun act -> act.Number = last))
                    |> Option.bind (fun now ->
                        let turns, smaller = now.Beats |> List.filter (fun beat -> beat.Act = last) |> List.partition _.Turn
                        let over = smaller |> List.filter (StoryArc.waiting >> not)

                        turns
                        |> List.tryFind StoryArc.waiting
                        |> Option.filter (fun _ -> not smaller.IsEmpty && over.Length >= smaller.Length - 1)
                        |> Option.map (fun turn ->
                            let here keys =
                                now.Cast
                                |> List.filter (fun entry ->
                                    List.contains entry.Key keys && entry.Kind <> CastPlace && StoryArc.present world entry)
                                |> List.map _.Key

                            let owners acts = acts |> List.choose _.Front.Owner
                            let own = here (owners (now.Acts |> List.filter (fun act -> act.Number = last)))
                            $"{name} p{page.Number}: this act's owner here {own}, any act's owner {here (owners now.Acts)}, needed by the moment {here turn.Needs}")))

            moments, inReach)
    |> List.ofSeq

stories |> List.collect snd |> List.distinct |> List.iter (printfn "in reach: %s")
let moments = stories |> List.collect fst
printfn "stories %d, moments told %d, act's end on another page %d" stories.Length moments.Length (moments |> List.filter not |> List.length)
