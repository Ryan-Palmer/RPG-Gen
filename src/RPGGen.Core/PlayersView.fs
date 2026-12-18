/// What the players may see of the world (#238): one rule for every players'-view reader (the quill's commands, the
/// asker, the book, the picture's cast), so a new reader cannot leak by default. Two layers: what is hidden in the world
/// itself (people and things tagged hidden, hidden exits; Commands and Ask.visible already skip those), and what the
/// DM's arc made (#211) that no page has named yet.
module RPGGen.Core.PlayersView

open System.Text.RegularExpressions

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
let private arcMadeOn (page: Page) =
    let opening =
        if page.Number <> 0 then
            []
        else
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

            afterDraft |> List.choose created |> List.filter (fun (entity, _) -> bound.Contains entity)

    opening @ (page.Arced |> Option.defaultValue [] |> List.choose created)

let private arcMade (pages: Page list) = pages |> List.collect arcMadeOn

/// Is `event` one of page `page`'s own events that makes something for the DM's arc (the opening's people)? The DM
/// screen shows it only behind its spoiler toggle.
let makesForArc (page: Page) (event: Event) =
    match created event with
    | Some(entity, _) -> arcMadeOn page |> List.exists (fun (made, _) -> made = entity)
    | None -> false

/// Does `text` name `name`: one of its identifying words (Cues.namingWords) as a whole word, written as the name writes
/// it? "Wenna" or "Saltgrave" names Wenna Saltgrave, "the Salt Ledger" the ledger; "a common seal" does not name the
/// Brass Seal (Illustrate's shot rule takes a name's last word in any case, but a thing's or a place's last word is
/// often a common noun), nor "Ann" "annual".
let named (name: string) (text: string) =
    Cues.namingWords name
    |> List.exists (fun word -> Regex.IsMatch(text, Cues.boundedPattern "A-Za-z0-9" word))

/// The words a page puts before the players: its narration, its margin summary (the journal), its picture's shot (the
/// picture's prompt) and the answers given at the table while it was the latest page.
let private shown (page: Page) =
    page.Narration :: page.Summary :: (page.Shot |> Option.map _.Shot |> Option.toList)
    @ (page.Asides |> Option.defaultValue [] |> List.map _.Answer)

/// Is the item in a party member's hands, or in something that is (a pack, a chest they carry)?
[<TailCall>]
let rec private held (world: World) (seen: Set<ItemId>) (id: ItemId) =
    match world.Items.TryFind id |> Option.map _.Holder with
    | Some(HeldBy holder) -> List.contains holder world.Party
    | Some(InContainer container) when not (seen.Contains container) -> held world (seen.Add id) container
    | _ -> false

/// What the arc made that the players do not know yet: no page's words name it (`writing`: the words of a page being
/// written and not stored yet, "" if none), it is not in the party or in their hands (`world`), and for a place, the
/// party has never been there.
let unrevealed (pages: Page list) (writing: string) (world: World) : Set<EntityRef> =
    let texts = writing :: (pages |> List.collect shown)
    let visited = pages |> Seq.collect _.Events |> Evolve.visited

    arcMade pages
    |> List.filter (fun (entity, name) ->
        let seen =
            match entity with
            | EntityRef.Location place -> visited.Contains place
            | EntityRef.Character id -> List.contains id world.Party
            | EntityRef.Item id -> held world Set.empty id
            | EntityRef.Quest _ -> false

        not seen && not (texts |> List.exists (named name)))
    |> List.map fst
    |> Set.ofList

let private hidden (tags: Set<string>) = Set.add "hidden" tags

/// The world as the players may see it, with the words of a page being written (`writing`; "" if none): what the arc
/// made and no page named is tagged hidden, as are the ways to such places, so every reader that skips hidden things
/// skips it too. Only to read choices and names from: never fold or decide against it.
let worldWith (pages: Page list) (writing: string) (world: World) : World =
    let unknown = unrevealed pages writing world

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
