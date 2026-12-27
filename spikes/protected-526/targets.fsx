// #526: every blow by a party member in saved stories: whom the plan aimed at, whom the game struck at, and who else was there.
// Each different page once. No model. Usage, after a build: dotnet fsi spikes/protected-526/targets.fsx <runs folder> <copy of stories or -> <out.jsonl>
// The output holds players' words: keep it in the ignored .run folder.
#load "../refs.fsx"

open System
open System.IO
open System.Text.Json
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let args = fsi.CommandLineArgs
let folder, copies, out = args[1], args[2], args[3]

let runStories =
    [ for run in Directory.GetDirectories folder |> Array.sort do
          let path = Path.Combine(run, "pages.jsonl")

          if File.Exists path then
              match Images.readSet path with
              | Error _ -> eprintfn "unreadable %s" (Path.GetFileName run)
              | Ok stories ->
                  for story, seed, pages in stories do
                      string (Path.GetFileName run), $"{story}/{seed}", pages ]

let played =
    if copies = "-" then []
    else
        [ for story in Directory.GetDirectories copies |> Array.sort do
              match Store.load (Store.StoriesRoot copies) (string (Path.GetFileName story)) with
              | Error _ -> eprintfn "unreadable story"
              | Ok loaded -> "PLAY", string (Path.GetFileName story), loaded.Pages ]

let actsOf (page: Page) = page.Interpreted |> Option.map _.Answer |> Option.defaultValue []

let rows =
    [ for run, story, pages in runStories @ played do
          let pages = List.toArray pages

          for index in 1 .. pages.Length - 1 do
              let page = pages[index]

              if actsOf page |> List.exists _.Kind.IsAttack || page.Actions |> List.exists _.Kind.IsAttack then
                  (pages[index - 1].Narration, page.Input, page.Narration, JsonSerializer.Serialize(page.Rolls |> List.map string)), (run, story, pages, index) ]
    |> List.distinctBy fst
    |> List.map snd

let lines =
    [ for run, story, pages, index in rows do
          let page = pages[index]
          let world = Evolve.ofPages (pages[.. index - 1] |> Array.toList)

          let person (id: CharacterId) =
              match world.Characters.TryFind id with
              | Some who -> $"{who.Name} [{who.Concept}; {who.Attitude}]"
              | None -> $"{Id.character id} [not in the world]"

          let blow (act: PlannedAction) = match act.Kind with Attack(target, _) -> Some target | _ -> None
          let isParty id = List.contains id world.Party
          let isFight = world.Combat.IsSome

          // Outside a fight the plan is saved as it was made. In a fight only the orders played are.
          let planned = if isFight then page.Actions else actsOf page

          for act in planned |> List.filter (fun act -> isParty act.Actor && act.Kind.IsAttack) do
              let ends =
                  page.Actions
                  |> List.filter (fun last -> last.Actor = act.Actor && (last.Intent = act.Intent || last.Intent.StartsWith(act.Intent.TrimEnd().TrimEnd('.'))))

              let last = List.tryHead ends
              let struck = last |> Option.bind blow
              let target = (blow act).Value
              let actor = world.Characters[act.Actor]

              let refused =
                  page.Rolls |> List.tryPick (function Refused(who, reason) when who = act.Actor -> Some reason | _ -> None)

              let others = AttackChoice.offeredTargets world actor |> List.filter (fun who -> not (isParty who.Id))

              dict
                  [ "run", box run
                    "story", box story
                    "page", box page.Number
                    "fight", box isFight
                    "hero", box actor.Name
                    "input", box page.Input
                    "intent", box act.Intent
                    "last", box (last |> Option.map _.Intent |> Option.defaultValue "")
                    "planned", box (person target)
                    "plannedId", box (Id.character target)
                    "struck", box (struck |> Option.map person |> Option.defaultValue "")
                    "struckId", box (struck |> Option.map Id.character |> Option.defaultValue "")
                    "became", box (last |> Option.map (fun last -> (string last.Kind).ReplaceLineEndings " ") |> Option.defaultValue "gone")
                    "refused", box (Option.defaultValue "" refused)
                    "here", box (others |> List.map (fun who -> person who.Id) |> String.concat ", ")
                    "count", box others.Length
                    "hurt", box (page.Events |> List.exists (function Damaged(who, _, _, _, _) -> struck = Some who | _ -> false))
                    "dead", box (page.Events |> List.exists (function LifeChanged(who, Dead) -> struck = Some who | _ -> false))
                    "began", box (page.Events |> List.exists _.IsFightBegan)
                    "before", box pages[index - 1].Narration
                    "after", box page.Narration ]
              |> JsonSerializer.Serialize ]

File.WriteAllLines(out, lines)
printfn "%d stories, %d different pages with a blow, %d blows by the party" (runStories.Length + played.Length) rows.Length lines.Length
