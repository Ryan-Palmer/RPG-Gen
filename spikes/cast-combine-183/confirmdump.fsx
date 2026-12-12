#r "I:/Repos/RPGGen/.claude/worktrees/vibrant-yalow-ac1417/src/RPGGen.Eval/bin/Debug/net11.0/RPGGen.Core.dll"
#r "I:/Repos/RPGGen/.claude/worktrees/vibrant-yalow-ac1417/src/RPGGen.Eval/bin/Debug/net11.0/RPGGen.Engine.dll"
#r "I:/Repos/RPGGen/.claude/worktrees/vibrant-yalow-ac1417/src/RPGGen.Eval/bin/Debug/net11.0/RPGGen.Eval.dll"
#r "I:/Repos/RPGGen/.claude/worktrees/vibrant-yalow-ac1417/src/RPGGen.Eval/bin/Debug/net11.0/FSharp.SystemTextJson.dll"
#r "I:/Repos/RPGGen/.claude/worktrees/vibrant-yalow-ac1417/src/RPGGen.Eval/bin/Debug/net11.0/FsToolkit.ErrorHandling.dll"
open RPGGen.Core
open RPGGen.Engine
let stories = RPGGen.Eval.Images.readSet "I:/Repos/RPGGen/.claude/worktrees/vibrant-yalow-ac1417/evals/cast/confirm.jsonl" |> Result.defaultWith failwith
let entries =
    [ for (scenario, seed, pages) in stories do
        for page in pages do
          match page.Shot with
          | Some shot when page.Number > 0 ->
              let world = Illustrate.worldAt pages page.Number
              let outside = Illustrate.outsideParty world
              if not outside.IsEmpty then yield scenario, seed, page.Number, shot.Shot, outside
          | _ -> () ]
entries |> List.iteri (fun index (scenario, seed, number, shot, outside) ->
    printfn "#%d\nSHOT: %s" (index + 1) shot
    for c in outside do printfn "  - %s (%s): %s" (Id.character c.Id) c.Name (Illustrate.looks c)
    printfn "")
let keys = entries |> List.mapi (fun index (scenario, seed, number, _, outside) -> sprintf "%d\t%s\t%d\t%d\t%s" (index + 1) scenario seed number (outside |> List.map (fun c -> Id.character c.Id) |> String.concat ","))
System.IO.File.WriteAllLines("C:/Users/Ryan/AppData/Local/Temp/claude/s/328638700746/scratchpad/confirm-keys.tsv", keys)
