// #478, no model: every saved blow outside a fight that was refused as "is not hostile", and whether a name that differs only by one or many
// would let it through: written as the name writes it ("the Watcher"), or in any case ("the dockworker"). Each different line once.
// Usage, after a build: dotnet fsi plural.fsx <runs folder> <copy of stories>. Prints no play story's text.
#load "../refs.fsx"

open System
open System.IO
open System.Text.RegularExpressions
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let args = fsi.CommandLineArgs

let stories =
    [ for run in Directory.GetDirectories args[1] |> Array.sort do
          let path = Path.Combine(run, "pages.jsonl")

          if File.Exists path then
              match Images.readSet path with
              | Error _ -> ()
              | Ok stories ->
                  for story, seed, pages in stories do
                      string (Path.GetFileName run), $"{story}/{seed}", pages
      for story in Directory.GetDirectories args[2] do
          match Store.load (Store.StoriesRoot args[2]) (string (Path.GetFileName story)) with
          | Ok loaded -> "PLAY", "", loaded.Pages
          | Error _ -> () ]

/// One, many, and back: "Watchers" gives "Watcher". A double s is no plural.
let numbers (word: string) =
    [ word; word + "s"; word + "es"
      if word.Length > 3 && word.EndsWith 's' && not (word.EndsWith "ss") then word[.. word.Length - 2] ]

let inWords options (input: string) (word: string) = Regex.IsMatch(input, Cues.boundedPattern "A-Za-z0-9" word, options)
let whole (name: string) = Regex.Replace(name, @"^(the|an?)\s+", "", RegexOptions.IgnoreCase)

let refused =
    [ for run, story, pages in stories do
          let pages = List.toArray pages

          for index in 1 .. pages.Length - 1 do
              let page = pages[index]
              let hits = page.Rolls |> List.choose (function Refused(who, reason) when reason.Contains "is not hostile)" -> Some(who, reason) | _ -> None)

              if not hits.IsEmpty then
                  let world = Evolve.ofPages (Array.toList pages[.. index - 1])

                  for act in page.Actions do
                      match act.Kind with
                      | Attack(target, _) when List.contains act.Actor world.Party && hits |> List.exists (fun (who, _) -> who = act.Actor) ->
                          match world.Characters.TryFind target with
                          | Some who -> run, story, page.Number, who, act, page.Input
                          | None -> ()
                      | _ -> () ]

printfn "%d stories, %d refused blows" stories.Length refused.Length

for (name, _, input), group in refused |> List.groupBy (fun (_, _, _, who, act, input) -> who.Name, act.Actor, input) do
    let run, story, number, who, _, _ = group.Head
    let given = inWords RegexOptions.IgnoreCase input (whole name) || Cues.namingWords name |> List.exists (inWords RegexOptions.None input)
    let written = Cues.namingWords name |> List.collect numbers |> List.exists (inWords RegexOptions.None input)
    let anyCase = numbers (whole name) |> List.exists (inWords RegexOptions.IgnoreCase input)
    let line = if run = "PLAY" then "(a play story)" else input
    printfn "%s | %d times | today %b, as written %b, any case %b | %s [%s; %A] | %s %s p%d" line group.Length given written anyCase name who.Concept who.Attitude run story number
