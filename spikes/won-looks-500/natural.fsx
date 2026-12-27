// #500: what second looks do by themselves today. A look within two pages of a page where every look failed, at the same place. No model.
//   dotnet fsi spikes/won-looks-500/natural.fsx
#load "../refs.fsx"

open System
open System.IO
open RPGGen.Core
open RPGGen.Eval

let isLook kind = List.contains kind [ SkillCheck Perception; SkillCheck Investigation; SkillCheck Survival ]

let looks (world: World) (page: Page) =
    page.Rolls
    |> List.choose (function
        | Checked(who, kind, _, _, won) when isLook kind && List.contains who world.Party -> Some won
        | _ -> None)

for folder in Directory.GetDirectories "I:/Repos/RPGGen/evals/runs" |> Array.sort do
    let name = Path.GetFileName folder

    if name.StartsWith "20261225" && name.Contains "rehearsal" && File.Exists(Path.Combine(folder, "pages.jsonl")) then
        for scenario, story, pages in Images.readSet (Path.Combine(folder, "pages.jsonl")) |> Result.defaultValue [] do
            let worlds = Pacing.worldsOf pages
            let look number = if pages[number].Round.IsSome || worlds[number - 1].Combat.IsSome then [] else looks worlds[number - 1] pages[number]
            let allLost number = number >= 1 && not (look number).IsEmpty && List.forall not (look number)

            for number in 1 .. pages.Length - 1 do
                let place = worlds[number - 1].PartyLocation
                let isAfter = [ number - 1; number - 2 ] |> List.exists (fun earlier -> allLost earlier && worlds[earlier - 1].PartyLocation = place)

                if isAfter && not (look number).IsEmpty then
                    let clue = Notebook.cluesOnOffer worlds[number - 1] number |> List.tryHead |> Option.map (fun (_, clue) -> clue.Text)
                    printfn "%s s%d p%d looks %A clue %A" scenario story number (look number) clue

            if scenario = "greyhollow-long" && story = 1 then
                printfn "   greyhollow 1 p18 rolls: %A" pages[18].Rolls
