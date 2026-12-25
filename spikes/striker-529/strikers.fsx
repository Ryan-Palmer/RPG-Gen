// #529, no model: every different page outside a fight since a day, with who is there, what they are to the party when it ends, the hurts,
// the checks lost and won against them, and whether a blow was refused as "not hostile". For pages.cjs.
// Usage, after a build: dotnet fsi strikers.fsx <runs folder> <copy of stories> <yyyyMMdd> <out.jsonl>. The output stays in the ignored .run folder.
#load "../refs.fsx"

open System
open System.IO
open System.Text.Json
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let args = fsi.CommandLineArgs

let stories =
    [ for run in Directory.GetDirectories args[1] |> Array.sort do
          let name = string (Path.GetFileName run)
          let path = Path.Combine(run, "pages.jsonl")

          if String.CompareOrdinal(name, args[3]) >= 0 && File.Exists path then
              match Images.readSet path with
              | Error _ -> ()
              | Ok stories ->
                  for story, seed, pages in stories do
                      name, $"{story}/{seed}", pages
      for story in Directory.GetDirectories args[2] do
          match Store.load (Store.StoriesRoot args[2]) (string (Path.GetFileName story)) with
          | Ok loaded -> "PLAY", "", loaded.Pages
          | Error _ -> () ]

let rows =
    [ for run, story, pages in stories do
          let pages = List.toArray pages

          for index in 1 .. pages.Length - 1 do
              // A page of a fight, or one that ends in one, makes its strikers hostile.
              if pages[index].Round.IsNone && not (pages[index].Events |> List.exists _.IsFightBegan) then
                  (pages[index - 1].Narration, pages[index].Input, pages[index].Narration), (run, story, pages, index) ]
    |> List.distinctBy fst
    |> List.map snd

let lines =
    [ for run, story, pages, index in rows do
          let page = pages[index]
          let after = Evolve.ofPages (Array.toList pages[..index])

          let near =
              after.Characters.Values
              |> Seq.filter (fun who -> not (List.contains who.Id after.Party) && who.Life <> Dead && who.Location = after.PartyLocation && not (who.Tags.Contains "hidden"))
              |> Seq.toList

          if not near.IsEmpty && after.Combat.IsNone then
              let against won =
                  page.Actions
                  |> List.choose (fun act ->
                      let foe = match act.Kind with Check(_, _, _, _, Some(ObstacleId foe)) -> Some foe | Contest(_, foe, _) -> Some(Id.character foe) | _ -> None
                      let rolled =
                          page.Rolls
                          |> List.exists (function
                              | Checked(who, _, _, _, success) -> who = act.Actor && success = won
                              | Contested(who, _, _, _, success) -> who = act.Actor && success = won
                              | _ -> false)
                      if rolled then foe else None)

              dict
                  [ "run", box run
                    "story", box story
                    "page", box page.Number
                    "heroes", box (after.Party |> List.map (fun id -> after.Characters[id].Name))
                    "near", box (near |> List.map (fun who -> dict [ "id", Id.character who.Id; "name", who.Name; "concept", who.Concept; "attitude", string who.Attitude ]))
                    "hurts", box (page.Events |> List.choose (function Damaged(who, _, _, reason, _) when List.contains who after.Party -> Some reason | _ -> None))
                    "lost", box (against false)
                    "won", box (against true)
                    "refused", box (page.Rolls |> List.exists (function Refused(_, reason) -> reason.Contains "is not hostile)" | _ -> false))
                    "input", box page.Input
                    "text", box page.Narration ]
              |> JsonSerializer.Serialize ]

File.WriteAllLines(args[4], lines)
printfn "%d stories, %d different pages outside a fight, %d with somebody there" stories.Length rows.Length lines.Length
