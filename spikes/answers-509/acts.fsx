// #509: every act that the Interpreter itself planned for a party member outside a fight, in saved stories since a date,
// with what became of it. Each different page once: runs start again from saved pages, and seeds repeat them. No model.
// Usage, after a build of RPGGen.slnx: dotnet fsi spikes/answers-509/acts.fsx <runs folder> <yyyyMMdd> <copy of stories> <out.jsonl>
// The output holds players' words: keep it in the ignored .run folder.
#load "../refs.fsx"

open System
open System.IO
open System.Text.Json
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let args = fsi.CommandLineArgs
let folder, since, copies, out = args[1], args[2], args[3], args[4]

let kindOf (kind: ActionKind) =
    match kind with
    | Check(_, SkillCheck skill, difficulty, _, _) -> $"check {skill} {difficulty}"
    | Check(_, AbilityCheck ability, difficulty, _, _) -> $"check {ability} {difficulty}"
    | Check _ -> "save"
    | Contest(SkillCheck skill, _, _) -> $"contest {skill}"
    | Contest _ -> "contest"
    | other -> (string other).Split(' ', '\n')[0]

let runStories =
    [ for run in Directory.GetDirectories folder |> Array.sort do
          let name = Path.GetFileName run |> string
          let path = Path.Combine(run, "pages.jsonl")

          if String.CompareOrdinal(name, since) >= 0 && File.Exists path then
              match Images.readSet path with
              | Error error -> eprintfn "unreadable %s: %s" name (error.ToString().Split('\n')[0])
              | Ok stories ->
                  for story, seed, pages in stories do
                      name, $"{story}/{seed}", pages ]

let played =
    [ for story in Directory.GetDirectories copies |> Array.sort do
          let name = Path.GetFileName story |> string

          if File.GetLastWriteTime(Path.Combine("I:/Repos/RPGGen/stories", name, "pages.jsonl")) >= DateTime(2026, 12, 23) then
              match Store.load (Store.StoriesRoot copies) name with
              | Error error -> eprintfn "unreadable story: %s" (error.Split('\n')[0])
              | Ok story -> "PLAY", name, story.Pages ]

let rows =
    [ for run, story, pages in runStories @ played do
          let pages = pages |> List.toArray

          for index in 1 .. pages.Length - 1 do
              let page, before = pages[index], pages[index - 1]

              match page.Interpreted with
              | Some plan when page.Round.IsNone || page.Round = Some 1 ->
                  (before.Narration, page.Input, JsonSerializer.Serialize(plan.Answer |> List.map (fun act -> Id.character act.Actor, act.Intent, kindOf act.Kind)), page.Narration),
                  (run, story, pages, index, plan)
              | _ -> () ]
    |> List.distinctBy fst
    |> List.map snd

let lines =
    [ for run, story, pages, index, plan in rows do
          let page = pages[index]
          let world = Evolve.ofPages (pages[.. index - 1] |> Array.toList)
          let party = world.Party
          let danger = Dangers.live (pages[.. index - 1] |> Array.toList) world
          let next = if index + 1 < pages.Length then Some pages[index + 1] else None

          let people =
              world.Characters.Values
              |> Seq.filter (fun who -> who.Kind = NonPlayer && who.Location = world.PartyLocation && who.Life = Alive)
              |> Seq.map _.Name
              |> Seq.toList

          for act in plan.Answer do
              if List.contains act.Actor party then
                  let ended = page.Actions |> List.tryFind (fun last -> last.Actor = act.Actor && last.Intent = act.Intent) |> Option.map _.Kind

                  let rolls =
                      page.Rolls
                      |> List.choose (function
                          | Checked(who, check, dc, _, won) when who = act.Actor -> Some(string check, dc, won)
                          | Contested(who, check, _, _, won) when who = act.Actor -> Some(string check, 0, won)
                          | _ -> None)

                  dict
                      [ "run", box run
                        "story", box story
                        "page", box page.Number
                        "actor", box (Id.character act.Actor)
                        "name", box (world.Characters[act.Actor].Name)
                        "intent", box act.Intent
                        "planned", box (kindOf act.Kind)
                        "ended", box (ended |> Option.map (fun kind -> match kind with Impossible reason -> "Impossible: " + reason | _ -> kindOf kind) |> Option.defaultValue "dropped")
                        "rolled", box (rolls |> List.map (fun (check, dc, won) -> $"{check} {dc} {won}".ReplaceLineEndings " ") |> String.concat "; ")
                        "failed", box (rolls |> List.exists (fun (_, _, won) -> not won))
                        "won", box (rolls |> List.exists (fun (_, _, won) -> won))
                        "fight", box (page.Events |> List.exists _.IsFightBegan)
                        "fightNext", box (next |> Option.exists (fun page -> page.Events |> List.exists _.IsFightBegan))
                        // A party attack plays the page as round 1; a danger or the Resolver starts a fight only as the page closes.
                        "round", box (page.Round = Some 1)
                        "heroHurt", box (page.Events |> List.exists (function Damaged(who, _, _, _, _) -> List.contains who party | _ -> false))
                        "danger", box (danger |> Option.map (fun danger -> world.Characters[danger.Foe].Name) |> Option.defaultValue "")
                        "people", box (String.concat ", " people)
                        "quoted", box (pages[index - 1].Narration.Contains '"' || pages[index - 1].Narration.Contains '“')
                        "input", box page.Input
                        "before", box pages[index - 1].Narration
                        "after", box page.Narration ]
                  |> JsonSerializer.Serialize ]

File.WriteAllLines(out, lines)
printfn "%d stories, %d different pages with a saved plan, %d party acts" (runStories.Length + played.Length) rows.Length lines.Length
printfn "of them in play stories: %d pages" (rows |> List.filter (fun (run, _, _, _, _) -> run = "PLAY") |> List.length)
