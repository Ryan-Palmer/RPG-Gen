// Searches at a place where a thing of the story's plan lies that no page has shown the players: won or lost, and what the page made of it. No model.
//   dotnet fsi spikes/there-to-find/count.fsx <runs> <first run> <file with paths of hand stories' pages.jsonl> <report>
#load "../story-bugs/saved.fsx"

open System.IO
open System.Text.RegularExpressions
open RPGGen.Core
open RPGGen.Engine
open Saved

let args = fsi.CommandLineArgs
let runs, first, hand, report = args[1], args[2], args[3], args[4]

let worlds run (pages: Page list) =
    let states = pages |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty

    [ for index, page in List.indexed pages do
          if index > 0 then
              { Run = "hand"
                Story = run
                Page = page
                Earlier = List.take index pages
                Before = states[index]
                After = states[index + 1] } ]

let byHand =
    File.ReadAllLines hand
    |> Seq.collect (fun path ->
        let folder = DirectoryInfo(Path.GetDirectoryName path)

        match (try Store.load (Store.StoriesRoot folder.Parent.FullName) folder.Name with error -> Error error.Message) with
        | Ok story -> (try worlds folder.Name story.Pages with _ -> [])
        | Error _ -> [])

let pages =
    Seq.append
        byHand
        (stories runs
         |> Seq.filter (fun (run, _) -> run >= first && not (run.Contains "sheet-2"))
         |> Seq.collect (fun story -> try turns story with _ -> []))
    |> Seq.distinctBy (fun turn -> turn.Page.Input, turn.Page.Beat, turn.Page.Requested)
    |> List.ofSeq

let isLook = function
    | SkillCheck(Perception | Investigation | Survival) -> true
    | _ -> false

let denial =
    Regex(@"\b(?:nothing|no (?:treasure|sign|trace|hidden|secret)|empty|find only|found only|yields? only|yielded only|fail(?:s|ed)? to (?:find|uncover))\b", RegexOptions.IgnoreCase)

let rows =
    [ for turn in pages do
          let world, page = turn.Before, turn.Page

          let jobThings = world.Hooks |> List.choose _.Place |> List.collect (fun place -> Option.toList place.Thing @ Option.toList place.Carried)

          let things =
              World.plannedThings world
              |> List.filter (fun item -> item.Holder = InLocation world.PartyLocation && not (item.Tags.Contains "destroyed"))

          if not things.IsEmpty && world.Combat.IsNone then
              let seen = PlayersView.seen turn.Earlier "" world
              let looks = page.Rolls |> List.choose (function
                  | Checked(who, check, _, _, ok) when List.contains who world.Party -> Some(isLook check, ok)
                  | _ -> None)

              for item in things do
                  let kind = if List.contains item.Id jobThings then "job" else "plan"
                  let known = if PlayersView.showsItem seen item.Id then "seen" else "unseen"

                  let roll =
                      if looks |> List.contains (true, true) then "look WON"
                      elif looks |> List.exists fst && looks |> List.exists snd then "look lost, other won"
                      elif looks |> List.exists fst then "look lost"
                      elif looks |> List.exists snd then "no look, other won"
                      elif looks.IsEmpty then "no roll"
                      else "no look, all lost"

                  /// A search by hand (Investigation) won, or one lost beside a feat of strength that was won.
                  let search =
                      let rolls = page.Rolls |> List.choose (function
                          | Checked(who, check, _, _, ok) when List.contains who world.Party -> Some(check, ok)
                          | _ -> None)
                      if rolls |> List.contains (SkillCheck Investigation, true) then "SEARCH WON"
                      elif rolls |> List.contains (SkillCheck Investigation, false)
                           && rolls |> List.exists (fun (check, ok) -> ok && (check = SkillCheck Athletics || check = AbilityCheck Strength)) then "SEARCH LOST, STRENGTH WON"
                      elif rolls |> List.contains (SkillCheck Investigation, false) then "SEARCH LOST"
                      else "no search"
                  let roll = $"{roll} / {search}"

                  let told = $"{page.Beat} {page.Narration}"
                  let moved = turn.After.Items.TryFind item.Id |> Option.exists (fun now -> now.Holder <> item.Holder)

                  let made =
                      if moved then "moved"
                      elif Set.isSubset (Objects.words (Cues.ownName item)) (Objects.words told) then "told of"
                      elif Cues.namesThing told item then "a word of it"
                      elif denial.IsMatch told then "denied"
                      else "silent"

                  kind, known, roll, made, item, turn ]

/// Where the rule finds the thing (Core/ThereToFind.fs), and whether the page told of it.
let finds =
    [ for turn in pages do
          if turn.Page.Round.IsNone && turn.After.PartyLocation = turn.Before.PartyLocation then
              match ThereToFind.found turn.Earlier turn.Before turn.Page.Rolls turn.Page.Input with
              | Some item -> item, ThereToFind.isTold item $"{turn.Page.Beat} {turn.Page.Narration}", turn
              | None -> () ]

let lines =
    [ for item, isTold, turn in finds do
          $"FOUND told {isTold} | {turn.Run} {turn.Story} p{turn.Page.Number} | {ThereToFind.told item}"
          $"  SAID {turn.Page.Input}"
          $"  BEAT {turn.Page.Beat}"
          for arc in Option.toList turn.Before.Arc do
              for entry in arc.Cast do
                  if entry.Bound |> Option.exists (fun (entity, _) -> entity = Item item.Id) then
                      let act = StoryArc.current arc |> Option.map _.Number
                      $"  CAST {entry.Name}: {entry.Role} (now in act {act})"
                      for beat in arc.Beats do
                          if List.contains entry.Key beat.Needs then
                              $"  NEEDED act {beat.Act} turn {beat.Turn} opened {beat.Opened} reached {beat.Reached} lost {beat.Lost}: {beat.What}"
                          if beat.Routes |> List.exists (fun route -> route.Via = Some entry.Key) then
                              $"  VIA act {beat.Act} opened {beat.Opened} reached {beat.Reached}: {beat.Lead}"
      $"pages {pages.Length}"
      for key, group in rows |> List.countBy (fun (kind, known, roll, made, _, _) -> kind, known, roll, made) |> List.sort do
          $"{group,5}  {key}"
      for kind, known, roll, made, item, turn in rows do
          if known = "unseen" && roll.StartsWith "look" then
              $"== {kind} {known} | {roll} | {made} | {turn.Run} {turn.Story} p{turn.Page.Number} | {item.Name}"
              $"   SAID {turn.Page.Input}"
              $"   ACTS {turn.Page.Actions |> List.map _.Intent}"
              $"   BEAT {turn.Page.Beat}" ]

File.WriteAllLines(report, lines)
lines |> List.filter (fun line -> not (line.StartsWith "==" || line.StartsWith "   ")) |> List.iter (printfn "%s")
