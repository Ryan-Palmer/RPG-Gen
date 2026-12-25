/// What stands behind a `Heal` the Resolver writes for a hero (#530, docs/design/heals-by-words.md). A rest, a cast, a
/// class feature, a drunk potion and paid care heal by code; words alone heal nobody. A `Heal` stands on a hero's healing
/// potion that it names or the answer uses up, a won Medicine check, or somebody here who tends the hero for nothing, once a day.
module RPGGen.Core.Heals

/// What a page has to heal by, less what its `Heal`s so far have used.
type Sources =
    {
        /// Medicine checks that party members won on the page, each good for one hero.
        Rolls: int
        /// Everyone in the story before the page: nobody the answer itself makes comes to heal.
        Known: Set<CharacterId>
        /// Those who said no on the page, or whom a member failed to sway: they tend nobody.
        Unwilling: Set<CharacterId>
        /// The heroes tended for nothing, each with the day.
        Tended: Set<CharacterId * int>
        /// The heroes code has healed on the page (a rest, a cast): a `Heal` beside it tells the same healing again.
        Mended: Set<CharacterId>
        /// The heroes a `Heal` of this answer has healed: once on a page.
        Healed: Set<CharacterId>
        /// The potions that have healed somebody, one of a stack each time.
        Poured: ItemId list
        /// The answer's ops (`Decide` sets them): its `DestroyItem` of a potion, before the `Heal` or after, says what heals.
        Ops: Op list
    }

type Behind =
    | Potion of item: ItemId * size: HealSize
    | WonRoll
    | FreeCare of healer: CharacterId

let private dayOf (minutes: int) = minutes / 1440

/// Who tends a hero, by the reason of a `Heal`: somebody it names among these people.
let private tender (people: Character seq) (reason: string) =
    people |> Seq.tryFind (fun person -> Cues.namesSomeone person.Name (Id.character person.Id) reason)

let private medicineWon (party: CharacterId list) (rolls: RollResult list) =
    rolls
    |> List.filter (function
        | Checked(actor, SkillCheck Medicine, _, _, true) -> List.contains actor party
        | _ -> false)
    |> List.length

/// The heroes of a page's accepted `Heal`s with their reasons (`Requested` holds the rejected ops too).
let private accepted (page: Page) =
    (page.Requested, page.Rejected)
    ||> List.fold (fun left refused ->
        match left |> List.tryFindIndex ((=) refused.Op) with
        | Some index -> List.removeAt index left
        | None -> left)
    |> List.choose (function
        | Heal(who, reason, _) -> Some(who, reason)
        | _ -> None)

/// Whom somebody tended for nothing, and on which day, read from the saved pages: an accepted `Heal` whose reason names
/// somebody outside the party, on a page with no won Medicine check. `world`: the story after `pages`.
let private tended (world: World) (pages: Page list) =
    let others =
        world.Characters.Values
        |> Seq.filter (fun person -> not (List.contains person.Id world.Party))
        |> Seq.toList

    let passed (page: Page) =
        page.Events
        |> List.sumBy (function
            | TimeAdvanced minutes -> minutes
            | _ -> 0)

    let today = dayOf (World.minutes world.Clock)

    pages
    |> List.sortByDescending _.Number
    |> List.mapFold (fun clock page -> (clock, page), clock - passed page) (World.minutes world.Clock)
    |> fst
    |> List.takeWhile (fun (clock, _) -> dayOf clock = today)
    |> List.collect (fun (clock, page) ->
        if medicineWon world.Party page.Rolls > 0 then
            []
        else
            accepted page
            |> List.filter (snd >> tender others >> Option.isSome)
            |> List.map (fun (who, _) -> who, dayOf clock))
    |> Set.ofList

