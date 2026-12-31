// Nights refused by the hour, ways measured after a short walk, marches that a page spent standing still, and food eaten from a pile,
// on the saved turns. No model.   dotnet fsi spikes/nights/count.fsx <out.md>
#load "../story-bugs/saved.fsx"

open System
open System.IO
open System.Text.RegularExpressions
open RPGGen.Core

let clock (world: World) =
    let minutes = World.minutes world.Clock
    $"{minutes % 1440 / 60:D2}:{minutes % 60:D2}"

let turns =
    Saved.stories "I:/Repos/RPGGen/evals/runs"
    |> Seq.collect Saved.turns
    |> Seq.filter (fun turn -> not (turn.Run.Contains "sheet") && turn.Before.Combat.IsNone)
    |> Seq.distinctBy (fun turn -> turn.Page.Input, turn.Page.Narration)
    |> Seq.toList

let lineOf (turn: Saved.Turn) =
    $"- [{clock turn.Before} to {clock turn.After}] {turn.Page.Input.Replace('\n', ' ')} ({turn.Run} {turn.Story} p{turn.Page.Number})"

let refused = turns |> List.filter (fun turn -> Rest.isNightRefused turn.Page.Rolls)
let nights = turns |> List.filter (fun turn -> turn.Page.Events |> List.exists _.IsLongRestEnded)

let hourOf (turn: Saved.Turn) = World.minutes turn.Before.Clock % 1440 / 60

let crossings (pages: Page list) one other =
    pages
    |> List.scan (fun (world, _) page ->
        let after = Evolve.fold world (Evolve.pageEvents page)
        after, Some(world, after)) (Evolve.empty, None)
    |> List.choose snd
    |> List.filter (fun (before, after) ->
        Set.ofList [ before.PartyLocation; after.PartyLocation ] = Set.ofList [ one; other ])
    |> List.map (fun (before, after) -> World.minutes after.Clock - World.minutes before.Clock)

let measuredLate =
    turns
    |> List.filter (fun turn ->
        turn.Page.Events
        |> List.exists (function
            | WayMeasured way ->
                turn.Before.Ways |> List.forall (fun known -> not (known.Joins way.One way.Other))
                && turn.After.PartyLocation <> turn.Before.PartyLocation
                && way.Joins turn.Before.PartyLocation turn.After.PartyLocation
                && crossings turn.Earlier way.One way.Other |> List.exists (fun minutes -> minutes < 30)
            | _ -> false))

let stoodStill =
    turns |> List.filter (fun turn -> turn.Page.Beat.Contains "They have not set out for")

let food = Regex(@"\b(?:eat|eats|share|shares|have|chew|chews|breakfast|supper|dine|dines)\b", RegexOptions.IgnoreCase)
let foods = Regex(@"\b(?:rations?|bread|loaf|loaves|cheese|apples?|meat|stew|pies?|cakes?|biscuits?|food|jerky|sausages?|fish)\b", RegexOptions.IgnoreCase)

let eaten =
    turns
    |> List.filter (fun turn ->
        let said = Cues.outsideQuotes turn.Page.Input

        food.IsMatch said
        && turn.Before.Items.Values
           |> Seq.exists (fun item ->
               World.keeperOf turn.Before item |> Option.exists (fun who -> List.contains who turn.Before.Party)
               && foods.IsMatch item.Name
               && Cues.namesThing said item))

let lines =
    [ $"{turns.Length} turns outside a fight, {nights.Length} with a night, {refused.Length} refused"
      for name, picked in
          [ "refused from 17:00 to 04:59", refused |> List.filter (fun turn -> hourOf turn >= 17 || hourOf turn < 5)
            "refused by day", refused |> List.filter (fun turn -> hourOf turn < 17 && hourOf turn >= 5)
            "a way measured after a walk over it of less than half an hour", measuredLate
            "words that did not set out", stoodStill
            "words that eat food a hero has", eaten ] do
          $"## {name}: {picked.Length}"
          yield! picked |> List.truncate 60 |> List.map lineOf ]

lines |> List.iter (fun line -> printfn "%s" (if line.Length > 330 then line[..329] else line))
File.WriteAllLines(fsi.CommandLineArgs[1], lines)
