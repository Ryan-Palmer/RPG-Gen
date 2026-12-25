// #404: each class's prepared spells by level, one line each, to compare two builds. No model.
//   dotnet fsi --lib:<a build of RPGGen.Eval> spikes/always-prepared-404/growth.fsx
#r "RPGGen.Core.dll"

open RPGGen.Core

for entry in Spells.casting do
    for level in 1..20 do
        let known = Spellcasting.prepared entry.Class level |> Option.defaultValue Set.empty
        printfn "%s %d: %s" entry.Class level (String.concat ", " known)
