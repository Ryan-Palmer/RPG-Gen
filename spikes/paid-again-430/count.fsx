// #430, no model: the saved pages on which the heroes get plain coin while somebody who has just paid them is there.
// Usage, after a build of Eval, from this folder: dotnet fsi count.fsx > ../../.run/paid-again.tsv
#load "../story-bugs/saved.fsx"

open System.IO
open System.Collections.Generic
open RPGGen.Core
open RPGGen.Eval

let seen = HashSet<string>()
let clean (text: string) = text.Replace("\t", " ").Replace("\r", " ").Replace("\n", " ")

let stories =
    seq {
        for folder in Directory.GetDirectories "I:/Repos/RPGGen/evals/runs" |> Array.sort do
            if File.Exists(Path.Combine(folder, "pages.jsonl")) then
                match StoryJudge.readStories folder with
                | Ok found ->
                    for story in found do
                        Path.GetFileName folder, story
                | Error _ -> ()
    }

for run, story in stories do
    for turn in Saved.turns (run, story) do
        let page, world = turn.Page, turn.Before
        let isIn who = List.contains who world.Party

        let paid =
            world.Promises
            |> List.choose (fun promise ->
                match world.PaidHere.TryFind promise.Id with
                | Some gold when not promise.Open && gold > 0 ->
                    World.present world
                    |> List.tryFind (fun person -> person.Id = promise.From && person.Life <> Dead)
                    |> Option.map (fun person -> person.Name, gold, promise.For)
                | _ -> None)

        if seen.Add(string page.Number + page.Narration) && not paid.IsEmpty && page.Round.IsNone then
            let moves =
                page.Requested
                |> List.choose (function
                    | ChangeGold(who, gold) when isIn who -> Some gold
                    | _ -> None)

            let gained = moves |> List.sum
            let has (test: Op -> bool) = page.Requested |> List.exists test

            let isOther =
                has (fun op -> op.IsStartQuest || op.IsCompleteQuest || op.IsPromiseReward || op.IsPayPromise || op.IsKeepPromise)

            let gives =
                has (function
                    | TransferItem(item, _) -> Denials.holderOf world Set.empty (Id.item item) |> Option.exists isIn
                    | _ -> false)

            let kind =
                if gained <= 0 then "none"
                elif isOther then "other"
                elif gives then "gives"
                else "GATE"

            let line = [ kind; run; string turn.Story; string page.Number; clean page.Input; clean $"%A{paid}"; string moves; clean page.Beat ]
            printfn "%s" (String.concat "\t" line)

eprintfn $"{seen.Count} pages"
