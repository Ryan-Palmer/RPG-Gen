// The quiet scenes of the first mechanics sheet and of the exploit fixtures: who is there, with which spells. No model.
#load "../refs.fsx"
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/RPGGen.Eval.dll"
open RPGGen.Core
open RPGGen.Eval
for name in fsi.CommandLineArgs[1..] do
    try
        let fixture = MechanicsScenes.scene name
        let world = Evolve.ofPages [ fixture.Page ]
        printfn "%s fight=%b" name world.Combat.IsSome
        for c in world.Characters.Values do
            if c.Location = world.PartyLocation then printfn "   %s %s %A" c.Name (string c.Attitude) (c.Spells |> Option.map List.ofSeq)
        printfn "   %s" fixture.Page.Narration
    with e -> printfn "%s: %s" name e.Message
