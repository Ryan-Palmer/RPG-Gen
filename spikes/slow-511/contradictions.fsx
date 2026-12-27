// #511: what the writers were shown of a thing before the page that contradicts it. No model.
//   dotnet fsi spikes/slow-511/contradictions.fsx <runs folder> "<run>|<scenario>|<seed>|<page it came from>|<page that contradicts>|<words to look for, comma>" ...
#load "../refs.fsx"

open System
open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Engine.Prompts
open RPGGen.Eval

let has (words: string list) (text: string) =
    words |> List.exists (fun word -> text.Contains(word, StringComparison.OrdinalIgnoreCase))

for case in fsi.CommandLineArgs[2..] do
    match case.Split '|' with
    | [| run; scenario; seed; origin; wrong; words |] ->
        let words = words.Split ',' |> Array.toList

        let story =
            StoryJudge.readStories (Path.Combine(fsi.CommandLineArgs[1], run))
            |> Result.defaultWith failwith
            |> List.find (fun story -> story.Scenario = scenario && story.Seed = int seed)

        let pagesBefore number = story.Pages |> List.filter (fun page -> page.Number < number)
        let worldBefore number = pagesBefore number |> List.fold (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty
        printfn $"\n===== {case}"

        for number in [ int origin; int wrong ] |> List.distinct do
            let page = story.Pages |> List.find (fun page -> page.Number = number)
            printfn $"p{number} BEAT: {page.Beat}"
            for event in Evolve.pageEvents page do
                let text = $"%A{event}".ReplaceLineEndings " "
                if has words text then printfn $"p{number} EVENT: {text}"

        let number = int wrong
        let earlier = pagesBefore number
        let world = worldBefore number
        let show name (state: string) =
            for line in state.Split '\n' |> Array.distinct do
                if has words line then printfn $"{name}: {line.Trim()}"
        show "RESOLVER SEES" (Slice.resolversState false world earlier)
        show "NARRATOR SEES" (Slice.narratorsState false (PlayersView.seenOn earlier [] "" world) earlier)
    | _ -> failwith $"not a case: {case}"
