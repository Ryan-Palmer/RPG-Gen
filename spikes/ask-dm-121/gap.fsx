// Run: build src/RPGGen.Eval, then `dotnet fsi spikes/ask-dm-121/gap.fsx`. No model.
#load "../refs.fsx"
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/RPGGen.Server.dll"
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

// The gap (#121): a hidden fact under one key, a told fact that contradicts it under another.
let root = __SOURCE_DIRECTORY__ + "/../.."

match Store.load (AskSet.stories root) "silver-compass" with
| Ok story ->
    let world = { story.World with Facts = story.World.Facts.Add("ferry-owner", "Old Gurner sold the ferry to the smugglers last winter") }
    let aside = Ask.settle world "Who owns the ferry?" "Old Gurner owns it, and has for forty years." [ Ask.Fact("ferry-belongs-to", "Old Gurner, for forty years") ]
    printfn "GAP rejected=%d events=%A" aside.Rejected.Length aside.Events
    let after = aside.Events |> List.fold Evolve.evolve world
    let slice = Slice.stateSlice after story.Pages
    slice.Split('\n') |> Array.filter (fun line -> line.Contains "ferry-") |> Array.iter (printfn "NEXT PAGE: %s")
| Error error -> printfn "%s" error
