/// The last act's turning point as the plans wrote it, reached or not, with the story's question (docs/design/deed-turns.md).
/// One of each; the words go to a file outside the repo. No model.
/// dotnet fsi spikes/deed-turns/last-plans.fsx <first day> <words file> <folder> ...
#load "../refs.fsx"

open System.IO
open System.Text.RegularExpressions
open RPGGen.Core
open RPGGen.Engine

let args = fsi.CommandLineArgs |> Array.skip 1

let day (path: string) =
    let found = Regex.Match(path.Replace('\\', '/'), @"/(2026\d{4})-\d{6}")
    if found.Success then found.Groups[1].Value else "?"

let read (folder: DirectoryInfo) : Page list list =
    try
        match Store.load (Store.StoriesRoot folder.Parent.FullName) folder.Name with
        | Ok story -> [ story.Pages ]
        | Error _ ->
            RPGGen.Eval.StoryJudge.readStories folder.FullName |> Result.defaultValue [] |> List.map (fun story -> List.ofSeq story.Pages)
    with _ -> []

let plans =
    [ for root in args[2..] do
          for file in Directory.EnumerateFiles(root, "pages.jsonl", SearchOption.AllDirectories) do
              let on = day file
              if on <> "?" && on >= args[0] then
                  for pages in read (DirectoryInfo(Path.GetDirectoryName file)) |> List.filter (List.isEmpty >> not) do
                      match (Pacing.worldsOf pages |> List.last).Arc with
                      | Some arc when arc.Truth.IsNone ->
                          for beat in arc.Beats |> List.filter (fun beat -> beat.Turn && beat.Act = arc.Acts.Length) do
                              yield on, arc.Ending, beat.What
                      | _ -> () ]
    |> List.distinctBy (fun (_, _, what) -> what)
    |> List.sortByDescending (fun (on, _, _) -> on)

printfn "last turning points written by a plan, one of each: %d" plans.Length

File.WriteAllLines(args[1], plans |> List.mapi (fun index (on, ending, what) -> $"{index + 1}. [{on}] Q: {ending}\n   {what}"))
