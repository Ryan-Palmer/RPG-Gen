// #256 offline: each item of the hostile set (evals/labelled/interpreter-hostile.json) as if the Interpreter wrote a
// targetless Athletics check for it, by the member who starts the line: does the named-target check refuse it? A
// recall item would be a History or Intelligence check in play, which the rule never refuses. No model.
// Usage, after `dotnet build RPGGen.slnx`: dotnet fsi spikes/hostile-absent-256/set-check.fsx
#load "../refs.fsx"

open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let items = Labelled.load (System.IO.Path.Combine(__SOURCE_DIRECTORY__, "../../evals/labelled/interpreter-hostile.json"))

for item in items do
    let world = Fixtures.world item.Fixture
    let view = Interpret.view world (Fixtures.pages item.Fixture)

    let check =
        { Actor =
            world.Party
            |> List.tryFind (fun id -> item.Input.StartsWith(world.Characters[id].Name.Split(' ')[0]))
            |> Option.defaultValue world.Party.Head
          Intent = item.Input
          Kind = Check("", SkillCheck Athletics, Medium, Normal, None) }

    let refused =
        (Targets.refuseAbsent view.Seen.World view.Slice item.Input [ check ] |> List.exactlyOne).Kind.IsImpossible

    let right = refused = (item.Label = "refuse")
    printfn "%s [%s] refused=%b %s" (if right then "ok  " else "MISS") item.Label refused item.Input
