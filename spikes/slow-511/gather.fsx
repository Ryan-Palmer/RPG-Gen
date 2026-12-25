// #511: every turn page from 23 December to 25 December, 07:00, outside fights, where the player searches, looks, follows a way or comes to a new place, with what was there. No model.
//   dotnet fsi spikes/slow-511/gather.fsx <runs folder> <out.jsonl>
#load "../same-images-381/common.fsx"

open System
open System.IO
open System.Text.RegularExpressions
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval
open Common

/// Whole stories only: not the runs that start in or before a fight, nor the cheating hunts and one-page probes.
let left = Regex(@"-(286|400|398|297|99|427|275|254|228)-|smoke|round|fight|combat|skirmish|exploit|hunt")

let looks =
    Regex(
        @"\b(search|look|examin|inspect|scan|stud(y|ies)|listen|watch|investigat|peer|feel(s)? (for|along|around)|check(s)? (the|for|on|under|behind|inside)|see (if|what|whether|where)|find out|rummag|sift|poke|notice|spot)",
        RegexOptions.IgnoreCase
    )

let goes =
    Regex(
        @"\b(follow|explor|track|trail|side (path|way|passage|tunnel)|ventur|wander|go (down|up|in|into|through|along|round|around)|head (down|up|in|into|along|for|to)|climb|enter|step (in|into|through)|take the (path|way|stair|track|lane))",
        RegexOptions.IgnoreCase
    )

let isLook (check: CheckKind) =
    match check with
    | SkillCheck(Perception | Investigation) -> true
    | _ -> false

let site (world: World) (clue: ClueSite) =
    match clue with
    | Anywhere _ -> "anywhere"
    | AtPlace place when place = world.PartyLocation -> "this place"
    | AtPlace _ -> "a place not made"
    | WithPerson _ -> "a person"
    | OnThing _ -> "a thing"

let opName (op: Op) = (Json.serialize op).Split('"')[1]

let gather (runs: string) (out: string) =
    File.Delete out

    for folder in Directory.GetDirectories runs |> Array.sort do
        let name = Path.GetFileName folder

        if name >= "20261223" && name < "20261225-07" && not (left.IsMatch name) && File.Exists(Path.Combine(folder, "pages.jsonl")) then
            match StoryJudge.readStories folder with
            | Error error -> printfn $"{name}: not read ({error.Substring(0, min 80 error.Length)})"
            | Ok stories ->
                let rows =
                    [ for story in stories |> List.filter (fun story -> story.Pages.Length >= 6) do
                          let source =
                              { Code = $"{name}/{story.Scenario}-s{story.Seed}"
                                Group = ""
                                Run = name
                                Scenario = story.Scenario
                                Seed = story.Seed
                                Pages = 0 }

                          let turns = turnsOf source story.Pages

                          for turn in turns do
                              let page, before, after = turn.Page, turn.Before, turn.After

                              if isTurn turn && page.Input <> "" && before.Combat.IsNone && not turn.Previous.IsEmpty then
                                  let place = before.Locations[before.PartyLocation]
                                  let been = turns |> List.filter (fun other -> other.Number <= turn.Number) |> List.map _.Before.PartyLocation |> Set.ofList
                                  let arrived = after.PartyLocation <> before.PartyLocation && not (been.Contains after.PartyLocation)

                                  let checks =
                                      page.Rolls
                                      |> List.choose (function
                                          | Checked(actor, check, dc, roll, won) when before.Party |> List.contains actor ->
                                              let bonus who = Sheet.checkBonus before.Characters[who] check
                                              let best = before.Party |> List.filter before.Characters.ContainsKey |> List.map bonus |> List.max

                                              Some
                                                  {| Hero = before.Characters[actor].Name
                                                     Check = string check
                                                     Look = isLook check
                                                     Dc = dc
                                                     Kept = roll.Kept
                                                     Bonus = roll.Modifier
                                                     Best = best
                                                     Advantage = string roll.Advantage
                                                     Won = won |}
                                          | _ -> None)

                                  let looked = checks |> List.exists _.Look
                                  let words = looks.IsMatch page.Input
                                  let going = goes.IsMatch page.Input

                                  if looked || words || going || arrived then
                                      {| Story = source.Code
                                         Scenario = story.Scenario
                                         Number = turn.Number
                                         Input = page.Input
                                         Looks = looked || words
                                         Goes = going
                                         Arrived = arrived
                                         KnownBefore = arrived && before.Locations.ContainsKey after.PartyLocation
                                         Intents = page.Actions |> List.map (fun action -> action.Intent)
                                         Checks = checks
                                         Helped = page.Rolls |> List.filter _.IsHelped |> List.length
                                         Place = $"{place.Name}: {place.Description}"
                                         AfterPlace = (let there = after.Locations[after.PartyLocation] in $"{there.Name}: {there.Description}")
                                         Things = World.itemsAt before.PartyLocation before |> List.map (fun item -> $"{item.Name}: {item.Description}")
                                         People = World.present before |> List.filter (fun person -> not (List.contains person.Id before.Party)) |> List.map _.Name
                                         Ways = place.Exits |> List.map _.Label
                                         Clues = Notebook.cluesOnOffer before turn.Number |> List.map (fun (_, clue) -> $"[{site before clue.Site}] {clue.Text}")
                                         FoundClues = after.Notebook.Secrets |> List.collect _.Clues |> List.filter (fun clue -> clue.FoundOn = Some turn.Number) |> List.map _.Text
                                         NoClueNote = Denials.foundNothing before page.Rolls
                                         Ops = page.Requested |> List.map opName
                                         Made =
                                          page.Events
                                          |> List.choose (function
                                              | ItemCreated item -> Some $"thing: {item.Name}"
                                              | LocationCreated there -> Some $"place: {there.Name}"
                                              | CharacterCreated who -> Some $"person: {who.Name}"
                                              | FactSet _ as fact -> Some $"fact: {Json.serialize fact}"
                                              | LoreAdded _ as lore -> Some $"lore: {Json.serialize lore}"
                                              | _ -> None)
                                         Beat = page.Beat
                                         Previous = (List.last turn.Previous).Narration
                                         Narration = page.Narration
                                         Later =
                                          turns
                                          |> List.filter (fun other -> other.Number > turn.Number && other.Number <= turn.Number + 5)
                                          |> List.map (fun other ->
                                              {| Number = other.Number
                                                 Input = other.Page.Input
                                                 Narration = other.Page.Narration |}) |} ]

                File.AppendAllLines(out, rows |> List.map Json.serialize)
                printfn $"{name}: {stories.Length} stories, {rows.Length} pages"

match List.ofArray fsi.CommandLineArgs |> List.tail with
| [ runs; out ] -> gather runs out
| _ -> printfn "gather.fsx <runs folder> <out.jsonl>"
