// #288: what the live code would do on the saved pages. No model. From the repository root, after a build:
//   dotnet fsi spikes/act-end-288/live.fsx <run folder> ...
// For each story after enough events: on each won look or question away from the turning point's place, what
// `WayClue.tell` offers today, and what it would offer if a way were forgotten once the party had stood at its place.
// For each stay that had an event due and got none: which of `Arrival.waits`'s reasons the page shows. And what the
// map's button offered, from log.txt.
#load "../refs.fsx"

open System
open System.IO
open System.Text.RegularExpressions
open RPGGen.Core
open RPGGen.Eval

for run in fsi.CommandLineArgs[1..] do
    let _, _, saved =
        Images.readSet (Path.Combine(run, "pages.jsonl"))
        |> Result.defaultWith (fun error -> failwithf "%A" error)
        |> Seq.head

    let pages = List.ofSeq saved
    let worlds = pages |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty |> List.tail
    let final = List.last worlds
    let arc = final.Arc.Value
    let beats = StoryArc.beatsOf 1 arc
    let turn = beats |> List.find _.Turn
    let smaller = beats |> List.filter (fun beat -> not beat.Turn) |> List.choose _.Reached |> List.sort
    let need = StoryArc.nodesForTurn final
    let placeOfKey key = StoryArc.tryBeat key arc |> Option.bind (StoryArc.placeOf arc)
    let turnPlace = StoryArc.placeOf arc turn

    let actOpen =
        arc.Acts |> List.exists (fun act -> act.Number = 1 && act.Ended.IsNone)

    printfn $"\n== {(Path.GetFileName run).Substring 16}"

    // Ways forgotten once the party has stood at their place since they were told.
    let forgetting (index: int) (world: World) =
        let visited (key: BeatKey) =
            let told =
                pages |> List.findIndex (fun page -> Evolve.pageEvents page |> List.exists (function
                                                        | WayFound(found, _, _) -> found = key
                                                        | _ -> false))

            worlds |> List.indexed |> List.exists (fun (i, at) -> i >= told && i < index && Some at.PartyLocation = placeOfKey key)

        { world with WaysFound = world.WaysFound |> Set.filter (visited >> not) }

    match List.tryItem (need - 1) smaller, turnPlace with
    | met, Some turnPlace when actOpen ->
        let from = met |> Option.defaultValue 8

        let chances =
            [ from + 1 .. pages.Length - 1 ]
            |> List.filter (fun i -> worlds[i].PartyLocation <> turnPlace && WayClue.won worlds[i] pages[i].Rolls)

        let offered (world: int -> World) =
            chances
            |> List.filter (fun i ->
                match WayClue.tell (world i) (List.truncate i pages) pages[i].Rolls None with
                | Some(events, _) ->
                    events |> List.exists (function
                        | WayFound(key, _, _) -> placeOfKey key = Some turnPlace
                        | _ -> false)
                | None -> false)

        let live = offered (fun i -> worlds[i])
        let forgot = offered (fun i -> forgetting i worlds[i])
        let enough = match met with Some page -> $"enough after page {page}" | None -> "never enough (counted from page 9)"
        printfn $"  {enough}; {chances.Length} won looks elsewhere; live code offers the turning point's place on {live.Length}; forgetting visited ways, on {forgot.Length} (first {List.tryHead forgot})"
    | _ -> ()

    // Stays that found an event due and left without one.
    for i, page in List.indexed pages do
        let due =
            Evolve.pageEvents page |> List.tryPick (function
                | BeatDue(key, _) -> Some key
                | _ -> None)

        match due with
        | Some key when i + 1 < pages.Length && arc.Acts |> List.exists (fun act -> act.Number = 1 && (act.Ended |> Option.forall (fun e -> i < e))) ->
            let next = pages[i + 1]
            let nextEvents = Evolve.pageEvents next

            if not (nextEvents |> List.exists (function BeatGiven(k, _) | BeatReached(k, _) -> k = key | _ -> false)) then
                let before = worlds[i]
                let world = worlds[i + 1]

                let reasons =
                    [ if nextEvents |> List.exists _.IsPartyMoved then "the party left"
                      if before.Combat.IsSome || world.Combat.IsSome then "a fight"
                      if before.Notebook.Danger.IsSome then "a danger"
                      if before.Notebook.Pending |> List.exists _.IsComplication then "a complication"
                      if before.Notebook.Secrets |> List.exists (fun secret -> secret.EarnedOn = Some i) then "a truth just earned"
                      if next.Actions |> List.exists (fun action -> match action.Kind with TakeRest _ | Attack _ | Flee _ -> true | _ -> false) then "rest, attack or flight"
                      if next.Actions |> List.exists (fun action -> match action.Kind with Check(_, SkillCheck(Persuasion | Intimidation | Deception | Insight), _, _, Some _) -> true | _ -> false) then "a question put to someone" ]

                let kinds = nextEvents |> List.map (fun e -> Regex.Match(sprintf "%A" e, "^[A-Za-z]+").Value) |> String.concat ","
                printfn $"  due {StoryArc.beatKey key} after page {i}, not given on {i + 1}: {reasons} ({kinds})"
        | _ -> ()

    // What the map's button offered after enough events, and what the player chose.
    match List.tryItem (need - 1) smaller, turnPlace with
    | Some met, Some turnPlace when actOpen ->
        let name = final.Locations[turnPlace].Name

        let lines =
            File.ReadAllLines(Path.Combine(run, "log.txt"))
            |> Array.choose (fun line ->
                let found = Regex.Match(line, @" p(\d+) MAP offers \[(.*?)\], shows \[(.*?)\]; the follower chose (.*?); typed")

                if found.Success then
                    Some(int found.Groups[1].Value, found.Groups[2].Value, found.Groups[3].Value, found.Groups[4].Value)
                else
                    None)
            |> Array.distinctBy (fun (number, _, _, _) -> number)
            |> Array.filter (fun (number, _, _, _) -> number > met + 1 && worlds[number - 1].PartyLocation <> turnPlace)

        let button = lines |> Array.filter (fun (_, offers, _, _) -> offers.Contains name)
        let shown = lines |> Array.filter (fun (_, _, shows, _) -> shows.Contains name)
        let chosen = button |> Array.filter (fun (_, _, _, choice) -> choice = name)
        printfn $"  map after page {met + 1}, party elsewhere: {lines.Length} turns; a button for {name} on {button.Length}, chosen {chosen.Length}; shown without a button on {shown.Length}"

        let happened =
            pages |> List.indexed |> List.sumBy (fun (i, page) ->
                Evolve.pageEvents page |> List.filter (function BeatReached _ when i <= met -> true | _ -> false) |> List.length)

        let later =
            pages |> List.indexed |> List.sumBy (fun (i, page) ->
                Evolve.pageEvents page |> List.filter (function BeatReached _ when i > met -> true | _ -> false) |> List.length)

        printfn $"  events: {happened} in the first {met} turns, {later} in the {pages.Length - 1 - met} after"
    | _ -> ()
