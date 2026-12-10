// #135 sticky DCs, offline: how often a saved story run checks "the same thing" twice, and with what DCs.
// A saved check has no field for the thing it is against, so this uses two stand-ins:
//   place key: the same story, place and check kind (skill or ability; saves are left out);
//   named key: the same story and check kind, and the words of both checks name the same person, thing or exit
//              that is there (the id, or a whole name word of 3+ letters: Cues.namesSomeone). The words are the
//              action's intent, with the player's line when the page has one check. Checks that share any named
//              thing are one group, so a pair is counted once however many things it names.
// For each key with two or more rolled checks it prints the pages, DCs and intents (to be read by hand), counts the
// keys whose DCs differ, and for the named key counts the events that touch a shared thing between two checks of a
// group (what an expiry rule would see). Very easy checks never roll (Mechanics.settleTrivial), so they are not here.
// Usage, after `dotnet build RPGGen.slnx`:
//   dotnet fsi spikes/phase6/sticky_dcs.fsx [--quiet] <run folder> [<run folder> ...]
#load "../refs.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

/// One rolled check of a saved turn page.
type Seen =
    { Story: string
      Page: int
      Place: LocationId
      Actor: CharacterId
      Check: CheckKind
      Dc: int
      Success: bool
      Intent: string
      Named: Set<string> }

let checkName (check: CheckKind) =
    match check with
    | SkillCheck skill -> string skill
    | AbilityCheck ability -> $"{ability} check"
    | SavingThrow ability -> $"{ability} save"

/// The ids of the non-party people, the things lying there and the exits at the party's place that the words name
/// (an exit by its label or the name of the place it leads to; its id here is "way:" and that place's id).
let named (world: World) (words: string) =
    let people =
        World.present world
        |> List.filter (fun character -> character.Kind = NonPlayer && character.Life <> Dead)
        |> List.filter (fun character -> Cues.namesSomeone character.Name (Id.character character.Id) words)
        |> List.map (fun character -> Id.character character.Id)

    let things =
        World.itemsAt world.PartyLocation world
        |> List.filter (fun item -> not (item.Tags.Contains "destroyed"))
        |> List.filter (fun item -> Cues.namesSomeone item.Name (Id.item item.Id) words)
        |> List.map (fun item -> Id.item item.Id)

    let exits =
        Commands.exits world
        |> List.filter (fun exit ->
            let destination =
                world.Locations.TryFind exit.To |> Option.map _.Name |> Option.defaultValue ""

            Cues.namesSomeone (exit.Label + " " + destination) (Id.location exit.To) words)
        |> List.map (fun exit -> "way:" + Id.location exit.To)

    Set.ofList (people @ things @ exits)

/// Does the event change this person, thing or exit ("way:" and the place it leads to)? The event's case name if so.
let touches (thing: string) (event: Event) =
    let entity (target: EntityRef) =
        match target with
        | Character(CharacterId id)
        | Item(ItemId id) -> id = thing
        | Location(LocationId id) -> "way:" + id = thing
        | Quest _ -> false

    match event with
    | AttitudeChanged(CharacterId who, _) when who = thing -> Some "AttitudeChanged"
    | LifeChanged(CharacterId who, _) when who = thing -> Some "LifeChanged"
    | ConditionAdded(CharacterId who, _, _) when who = thing -> Some "ConditionAdded"
    | ConditionRemoved(CharacterId who, _) when who = thing -> Some "ConditionRemoved"
    | Damaged(CharacterId who, _, _, _, _) when who = thing -> Some "Damaged"
    | CharacterMoved(CharacterId who, _) when who = thing -> Some "CharacterMoved"
    | ItemTransferred(ItemId item, _) when item = thing -> Some "ItemTransferred"
    | ItemDestroyed(ItemId item, _) when item = thing -> Some "ItemDestroyed"
    | ExitAdded(_, exit) when "way:" + Id.location exit.To = thing -> Some "ExitAdded"
    | TagSet(target, _) when entity target -> Some "TagSet"
    | TagRemoved(target, _) when entity target -> Some "TagRemoved"
    | DescriptionUpdated(target, _) when entity target -> Some "DescriptionUpdated"
    | _ -> None

/// A story's turn pages (no round pages) with the world before each, and its rolled skill and ability checks.
let storiesOf (folder: string) =
    File.ReadAllLines(Path.Combine(folder, "pages.jsonl"))
    |> Array.toList
    |> List.choose (fun line -> Json.deserialize<Runner.SavedPage> line |> Result.toOption)
    |> List.groupBy (fun saved -> saved.Scenario, saved.Seed)
    |> List.map (fun ((scenario, seed), saved) ->
        let pages = saved |> List.map _.Page
        let worlds = pages |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty

        let seen =
            List.zip pages (List.truncate pages.Length worlds)
            |> List.filter (fun (page, _) -> page.Round.IsNone)
            |> List.collect (fun (page, world) ->
                let checks = page.Actions |> List.filter _.Kind.IsCheck

                page.Rolls
                |> List.choose (fun roll ->
                    match roll with
                    | Checked(actor, (SkillCheck _ | AbilityCheck _ as check), dc, _, success) ->
                        let intent =
                            checks
                            |> List.tryFind (fun action -> action.Actor = actor)
                            |> Option.map _.Intent
                            |> Option.defaultValue ""

                        let words = if checks.Length = 1 then intent + " " + page.Input else intent

                        Some
                            { Story = $"{scenario}#{seed}"
                              Page = page.Number
                              Place = world.PartyLocation
                              Actor = actor
                              Check = check
                              Dc = dc
                              Success = success
                              Intent = intent
                              Named = named world words }
                    | _ -> None))

        pages, seen)

