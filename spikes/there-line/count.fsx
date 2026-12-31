// Pages where the line would stand, by what was won. Needs `Core/ThereToFind.fs` of commit e797dfb2d. No model.   dotnet fsi count.fsx <evals/runs> <first run>
#load "../story-bugs/saved.fsx"
open RPGGen.Core
open Saved
let args = fsi.CommandLineArgs
let pages =
    stories args[1]
    |> Seq.filter (fun (run, _) -> run >= args[2] && not (run.Contains "sheet-2"))
    |> Seq.collect (fun story -> try turns story with _ -> [])
    |> Seq.distinctBy (fun turn -> turn.Page.Input, turn.Page.Beat, turn.Page.Requested)
    |> List.ofSeq
let wins (turn: Turn) =
    let won checks = turn.Page.Rolls |> List.exists (function Checked(who, check, _, _, true) -> List.contains who turn.Before.Party && List.contains check checks | _ -> false)
    let look = won [ SkillCheck Investigation; SkillCheck Perception ]
    let feat = won [ SkillCheck Athletics; AbilityCheck Strength ]
    (if look && feat then "look and feat won" elif look then "look won" elif feat then "feat alone won" else "survival alone won")
printfn "pages %d" pages.Length
pages |> List.filter (fun turn -> (ThereToFind.here turn.Earlier turn.Before turn.Page.Rolls).IsSome) |> List.countBy wins |> List.iter (printfn "%A")
