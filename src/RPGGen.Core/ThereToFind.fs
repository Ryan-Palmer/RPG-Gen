/// A thing of the story's plan that lies where the party stands and that no page has shown (evening 5, docs/design/there-to-find.md).
/// An act that is won may find it: the log says when to ask, and a closed question says whether the act would come upon it.
module RPGGen.Core.ThereToFind

open System
open System.Text.RegularExpressions

/// What the act is: a search of the place (A), a look-out, a look at one thing, or something else.
let answers = [ "A"; "B"; "C"; "D" ]

/// Clear in both orders. Not sure: as before.
let isSearch (odds: Map<string, float> option list) = Odds.allAtLeast 0.9 answers "A" odds

let isSolid (odds: Map<string, float> option list) = Odds.allAtLeast 0.9 [ "YES"; "NO" ] "YES" odds

/// The things of the story's plan that lie here unseen. A job's own are told as the party comes (`JobVisit`).
let private unseen (pages: Page list) (world: World) : Item list =
    let ofJobs =
        world.Hooks
        |> List.choose _.Place
        |> List.collect (fun place -> Option.toList place.Thing @ Option.toList place.Carried)

    match
        World.plannedThings world
        |> List.filter (fun item ->
            item.Holder = InLocation world.PartyLocation
            && not (item.Tags.Contains "destroyed")
            && not (List.contains item.Id ofJobs))
    with
    | [] -> []
    | things ->
        let seen = PlayersView.seen pages "" world
        things |> List.filter (fun item -> not (PlayersView.showsItem seen item.Id))

/// The one thing that lies here to be found, and the acts of the party that were won and may have come upon it: a look or a feat of
/// strength, each with its own rolls. With two such things code cannot tell which.
let asked (pages: Page list) (world: World) (played: (PlannedAction * RollResult list) list) =
    let isWon (action: PlannedAction, rolls: RollResult list) =
        List.contains action.Actor world.Party
        && rolls
           |> List.exists (function
               | Checked(actor,
                         (SkillCheck(Investigation | Perception | Survival | Athletics) | AbilityCheck Strength),
                         _,
                         _,
                         true) -> actor = action.Actor
               | _ -> false)

    match (if world.Combat.IsSome then [] else List.filter isWon played) with
    | [] -> None
    | won ->
        match unseen pages world with
        | [ item ] when PlayersView.mayName pages world None item.Name -> Some(item, List.map fst won)
        | _ -> None

/// The thing still lies where the party found it. Else the answer has moved it, or them, and tells its own story.
let isStillThere (before: World) (after: World) (item: Item) =
    after.PartyLocation = before.PartyLocation
    && after.Items.TryFind item.Id
       |> Option.exists (fun now -> now.Holder = item.Holder && not (now.Tags.Contains "destroyed"))

/// Code's words for it: true whatever the page says.
let told (item: Item) =
    let name =
        if Regex.IsMatch(item.Name, @"^(?:The|A|An)\s") then
            string (Char.ToLowerInvariant item.Name[0]) + item.Name.Substring 1
        else
            item.Name

    $"The party finds what lies there: {name}."

let private denies =
    Regex(
        @"\b(?:no|not|nothing|never|neither|nor|without)\b|n['’]t\b",
        RegexOptions.IgnoreCase ||| RegexOptions.CultureInvariant
    )

/// Does the text tell of it, by its whole name and in a sentence that denies nothing?
let isTold (item: Item) (text: string) =
    Regex.Split(text, @"(?<=[.!?])\s+")
    |> Array.exists (fun sentence ->
        not (denies.IsMatch sentence) && Set.isSubset (Objects.words item.Name) (Objects.words sentence))
