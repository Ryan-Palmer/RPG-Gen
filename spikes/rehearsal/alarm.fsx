// The rehearsal: what would spoil an evening, from the saved stories. No model.
//   dotnet fsi spikes/rehearsal/alarm.fsx <run folder>...
#load "../refs.fsx"

open System
open System.IO
open RPGGen.Core
open RPGGen.Engine.Prompts
open RPGGen.Eval

let words (text: string) =
    text.ToLowerInvariant().Split([| ' '; '\n'; '\r'; ','; '.'; '"'; '“'; '”'; '—'; ';'; '?'; '!' |], StringSplitOptions.RemoveEmptyEntries) |> Set.ofArray

let likeness (one: string) (other: string) =
    let one, other = words one, words other
    float (Set.intersect one other).Count / float (max 1 (Set.union one other).Count)

for run in fsi.CommandLineArgs |> Array.skip 1 do
    printfn $"#### {Path.GetFileName run}"
    File.ReadAllLines(Path.Combine(run, "log.txt")) |> Array.filter (fun line -> line.Contains "FAIL" || line.Contains "rror") |> Array.truncate 10 |> Array.iter (printfn "LOG %s")

    match StoryJudge.readStories run with
    | Error error -> printfn $"unreadable: {error}"
    | Ok stories ->
        for story in stories do
            printfn $"\n== {story.Scenario}/{story.Seed}: {story.Pages.Length - 1} turn pages"
            let worlds = story.Pages |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty
            let nameOf (world: World) who = World.tryCharacter who world |> Option.map _.Name |> Option.defaultValue "?"

            for index, page in List.indexed story.Pages do
                let before, after = worlds[index], worlds[index + 1]
                let place = after.Locations[after.PartyLocation]
                let twin = if index = 0 then 0.0 else likeness story.Pages[index - 1].Narration page.Narration

                let notes =
                    [ for broken in Invariants.checkPage before page do $"BROKEN {broken}"
                      if twin > 0.45 then $"SAME PAGE AGAIN {twin:F2}"
                      for refused in page.Rejected do $"refused %A{refused.Op}".ReplaceLineEndings(" ").Substring(0, min 110 ($"refused %A{refused.Op}".ReplaceLineEndings(" ").Length))
                      for event in page.Events do
                          match event with
                          | LifeChanged(who, life) -> $"LIFE {nameOf after who} {life}"
                          | ConditionAdded(who, condition, _) when List.contains who after.Party -> $"condition {nameOf after who} {condition}"
                          | FightBegan _ -> "FIGHT BEGAN"
                          | FightEnded _ -> "fight ended"
                          | CompanionJoined _ -> "companion joined"
                          | CompanionLeft _ -> "companion left"
                          | QuestStarted _ -> "quest started"
                          | QuestEnded _ -> "quest ended"
                          | XpGained(who, amount) -> $"xp {nameOf after who} {amount}"
                          | GoldChanged(who, gold) -> $"gold {nameOf after who} {gold}"
                          | _ -> () ]

                let heroes =
                    after.Party
                    |> List.choose (fun who -> World.tryCharacter who after)
                    |> List.map (fun hero -> $"{hero.Name} {hero.Hp.Current}/{hero.Hp.Max} {hero.Life}")
                    |> String.concat ", "

                printfn $"p{page.Number} [{place.Name}] {heroes}\n    > {page.Input}"
                for note in notes do printfn $"    ! {note}"
