/// #493: pages of saved stories with the people that the log has beside the party. No model.
/// dotnet fsi spikes/people-493/show.fsx <chars> <run glob> <scenario>:<seed>:<page>[-<page>] ...
#r "../../.run/people/bin/RPGGen.Core.dll"
#r "../../.run/people/bin/RPGGen.Engine.dll"
#r "../../.run/people/bin/RPGGen.Eval.dll"

open System.IO
open RPGGen.Core
open RPGGen.Eval

let chars = int fsi.CommandLineArgs[1]

let stories =
    Directory.GetDirectories("I:/Repos/RPGGen/evals/runs", fsi.CommandLineArgs[2])
    |> Seq.collect (StoryJudge.readStories >> Result.defaultValue [])
    |> Seq.map (fun story -> (story.Scenario, story.Seed), Array.ofList story.Pages)
    |> Map.ofSeq

let cut (text: string) =
    let text = text.Replace('\n', ' ')
    if text.Length <= chars then text else text.Substring(0, chars) + " [..]"

for arg in Array.skip 3 fsi.CommandLineArgs do
    let parts = arg.Split ':'
    let range = parts[2].Split '-' |> Array.map int
    let pages = stories[parts[0], int parts[1]]

    for number in range[0] .. Array.last range do
        let after = Evolve.ofPages (List.ofArray pages[0..number])
        let page = pages[number]

        let people =
            after.Characters.Values
            |> Seq.filter (fun person -> person.Kind = NonPlayer)
            |> Seq.map (fun person ->
                let at =
                    if person.Location = after.PartyLocation then "HERE" else World.placeName after person.Location

                $"{person.Name} [{at}, {person.Life}, {person.Attitude}]")
            |> String.concat "; "

        let moves =
            page.Requested
            |> List.filter (function
                | MoveCharacter _
                | MoveParty _ -> true
                | _ -> false)

        printfn
            $"--- {arg} p{number} at {World.placeName after after.PartyLocation} round={page.Round.IsSome}\nIN {page.Input}\nLOG {people}\nOPS %A{moves}\nBEAT {cut page.Beat}\nTEXT {cut page.Narration}\n"
