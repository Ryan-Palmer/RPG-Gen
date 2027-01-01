// A saved page through the rules of a job's end, with its saved answer (docs/design/same-goal.md): which jobs end on it, before and after. No model.
//   dotnet fsi spikes/same-thing/page30.fsx <story folder> <page number>
#load "../story-bugs/saved.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Engine

let folder, number = DirectoryInfo fsi.CommandLineArgs[1], int fsi.CommandLineArgs[2]

match Store.load (Store.StoriesRoot folder.Parent.FullName) folder.Name with
| Error error -> printfn "%A" error
| Ok story ->
    let earlier, page = List.truncate number story.Pages, story.Pages[number]
    let world = Evolve.ofPages earlier
    let scene = (List.last earlier).Beat

    for name, world in [ "as it was", world; "with copies", JobEnd.withCopies earlier world ] do
        let handing = JobEnd.handing world scene page.Input |> List.map _.Quest
        let ops, proven = JobEnd.finish world Set.empty scene page.Input page.Beat page.Requested
        printfn "%s: handing %A, proven %A, ends %A" name handing (List.ofSeq proven) (ops |> List.filter _.IsCompleteQuest)
    printfn "saved ops: %A" page.Requested