/// The place keys with two or more checks, the checks in page order.
let byPlace (seen: Seen list) =
    seen
    |> List.groupBy (fun check -> check.Story, Id.location check.Place, checkName check.Check)
    |> List.map (fun (key, checks) -> key, checks |> List.sortBy _.Page)
    |> List.filter (fun (_, checks) -> checks.Length >= 2)

/// The named groups with two or more checks: within a story and a check kind, checks that share a named thing
/// (joined through any they share), with the things the group names.
let byName (seen: Seen list) =
    seen
    |> List.filter (fun check -> not check.Named.IsEmpty)
    |> List.groupBy (fun check -> check.Story, checkName check.Check)
    |> List.collect (fun ((story, kind), checks) ->
        checks
        |> List.sortBy _.Page
        |> List.fold
            (fun (groups: (Set<string> * Seen list) list) check ->
                let joined, apart =
                    groups
                    |> List.partition (fun (names, _) -> not (Set.intersect names check.Named).IsEmpty)

                (joined |> List.map fst |> List.fold Set.union check.Named, (joined |> List.collect snd) @ [ check ])
                :: apart)
            []
        |> List.rev
        |> List.map (fun (names, members) ->
            (story, String.concat "+" names, kind), members |> List.sortBy _.Page))
    |> List.filter (fun (_, checks) -> checks.Length >= 2)

let differ (checks: Seen list) = checks |> List.map _.Dc |> List.distinct |> List.length > 1

/// A later check by the same actor after that actor failed against the same key.
let retries (checks: Seen list) =
    checks
    |> List.mapi (fun index check ->
        checks
        |> List.take index
        |> List.exists (fun earlier -> earlier.Actor = check.Actor && not earlier.Success))
    |> List.filter id
    |> List.length

/// For each pair of neighbours in a named group: the events between them (the earlier check's page to the page before
/// the later one) that touch a thing both name. A pair on one page has none.
let touchedBetween (pages: Page list) (checks: Seen list) =
    checks
    |> List.pairwise
    |> List.map (fun (earlier, later) ->
        let shared = Set.intersect earlier.Named later.Named

        pages
        |> List.filter (fun page -> page.Number >= earlier.Page && page.Number < later.Page)
        |> List.collect Evolve.pageEvents
        |> List.collect (fun event -> shared |> Set.toList |> List.choose (fun thing -> touches thing event))
        |> List.distinct)

let report (quiet: bool) (folder: string) =
    let stories = storiesOf folder
    let seen = stories |> List.collect snd
    let places = byPlace seen
    let names = byName seen

    let line (label: string) (groups: (_ * Seen list) list) =
        printfn
            "  %s: %d keys with 2+ checks (%d checks), %d keys with differing DCs, %d retries after a failure"
            label
            groups.Length
            (groups |> List.sumBy (snd >> List.length))
            (groups |> List.filter (snd >> differ) |> List.length)
            (groups |> List.sumBy (snd >> retries))

    let pagesOf =
        stories
        |> List.collect (fun (pages, checks) ->
            checks |> List.map _.Story |> List.distinct |> List.map (fun story -> story, pages))
        |> Map.ofList

    let between =
        names
        |> List.collect (fun ((story, _, _), checks) -> touchedBetween pagesOf[story] checks)

    printfn "%s: %d rolled skill and ability checks on turn pages" (Path.GetFileName folder) seen.Length
    printfn "  %d checks name a person, thing or exit that is there" (seen |> List.filter (fun check -> not check.Named.IsEmpty) |> List.length)
    line "place key" places
    line "named key" names

    printfn
        "  named key: %d neighbouring pairs, %d with an event on a shared thing between them (%s)"
        between.Length
        (between |> List.filter (List.isEmpty >> not) |> List.length)
        (between
         |> List.collect id
         |> List.countBy id
         |> List.map (fun (kind, count) -> $"{kind} {count}")
         |> String.concat ", ")

    if not quiet then
        let show (title: string) (groups: ((string * string * string) * Seen list) list) =
            printfn "  -- %s --" title

            for (story, thing, check), checks in groups do
                printfn "  %s | %s | %s%s" story thing check (if differ checks then "   << DCs differ" else "")

                for check in checks do
                    printfn
                        "      p%-3d DC %-2d %s %s: %s"
                        check.Page
                        check.Dc
                        (if check.Success then "pass" else "fail")
                        (Id.character check.Actor)
                        check.Intent

        show "place key" places
        show "named key" names

let arguments = fsi.CommandLineArgs |> Array.toList |> List.tail
let quiet = arguments |> List.contains "--quiet"

for folder in arguments |> List.filter (fun argument -> argument <> "--quiet") do
    report quiet folder
