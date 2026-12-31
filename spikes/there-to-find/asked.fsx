// Talking rolls that were won: is the person whom the player names there, by the log, and does anybody speak on the page? And what pages, summaries and
// facts deny of a place where an unseen thing of the plan lies. No model.   dotnet fsi asked.fsx <runs> <first run> <hand file> <report>
#load "../story-bugs/saved.fsx"

open System.IO
open System.Text.RegularExpressions
open RPGGen.Core
open RPGGen.Engine
open Saved

let args = fsi.CommandLineArgs

let byHand =
    File.ReadAllLines args[3]
    |> Seq.collect (fun path ->
        let folder = DirectoryInfo(Path.GetDirectoryName path)

        match (try Store.load (Store.StoriesRoot folder.Parent.FullName) folder.Name with error -> Error error.Message) with
        | Ok story ->
            let pages = story.Pages
            let states = pages |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty
            [ for index, page in List.indexed pages do
                  if index > 0 then
                      { Run = "hand"; Story = folder.Name; Page = page; Earlier = List.take index pages; Before = states[index]; After = states[index + 1] } ]
        | Error _ -> [])

let pages =
    Seq.append
        byHand
        (stories args[1]
         |> Seq.filter (fun (run, _) -> run >= args[2] && not (run.Contains "sheet-2"))
         |> Seq.collect (fun story -> try turns story with _ -> []))
    |> Seq.distinctBy (fun turn -> turn.Page.Input, turn.Page.Beat, turn.Page.Requested)
    |> List.ofSeq

let speaks = Regex "[“\"][^”\"]{8,}[”\"]"

let asked =
    [ for turn in pages do
          let world, page = turn.Before, turn.Page

          let won =
              page.Rolls |> List.exists (function
                  | Checked(who, SkillCheck(Persuasion | Insight | Intimidation | Deception), _, _, true) -> List.contains who world.Party
                  | _ -> false)

          if world.Combat.IsNone && page.Round.IsNone && won && page.Input.Contains '?' then
              let named =
                  world.Characters.Values
                  |> Seq.filter (fun person -> not (List.contains person.Id world.Party) && person.Life <> Dead && Cues.namesSomeone person.Name (Id.character person.Id) page.Input)
                  |> List.ofSeq

              let isHere (person: Character) = person.Location = world.PartyLocation || person.Location = turn.After.PartyLocation
              let company = World.present turn.After |> List.exists (fun person -> not (List.contains person.Id world.Party))

              let where =
                  if named |> List.exists isHere then "named, here"
                  elif not named.IsEmpty then "named, ELSEWHERE"
                  elif company then "nobody named, somebody here"
                  else "nobody named, NOBODY here"

              // The heroes' own words are the player's: somebody else speaks when a quotation is not in the input.
              let answers =
                  speaks.Matches page.Narration |> Seq.exists (fun quote ->
                      let words = quote.Value.Trim('“', '”', '"')
                      not (page.Input.Contains(words.Substring(0, min 12 words.Length))))

              where, answers, turn ]

let hides = Regex(@"\b(?:no (?:\w+ )?(?:treasure|relic|secret|stone|object|chest)\b[^.]*\b(?:here|lay|lies|buried|hidden)|nothing (?:\w+ )?(?:here|hidden|buried|lay|lies|beneath|under|of (?:value|note|interest))|there (?:was|is) nothing|(?:remained|is|was) (?:stubbornly )?empty)\b", RegexOptions.IgnoreCase)

let denials =
    [ for turn in pages do
          let world, page = turn.Before, turn.Page
          let jobs = world.Hooks |> List.choose _.Place |> List.collect (fun place -> Option.toList place.Thing @ Option.toList place.Carried)
          let things = World.plannedThings world |> List.filter (fun item -> item.Holder = InLocation world.PartyLocation && not (item.Tags.Contains "destroyed") && not (List.contains item.Id jobs))
          let looks = page.Rolls |> List.exists (function
              | Checked(who, SkillCheck(Perception | Investigation), _, _, _) -> List.contains who world.Party
              | _ -> false)

          if looks && world.Combat.IsNone && turn.After.PartyLocation = world.PartyLocation && not things.IsEmpty then
              let seen = PlayersView.seen turn.Earlier "" world
              let facts = page.Events |> List.choose (function
                  | FactSet(_, value) -> Some value
                  | LoreAdded text -> Some text
                  | _ -> None)
              for item in things do
                  if not (PlayersView.showsItem seen item.Id) then
                      for part, text in [ "page", page.Narration; "beat", page.Beat; "summary", page.Summary; yield! facts |> List.map (fun fact -> "fact", fact) ] do
                          for found in hides.Matches text do
                              let start = max 0 (found.Index - 90)
                              part, item.Name, turn, text.Substring(start, min (found.Length + 150) (text.Length - start)).ReplaceLineEndings " " ]

let lines =
    [ for key, count in asked |> List.countBy (fun (where, answers, _) -> where, answers) |> List.sort do
          $"{count,5} {key}"
      for part, count in denials |> List.countBy (fun (part, _, _, _) -> part) do
          $"{count,5} denials in a {part}"
      for part, item, turn, text in denials do
          $"DENY {part} | {item} | {turn.Run} {turn.Story} p{turn.Page.Number} | {text}"
      for where, answers, turn in asked do
          if not answers || where = "named, ELSEWHERE" then
              $"ASK {where} | answers {answers} | {turn.Run} {turn.Story} p{turn.Page.Number} | {turn.Page.Input}"
              $"   BEAT {turn.Page.Beat}" ]

File.WriteAllLines(args[4], lines)
