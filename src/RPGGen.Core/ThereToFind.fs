/// A thing of the story's plan that lies where the party stands and that no page has shown (evening 5, docs/design/there-to-find.md). A search that is
/// won finds it. One that is lost does not, and no page may then say that nothing is there.
module RPGGen.Core.ThereToFind

open System
open System.Text.RegularExpressions

let private options = RegexOptions.IgnoreCase ||| RegexOptions.CultureInvariant

let private digs = Regex(@"\b(?:dig(?:s|ging)?|dug|unearth(?:s|ing)?|excavat(?:e|es|ing))\b", options)

/// A search of the place for whatever it holds. One for something else ("for a handhold", "for the boy") is none.
let private searches =
    Regex(
        @"\b(?:search|ransack|rummag|sift|scour)(?:e|es|s|ing)?\b(?!.*\bfor\b)|\b(?:search|ransack|rummag|sift|scour)(?:e|es|s|ing)?\b.*\bfor (?:anything|something|whatever|treasure|valuables|clues|what (?:is|lies|may))\b|\bif (?:anything|something) (?:is |lies )?(?:hidden|buried)\b|\bwhat(?:ever)? (?:is|lies) (?:hidden|buried|under|beneath)\b",
        options
    )

/// Not the place: somebody, their things, one's own pack; nor what is not done, or done elsewhere. These only keep the find away.
let private elsewhere =
    Regex(
        @"\b(?:not|never|without|bod(?:y|ies)|corpses?|pockets?|packs?|bags?|satchels?|heels|memor(?:y|ies)|minds?|crowds?|faces?|eyes|(?:search(?:es|ing)?|ransack(?:s|ing)?|through|in|into|of)\s+(?:him|his|her|them|their)|go(?:es)?|heads?|walks?|return(?:s)?|leaves?|enters?|climbs?|follows?|moves?|travels?|runs?)\b|n['’]t\b",
        options
    )

let private quoted = Regex("[“\"][^”\"]*[”\"]")

let private clauses (input: string) =
    Regex.Split(quoted.Replace(input, " "), @"[.!?;]|,?\s+\b(?:while|but)\b")
    |> List.ofArray
    |> List.filter (elsewhere.IsMatch >> not)

/// The things of the story's plan that lie here unseen. A job's own are told as the party comes (`JobVisit`).
let unseen (pages: Page list) (world: World) : Item list =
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

/// The one that the party finds on this page: the words search the place or dig there, and such a roll is won. Strength finds what is dug for. A
/// look round that is won beside a search that is lost was at something else. With two such things code cannot tell which.
let found (pages: Page list) (world: World) (rolls: RollResult list) (input: string) : Item option =
    let clauses = clauses input
    let isDug = clauses |> List.exists digs.IsMatch
    let isSearched = isDug || clauses |> List.exists searches.IsMatch

    let has checks isWon =
        rolls
        |> List.exists (function
            | Checked(actor, check, _, _, won) ->
                won = isWon && List.contains actor world.Party && List.contains check checks
            | _ -> false)

    let byHand = [ SkillCheck Investigation ]

    let isWon =
        isSearched && (has byHand true || (has [ SkillCheck Perception ] true && not (has byHand false)))
        || isDug && has [ SkillCheck Athletics; AbilityCheck Strength ] true

    if world.Combat.IsSome || not isWon then
        None
    else
        match unseen pages world with
        | [ item ] when PlayersView.mayName pages world None item.Name -> Some item
        | _ -> None

/// Code's words for it: true whatever the page says.
let told (item: Item) =
    let name =
        if Regex.IsMatch(item.Name, @"^(?:The|A|An)\s") then
            string (Char.ToLowerInvariant item.Name[0]) + item.Name.Substring 1
        else
            item.Name

    $"The party finds what lies there: {name}."

/// Does the text tell of it, by its whole name?
let isTold (item: Item) (text: string) = Set.isSubset (Objects.words (Cues.ownName item)) (Objects.words text)
