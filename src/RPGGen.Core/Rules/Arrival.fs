/// When an event that waits at a place must go on waiting (#469, docs/design/event-given-once.md).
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

/// A fight, a danger in play, or a hero down: no event is put on top of it. A danger is in play while it can still go on
/// (`Dangers.live`, with the last of `pages` stored): the notebook keeps one that is over, and its stage does not move on
/// round pages.
let busy (pages: Page list) (world: World) : bool =
    world.Combat.IsSome
    || (Dangers.live pages world).IsSome
    || world.Party
       |> List.choose world.Characters.TryFind
       |> List.exists (fun character -> character.Life <> Dead && not (Sheet.canAct character))

/// Leaving, fighting, fleeing, danger and rest make it wait, and so does anything that needs a page of its own: an answer
/// to what was asked, an ask to join, somebody in the way, a job's holder spoken to, a truth just earned, a complication
/// due. Talk and the party's own acts do not: they are answered first. `world`: after the page's dice; `number`: the
/// page's.
let waits
    (pages: Page list)
    (world: World)
    (events: Event list)
    (actions: PlannedAction list)
    (number: int)
    (moment: Moment)
    : bool =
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
    || (Dangers.live pages world).IsSome
    || world.Notebook.Pending |> List.exists _.IsComplication
    || world.Notebook.Secrets |> List.exists (fun secret -> secret.EarnedOn = Some(number - 1))
    || events |> List.exists _.IsPartyMoved
    || actions |> List.exists departs
    || moment.Offered |> List.exists holderSpokenTo
