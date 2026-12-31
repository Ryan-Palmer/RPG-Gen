// How often a page writes over a hero's look: the events that stood. No model, no story text printed.
#load "../story-bugs/saved.fsx"
open RPGGen.Core
open Saved
let pages =
    stories fsi.CommandLineArgs[1]
    |> Seq.filter (fun (run, _) -> run >= fsi.CommandLineArgs[2] && not (run.Contains "sheet-2"))
    |> Seq.collect (fun story -> try turns story with _ -> [])
    |> Seq.distinctBy (fun turn -> turn.Page.Input, turn.Page.Beat, turn.Page.Requested)
    |> List.ofSeq
let looks = pages |> List.map (fun turn -> turn.Page.Events |> List.filter (function DescriptionUpdated(EntityRef.Character who, _) -> List.contains who turn.Before.Party | _ -> false) |> List.length) |> List.filter (fun count -> count > 0)
printfn "pages %d; a hero's look written over: %d times on %d pages" pages.Length (List.sum looks) looks.Length
