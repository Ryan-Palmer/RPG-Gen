/// What the players may see of the world (#238): one rule for every players'-view reader (the quill's commands, the
/// asker, the book, the picture's cast), so a new reader cannot leak by default. Two layers: what is hidden in the world
/// itself (people and things tagged hidden, hidden exits; Commands and Ask.visible already skip those), and what the
/// DM's arc made (#211) that no page has named yet.
module RPGGen.Core.PlayersView

/// The entity an event creates, with its name.
let private created (event: Event) =
    match event with
    | CharacterCreated character -> Some(EntityRef.Character character.Id, character.Name)
    | LocationCreated location -> Some(EntityRef.Location location.Id, location.Name)
    | ItemCreated item -> Some(EntityRef.Item item.Id, item.Name)
    | _ -> None

/// What the DM's arc made, with names: everything its events created (a page's `Arced`: `ArcStep.siteRoutes`), and the
/// opening's people (`ArcStep.openingPeople`): page 0's own events after `ArcDrafted` that the arc binds on page 0. A
/// scenario's setup ops also land after it (`Samples.withSetup`), but nothing binds them, so they stay the players'.
let private arcMade (pages: Page list) =
    let opening =
        pages
        |> List.filter (fun page -> page.Number = 0)
        |> List.collect (fun page ->
            let afterDraft =
                page.Events
                |> List.skipWhile (fun event ->
                    match event with
                    | ArcDrafted _ -> false
                    | _ -> true)

            let bound =
                afterDraft
                |> List.choose (fun event ->
                    match event with
                    | CastBound(_, entity, 0) -> Some entity
                    | _ -> None)
                |> Set.ofList

            afterDraft |> List.choose created |> List.filter (fun (entity, _) -> bound.Contains entity))

    let arced =
        pages |> List.collect (fun page -> page.Arced |> Option.defaultValue []) |> List.choose created

    opening @ arced

/// Does `text` hold every word of `name`, in order and together (as words: "Ann" is not in "annual")?
let named (name: string) (text: string) =
    let wanted = StoryArc.nameWords name
    let words = StoryArc.nameWords text

    not wanted.IsEmpty
    && words |> List.windowed wanted.Length |> List.exists (fun window -> window = wanted)

/// What the arc made that the players do not know yet: no page's words name it (`writing`: the words of a page being
/// written and not stored yet, "" if none), and for a place, the party has never been there.
let unrevealed (pages: Page list) (writing: string) : Set<EntityRef> =
    let narrations = writing :: (pages |> List.map _.Narration)
    let visited = pages |> Seq.collect _.Events |> Evolve.visited

    arcMade pages
    |> List.filter (fun (entity, name) ->
        let seen =
            match entity with
            | EntityRef.Location place -> visited.Contains place
            | _ -> false

        not seen && not (narrations |> List.exists (named name)))
    |> List.map fst
    |> Set.ofList

let private hidden (tags: Set<string>) = Set.add "hidden" tags

/// The world as the players may see it, with the words of a page being written (`writing`; "" if none): what the arc
/// made and no page named is tagged hidden, as are the ways to such places, so every reader that skips hidden things
/// skips it too. Only to read choices and names from: never fold or decide against it.
let worldWith (pages: Page list) (writing: string) (world: World) : World =
    let unknown = unrevealed pages writing

    if unknown.IsEmpty then
        world
    else
        { world with
            Characters =
                world.Characters
                |> Map.map (fun id character ->
                    if unknown.Contains(EntityRef.Character id) then
                        { character with
                            Tags = hidden character.Tags }
                    else
                        character)
            Items =
                world.Items
                |> Map.map (fun id item ->
                    if unknown.Contains(EntityRef.Item id) then { item with Tags = hidden item.Tags } else item)
            Locations =
                world.Locations
                |> Map.map (fun _ location ->
                    { location with
                        Exits =
                            location.Exits
                            |> List.map (fun exit ->
                                if unknown.Contains(EntityRef.Location exit.To) then
                                    { exit with Tags = hidden exit.Tags }
                                else
                                    exit) }) }

/// The world after `pages` as the players may see it (`worldWith` with no page being written).
let world (pages: Page list) (world: World) = worldWith pages "" world

/// The people with the party whom the players can see: present (World.present), the party itself always (as
/// Ask.visible: a member hiding is still theirs), anyone else not hidden.
let present (world: World) =
    World.present world
    |> List.filter (fun character -> List.contains character.Id world.Party || not (character.Tags.Contains "hidden"))
