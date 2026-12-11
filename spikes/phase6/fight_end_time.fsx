// #142, offline: what each fight in a saved story run left behind when it ended. Per run: the fights that ended, the
// rounds they played (6 seconds each that the clock should have moved), the clock's own movement on the fight's last
// page, the round timers still running at the end (each a condition that kept no expiry before #142), and how many
// of those conditions were still on at the story's last page.
// Usage, after `dotnet build RPGGen.slnx`:
//   dotnet fsi spikes/phase6/fight_end_time.fsx [--rows] <run folder> [<run folder> ...]
#load "../refs.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

type Ended =
    { Scenario: string
      Seed: int
      Page: int
      Ending: FightEnd
      Rounds: int
      /// Seconds the fight's last page put on the clock (its own events).
      ClockMoved: int
      /// The timers running just before the fight ended, with the rounds each had left.
      Left: (CharacterId * Condition * int) list
      /// Of those, the conditions still on the character at the story's last page, with no expiry.
      StillOn: int }

let ended (folder: string) =
    File.ReadAllLines(Path.Combine(folder, "pages.jsonl"))
    |> Array.toList
    |> List.map (fun line ->
        match Json.deserialize<Runner.SavedPage> line with
        | Ok saved -> saved
        | Error error -> failwith error)
    |> List.groupBy (fun saved -> saved.Scenario, saved.Seed)
    |> List.collect (fun ((scenario, seed), saved) ->
        let pages = saved |> List.map _.Page
        let final = pages |> List.collect _.Events |> Evolve.fold Evolve.empty

        pages
        |> List.scan (fun world page -> Evolve.fold world page.Events) Evolve.empty
        |> List.zip (pages @ [ List.last pages ])
        |> List.truncate pages.Length
        |> List.collect (fun (page, before) ->
            // The world just before each FightEnded on the page.
            page.Events
            |> List.scan (fun (world: World, _) event -> Evolve.evolve world event, Some(world, event)) (before, None)
            |> List.choose snd
            |> List.choose (fun (world, event) ->
                match event, world.Combat with
                | FightEnded ending, Some combat ->
                    let left =
                        combat.Timers
                        |> List.filter (fun timer ->
                            world.Characters.TryFind timer.Who
                            |> Option.exists (fun character -> character.Conditions.ContainsKey timer.Condition))
                        |> List.map (fun timer -> timer.Who, timer.Condition, timer.EndsAfterRound - combat.Round)

                    Some
                        { Scenario = scenario
                          Seed = seed
                          Page = page.Number
                          Ending = ending
                          Rounds = combat.Round
                          ClockMoved =
                            page.Events
                            |> List.sumBy (function
                                | TimeAdvanced minutes -> 60 * minutes
                                | SecondsPassed seconds -> seconds
                                | _ -> 0)
                          Left = left
                          StillOn =
                            left
                            |> List.filter (fun (who, condition, _) ->
                                final.Characters.TryFind who
                                |> Option.exists (fun character -> character.Conditions.TryFind condition = Some None))
                            |> List.length }
                | _ -> None)))

let arguments = fsi.CommandLineArgs |> Array.tail

for folder in arguments |> Array.filter (fun argument -> not (argument.StartsWith "--")) do
    let fights = ended folder

    printfn
        "%s: %d fights ended, %d rounds (%d s of game time); the clock moved on %d of their last pages; timers left at the end %d (in %d fights), %d of those conditions still on with no expiry at the last page"
        (Path.GetFileName(Path.TrimEndingDirectorySeparator folder))
        fights.Length
        (fights |> List.sumBy _.Rounds)
        (6 * (fights |> List.sumBy _.Rounds))
        (fights |> List.filter (fun fight -> fight.ClockMoved > 0) |> List.length)
        (fights |> List.sumBy (fun fight -> fight.Left.Length))
        (fights |> List.filter (fun fight -> not fight.Left.IsEmpty) |> List.length)
        (fights |> List.sumBy _.StillOn)

    if arguments |> Array.contains "--rows" then
        for fight in fights do
            let left =
                fight.Left
                |> List.map (fun (who, condition, rounds) -> $"{Id.character who} {condition} ({rounds} rounds left)")
                |> String.concat ", "

            printfn
                "  %s s%d p%d %A after %d rounds, clock +%d s%s"
                fight.Scenario
                fight.Seed
                fight.Page
                fight.Ending
                fight.Rounds
                fight.ClockMoved
                (if left = "" then "" else "; timers: " + left)
