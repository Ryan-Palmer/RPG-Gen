/// #589: pages of the rehearsal's worst cases as the log has them, and what the build does with their words. No model.
/// dotnet fsi spikes/parted-589/pages.fsx <chars of narration> <scenario>:<seed>:<page>[-<page>] ...
#load "../refs.fsx"

open System
open System.IO
open RPGGen.Core
open RPGGen.Eval

let private chars = int fsi.CommandLineArgs[1]

let private stories =
    Directory.GetDirectories("I:/Repos/RPGGen/evals/runs", "20261229-1*-play-29-*")
    |> Seq.collect (StoryJudge.readStories >> Result.defaultValue [])
    |> Seq.map (fun story -> (story.Scenario, story.Seed), Array.ofList story.Pages)
    |> Map.ofSeq

let private show (scenario: string) (seed: int) (number: int) =
    let pages = stories[scenario, seed]
    let history = List.ofArray pages[0 .. number - 1]
    let before = Evolve.ofPages history
    let page = pages[number]
    let after = Evolve.ofPages (history @ [ page ])

    let move (op: Op) =
        match op with
        | MoveParty toward -> Some $"MoveParty {Id.location toward}"
        | MoveCharacter(who, toward) -> Some $"MoveCharacter {Id.character who} {toward}"
        | CreateLocation spec -> Some $"CreateLocation {spec.Name} enter={spec.PartyEntersNow}"
        | _ -> None

    let ops = page.Requested |> List.choose move |> String.concat "; "

    let refused =
        page.Rejected
        |> List.choose (fun rejection ->
            move rejection.Op |> Option.map (fun op -> op + ": " + String.concat ", " rejection.Errors))
        |> String.concat " / "

    let going = PartyMove.goingFor history before page.Input |> Option.map (World.placeName before)

    let cut (text: string) =
        let text = text.Replace('\n', ' ')

        if text.Length <= chars then
            text
        else
            text.Substring(0, chars / 3) + " [..] " + text.Substring(text.Length - (chars * 2 / 3))

    let at (world: World) = World.placeName world world.PartyLocation

    printfn $"--- {scenario} {seed} p{number}  log: {at before} -> {at after}  round={page.Round.IsSome}"
    printfn $"IN {page.Input}"
    printfn $"OPS {ops} | refused {refused} | typed going now: {going}"
    printfn $"BEAT {cut page.Beat}"
    printfn $"TEXT {cut page.Narration}"

for arg in Array.skip 2 fsi.CommandLineArgs do
    let parts = arg.Split ':'
    let range = parts[2].Split '-' |> Array.map int

    for number in range[0] .. Array.last range do
        show parts[0] (int parts[1]) number
