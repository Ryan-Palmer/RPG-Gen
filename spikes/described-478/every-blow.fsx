// #478, no model: every saved attack by the party, as planned and as played, in a fight or not, and the ones that a name for one or many can change.
// `AttackChoice.settle` reads the player's line for a name only when the attack question answers with the plan's own target, and that target is
// neither hostile nor named by the act. So each attack is settled here with that answer; a change is new when today's name rule (#477) gives none.
// Usage, after a build: dotnet fsi every-blow.fsx <runs folder> <copy of stories>. Prints no play story's text.
#load "../refs.fsx"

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

/// The name rule before #478.
let gaveName (input: string) (name: string) =
    let inWords options (words: string) = Regex.IsMatch(input, Cues.boundedPattern "A-Za-z0-9" words, options)

    inWords RegexOptions.IgnoreCase (Regex.Replace(name, @"^(the|an?)\s+", "", RegexOptions.IgnoreCase))
    || Cues.namingWords name |> List.exists (inWords RegexOptions.None)

let blows =
    [ for run, story, pages in stories do
          let pages = List.toArray pages

          for index in 1 .. pages.Length - 1 do
              let page = pages[index]
              let planned = page.Interpreted |> Option.map _.Answer |> Option.defaultValue []
              let attacks = planned @ page.Actions |> List.filter _.Kind.IsAttack |> List.distinct

              if not attacks.IsEmpty then
                  let world = Evolve.ofPages (Array.toList pages[.. index - 1])

                  for act in attacks do
                      match act.Kind with
                      | Attack(target, _) when List.contains act.Actor world.Party ->
                          match world.Characters.TryFind target with
                          | Some who ->
                              let settled = AttackChoice.settle world page.Input act (Id.character target) AttackChoice.Unarmed
                              run, story, page, who, act, settled.Intent <> act.Intent
                          | None -> ()
                      | _ -> () ]

let named = blows |> List.filter (fun (_, _, _, _, _, changed) -> changed)
let fresh = named |> List.filter (fun (_, _, page, who, _, _) -> not (gaveName page.Input who.Name))
printfn "%d stories, %d attacks; named by the player's line alone %d, of them new with #478 %d" stories.Length blows.Length named.Length fresh.Length

for run, story, page, who, act, _ in fresh do
    let refused = page.Rolls |> List.exists (function Refused(_, reason) -> reason.Contains "is not hostile)" | _ -> false)
    printfn "%s %s p%d | refused then %b | %s | %s" run story page.Number refused who.Name (if run = "PLAY" then "(a play story)" else page.Input)
