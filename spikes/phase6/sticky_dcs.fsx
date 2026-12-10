// #135 sticky DCs, offline: how often a saved story run checks "the same thing" twice, and with what DCs.
// A saved check has no field for the thing it is against, so this uses two stand-ins:
//   place key: the same story, place and check kind (skill or ability; saves are left out);
//   named key: the same story and check kind, and the words of both checks name the same person, thing or exit
//              that is there, as the built gate reads them (Obstacles.here, Cues.namesSomeone). The words are the
//              action's intent, with the player's line when the page has one check. Checks that share any named
//              thing are one group, so a pair is counted once however many things it names.
//   gate key:  the named key as the built gate (Obstacles.offered) would let the Interpreter say it: a group starts
//              at its first check whose page's player's line names a thing of the group (the first DC that could be
//              set), and every later check of the group counts (a thing that holds a DC is offered from then on). The
//              frozen dev lines were written before the stories they play, so they seldom name what the story made;
//              a reader's own lines would do so more.
// It also counts the turn pages whose player's line names something there: the turns whose Interpreter request
// carries the `against` field.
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
      Named: Set<string>
      /// The named things the page's player's line names too.
      Offered: Set<string> }

let checkName (check: CheckKind) =
    match check with
    | SkillCheck skill -> string skill
    | AbilityCheck ability -> $"{ability} check"
    | SavingThrow ability -> $"{ability} save"

/// The ids of the people, things and exits at the party's place that the words name (Obstacles.offered: what the
/// Interpreter is offered); an exit's id is "way:" and the id of the place it leads to.
let named (world: World) (words: string) =
    Obstacles.here world
    |> List.filter (fun found -> Obstacles.offered world words |> List.contains found.Id)
    |> List.map (fun found ->
        match found.Obstacle with
        | Way _ -> "way:" + Id.obstacle found.Id
        | Person _
        | Thing _ -> Id.obstacle found.Id)
    |> Set.ofList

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

/// A story's pages, its rolled skill and ability checks on turn pages (no round pages, the world before each), and
/// its turn pages counted: all, and those whose player's line names something there.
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
                              Named = named world words
                              Offered = Set.intersect (named world words) (named world page.Input) }
                    | _ -> None))

        let turns =
            List.zip pages (List.truncate pages.Length worlds)
            |> List.filter (fun (page, _) -> page.Number > 0 && page.Round.IsNone)

        let offering = turns |> List.filter (fun (page, world) -> not (Obstacles.offered world page.Input).IsEmpty)
        pages, seen, (turns.Length, offering.Length))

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
    let seen = stories |> List.collect (fun (_, checks, _) -> checks)
    let turns = stories |> List.sumBy (fun (_, _, (all, _)) -> all)
    let offering = stories |> List.sumBy (fun (_, _, (_, some)) -> some)
    let places = byPlace seen
    let names = byName seen
    let gated =
        names
        |> List.map (fun (key, checks) ->
            key, checks |> List.skipWhile (fun check -> check.Offered.IsEmpty))
        |> List.filter (fun (_, checks) -> checks.Length >= 2)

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
        |> List.collect (fun (pages, checks, _) ->
            checks |> List.map _.Story |> List.distinct |> List.map (fun story -> story, pages))
        |> Map.ofList

    let between =
        names
        |> List.collect (fun ((story, _, _), checks) -> touchedBetween pagesOf[story] checks)

    printfn "%s: %d rolled skill and ability checks on turn pages" (Path.GetFileName folder) seen.Length
    printfn "  %d of %d turn pages have a player's line that names something there" offering turns
    printfn "  %d checks name a person, thing or exit that is there" (seen |> List.filter (fun check -> not check.Named.IsEmpty) |> List.length)
    line "place key" places
    line "named key" names
    line "gate key" gated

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
        show "gate key" gated

let arguments = fsi.CommandLineArgs |> Array.toList |> List.tail
let quiet = arguments |> List.contains "--quiet"

for folder in arguments |> List.filter (fun argument -> argument <> "--quiet") do
    report quiet folder
