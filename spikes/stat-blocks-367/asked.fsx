// #367: the stat-block keys the storyteller wrote when the field was still free text (before #184, 11 Dec), so what it
// wanted before a closed list held it. Usage: dotnet fsi spikes/stat-blocks-367/asked.fsx <runs folder>
// Each (scenario, page, name, key) counts once a run. Prints keys and counts only.
open System.IO
open System.Text.RegularExpressions

let known = set [ "commoner"; "bandit"; "bandit-captain"; "cultist"; "goblin-warrior"; "guard"; "noble"; "priest-acolyte"; "scout"; "skeleton"; "zombie"; "ogre"; "brown-bear"; "giant-rat"; "wolf"; "none"; "null"; "" ]
let create = Regex("\"CreateCharacter\":\\{\"Name\":\"([^\"]*)\".*?\"StatBlock\":\"([^\"]*)\"", RegexOptions.Compiled)

Directory.EnumerateFiles(fsi.CommandLineArgs[1], "pages.jsonl", SearchOption.AllDirectories)
|> Seq.toArray
|> Array.Parallel.collect (fun file ->
    File.ReadLines file
    |> Seq.collect (fun line ->
        create.Matches line |> Seq.map (fun found -> file, found.Groups[1].Value, found.Groups[2].Value.Trim().ToLowerInvariant()))
    |> Seq.distinct
    |> Seq.toArray)
|> Array.filter (fun (_, _, key) -> not (known.Contains key))
|> Array.countBy (fun (_, _, key) -> key)
|> Array.sortByDescending snd
|> Array.iter (fun (key, count) -> printfn $"{count, 5}  {key}")