/// What this page has to heal by. `before`: the world before its mechanics; `pages`: the story so far; `denials`: what the
/// page said no to (None in a fight).
let ofPage
    (before: World)
    (pages: Page list)
    (rolls: RollResult list)
    (mechanics: Event list)
    (denials: Denials.Denials option)
    : Sources =
    let refused =
        denials
        |> Option.filter (_.Won >> not)
        |> Option.bind _.Answer
        |> Option.filter (_.Yes >> not)
        |> Option.map _.Ask.Person
        |> Option.toList
        |> Set.ofList

    { Rolls = medicineWon before.Party rolls
      Known = before.Characters.Keys |> Set.ofSeq
      Unwilling = denials |> Option.map _.FailedAgainst |> Option.defaultValue Set.empty |> Set.union refused
      Tended = tended before pages
      Mended =
        mechanics
        |> List.choose (function
            | Healed(who, _, _) -> Some who
            | _ -> None)
        |> Set.ofList
      Healed = Set.empty
      Poured = []
      Ops = [] }

/// What stands behind this `Heal` of a hero, or why nothing does. `start`: the world before the answer's first op.
let behind
    (sources: Sources)
    (start: World)
    (world: World)
    (hero: Character)
    (reason: string)
    : Result<Behind, string> =
    let potion =
        sources.Ops
        |> List.tryPick (function
            | DestroyItem(id, _) when not (List.contains id sources.Poured) ->
                let isHeld =
                    Denials.holderOf start Set.empty (Id.item id)
                    |> Option.exists (fun who -> List.contains who start.Party)

                start.Items.TryFind id
                |> Option.filter (fun item -> isHeld && not (item.Tags.Contains "destroyed"))
                |> Option.bind Potions.healing
                |> Option.map (fun size -> Potion(id, size))
            | _ -> None)
        // The `Heal` names a potion that a hero still holds, less those poured already: code uses it up (`Potions.poured`).
        |> Option.orElseWith (fun () ->
            let left =
                sources.Poured
                |> List.fold
                    (fun (world: World) id ->
                        world.Items.TryFind id
                        |> Option.map (fun item -> Evolve.fold world (Potions.useUp world item Potions.pouredReason))
                        |> Option.defaultValue world)
                    start

            Potions.pouredFrom start left hero.Id reason
            |> Option.map (fun (item, size) -> Potion(item.Id, size)))

    let healer =
        Care.healers world
        |> List.filter (fun person -> sources.Known.Contains person.Id && not (sources.Unwilling.Contains person.Id))
        |> fun people -> tender people reason

    let isTended = sources.Tended.Contains(hero.Id, dayOf (World.minutes world.Clock))

    match potion, healer with
    | _ when sources.Healed.Contains hero.Id -> Error $"{hero.Name} is healed on this page already; leave the Heal out"
    | Some potion, _ -> Ok potion
    | None, _ when sources.Rolls > 0 -> Ok WonRoll
    | None, Some healer when not isTended -> Ok(FreeCare healer.Id)
    | None, Some healer ->
        Error
            $"{hero.Name} was tended for nothing today already, so {healer.Name}'s care closes no wound before tomorrow, and the beat tells of none; leave the Heal out"
    | None, None ->
        Error
            $"nothing on this page heals {hero.Name}, so the beat tells of no healing: only a rest, a healing spell that is cast, a healing potion that a hero holds, named in the reason, a won Medicine check, or the care of someone here outside the party, named in the reason, heals a wound; leave the Heal out"

/// Whether a refusal says that nothing stood behind a `Heal`, for the count of them (`Nets`).
let isUnfounded (refused: Rejection) =
    refused.Op.IsHeal
    && refused.Errors |> List.exists (fun error -> error.StartsWith "nothing on this page heals")

/// The sources after this `Heal` of `who` has stood on `source`.
let spend (who: CharacterId) (day: GameTime) (source: Behind) (sources: Sources) =
    let sources =
        { sources with
            Healed = sources.Healed.Add who }

    match source with
    | Potion(item, _) ->
        { sources with
            Poured = item :: sources.Poured }
    | WonRoll ->
        { sources with
            Rolls = sources.Rolls - 1 }
    | FreeCare _ ->
        { sources with
            Tended = sources.Tended.Add(who, dayOf (World.minutes day)) }
