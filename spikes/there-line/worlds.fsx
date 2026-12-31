// Places of saved eval stories where one thing of the story's plan lies that no page has shown. One per place and thing. No model.
//   dotnet fsi spikes/there-line/worlds.fsx <evals/runs> <first run>
#load "../story-bugs/saved.fsx"

open RPGGen.Core
open Saved

let args = fsi.CommandLineArgs

let firsts =
    stories args[1]
    |> Seq.filter (fun (run, _) -> run >= args[2] && not (run.Contains "sheet-2"))
    |> Seq.collect (fun story -> try turns story with _ -> [])
    |> Seq.choose (fun turn ->
        let world = turn.Before
        // As if one of the party had won a feat of strength.
        let won = [ Checked(world.Party.Head, SkillCheck Athletics, 10, { Faces = [ 15 ]; Kept = 15; Modifier = 0; Total = 15; Advantage = Normal }, true) ]
        ThereToFind.here turn.Earlier world won |> Option.map (fun item -> item, turn))
    |> Seq.distinctBy (fun (item, turn) -> item.Name, turn.Before.Locations[turn.Before.PartyLocation].Name)
    |> List.ofSeq

printfn "%d" firsts.Length

for item, turn in firsts do
    let world = turn.Before
    let place = world.Locations[world.PartyLocation]
    printfn "== %s | %s | p%d | %s @ %s" turn.Run turn.Story turn.Page.Number item.Name place.Name
    printfn "   PLACE %s" place.Description
    printfn "   PARTY %s" (world.Party |> List.map (fun (CharacterId who) -> who) |> String.concat ", ")
    printfn "   LAST %s" ((List.last turn.Earlier).Beat |> fun beat -> beat.Substring(0, min 330 beat.Length))
