/// Does a danger of the finished book come back in the next one? The names of the two arcs' front owners and fronts, and the
/// words they share (docs/design/deed-turns.md). Names go to the screen only. No model.
/// dotnet fsi spikes/deed-turns/next-books.fsx <folder> ...
#load "../refs.fsx"

open System
open System.IO
open System.Text.RegularExpressions
open RPGGen.Core
open RPGGen.Engine

let owners (arc: Arc) =
    arc.Acts
    |> List.choose (fun act -> act.Front.Owner |> Option.bind (fun key -> arc.Cast |> List.tryFind (fun entry -> entry.Key = key)))
    |> List.map _.Name
    |> List.distinct

let words (names: string list) =
    names
    |> List.collect (fun name -> Regex.Matches(name.ToLowerInvariant(), "[a-z]{4,}") |> Seq.map _.Value |> List.ofSeq)
    |> List.filter (fun word -> not (List.contains word [ "captain"; "master"; "lord"; "lady"; "elder"; "guild" ]))
    |> set

let load (folder: DirectoryInfo) =
    try Store.load (Store.StoriesRoot folder.Parent.FullName) folder.Name |> Result.toOption with _ -> None

let pairs =
    [ for root in fsi.CommandLineArgs |> Array.skip 1 do
          for file in Directory.EnumerateFiles(root, "story.json", SearchOption.AllDirectories) do
              let folder = DirectoryInfo(Path.GetDirectoryName file)
              match load folder with
              | Some book ->
                  match book.Header.Follows, book.World.Arc with
                  | Some link, Some fresh ->
                      match load (DirectoryInfo(Path.Combine(folder.Parent.FullName, link.Story))) |> Option.bind _.World.Arc with
                      | Some old when not (fresh.Ending.Contains "ake arc" || fresh.Ending.Contains "ake engine") ->
                          yield folder.Name, owners old, owners fresh
                      | _ -> ()
                  | _ -> ()
              | None -> () ]
    |> List.distinctBy (fun (_, old, fresh) -> old, fresh)

printfn "next books with both plans: %d" pairs.Length
for name, old, fresh in pairs do
    printfn "%s\n  old %A\n  new %A\n  shared %A" name old fresh (Set.intersect (words old) (words fresh) |> Set.toList)
