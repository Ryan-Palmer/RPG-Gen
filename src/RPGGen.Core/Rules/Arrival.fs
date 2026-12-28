/// When an event that waits at a place must go on waiting (#469, docs/design/event-given-once.md), and for how long it
/// may (#288, docs/design/act-holds.md).
module RPGGen.Core.Arrival

/// What the resolver step knows of the page beside its actions and events.
type Moment =
    {
        /// Somebody was asked for something, and answers on this page.
        Answered: bool
        /// Somebody is asked to join the party.
        Joining: bool
        /// Somebody stands in the party's way at a job's place.
        InTheWay: bool
        /// Who may answer what the party says.
        SpokenTo: CharacterId list
        /// The jobs in this page's note.
        Offered: Hook list
        /// The words ask somebody for a truth the party has earned.
        Asked: bool
    }

/// Held already (#288): the last page began here too, with this beat waiting and allowed, and did not tell it. `before`:
/// the world before that page; `now`: after it. Leaving begins the count again.
let held (before: World) (now: World) (beat: Beat) : bool =
    before.PartyLocation = now.PartyLocation
    && StoryArc.atParty before |> List.exists (fun other -> other.Key = beat.Key)

/// A fight, a danger in play, or a hero down: no event is put on top of it.
let busy (world: World) : bool =
    world.Combat.IsSome
    || world.Notebook.Danger.IsSome
    || world.Party
       |> List.choose world.Characters.TryFind
       |> List.exists (fun character -> character.Life <> Dead && not (Sheet.canAct character))

/// What holds even an event that was held already (#288): leaving, fighting, fleeing, danger, a hero down and rest. Every
/// other hold gives way to it.
let stops (world: World) (events: Event list) (actions: PlannedAction list) : bool =
    let departs (action: PlannedAction) =
        match action.Kind with
        | TakeRest _
        | Attack _
        | Flee _ -> true
        | _ -> false

    busy world || events |> List.exists _.IsPartyMoved || actions |> List.exists departs

/// Leaving, fighting, fleeing, danger and rest make it wait, and so does anything that needs a page of its own: an answer
/// to what was asked, an ask to join, somebody in the way, a job's holder spoken to, a truth just earned, a complication
/// due. Talk and the party's own acts do not: they are answered first. `world`: after the page's dice; `number`: the
/// page's.
let waits (world: World) (events: Event list) (actions: PlannedAction list) (number: int) (moment: Moment) : bool =
    let departs (action: PlannedAction) =
        match action.Kind with
        | TakeRest _
        | Attack _
        | Flee _ -> true
        | _ -> false

    let holderSpokenTo (hook: Hook) =
        match hook.Holder with
        | ContactPerson id -> List.contains id moment.SpokenTo
        | ContactPlace _ -> false

    moment.Answered
    || moment.Joining
    || moment.Asked
    || moment.InTheWay
    || world.Combat.IsSome
    || world.Notebook.Danger.IsSome
    || world.Notebook.Pending |> List.exists _.IsComplication
    || world.Notebook.Secrets |> List.exists (fun secret -> secret.EarnedOn = Some(number - 1))
    || events |> List.exists _.IsPartyMoved
    || actions |> List.exists departs
    || moment.Offered |> List.exists holderSpokenTo
