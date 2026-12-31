// What the heroes do later with a thing that the narrow words put down and the log kept. No model.
//   dotnet fsi spikes/given-up/later.fsx <pages.jsonl> <from page> <word of the thing>
#load "../refs.fsx"
open System.IO
open RPGGen.Engine
let path, from, word = fsi.CommandLineArgs[1], int fsi.CommandLineArgs[2], fsi.CommandLineArgs[3]
let folder = DirectoryInfo(Path.GetDirectoryName path)
match Store.load (Store.StoriesRoot folder.Parent.FullName) folder.Name with
| Error problem -> printfn "%A" problem
| Ok story ->
    for page in story.Pages do
        if page.Number >= from && page.Input.Contains(word, System.StringComparison.OrdinalIgnoreCase) then
            printfn "p%d %s" page.Number page.Input
