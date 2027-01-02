/// The spells cast on a page, and what each looks like (#670): what the Narrator and the painter's brief are given, so
/// that a spell is seen as it is. Read from the page's orders and dice alone, which a saved page keeps, so that a picture
/// painted later is told the same.
module RPGGen.Core.CastsSeen

/// Whether a refusal says that this spell was not cast (`no <name> is cast: ...`).
let private refusesSpell (spell: Spells.SpellData) (reason: string) = reason.StartsWith $"no {spell.Name} is cast"

/// A refusal that names no spell and may be about any of the actor's orders. One of a second act says nothing of the
/// actor's first order.
let private refusesAct (isFirst: bool) (reason: string) =
    not (Spells.spells |> List.exists (fun spell -> refusesSpell spell reason))
    && not (isFirst && (reason = CombatOrders.OneAction || reason = "one bonus action per round"))

/// Whether this order's spell was cast, by the page's dice. Where they leave a doubt it was not: a spell that is not told
/// of costs less than one that the page shows and nobody cast.
let private wasCast (rolls: RollResult list) (isFirst: bool) (actor: CharacterId) (spell: Spells.SpellData) =
    // A spell that lands with a weapon's hit is named in that attack's roll, and only when it landed (#405).
    let landed () =
        rolls
        |> List.exists (function
            | Attacked(who, _, weapon, _, _, _, _, _) -> who = actor && weapon.EndsWith $" and {spell.Name}"
            | _ -> false)

    let stopped =
        rolls
        |> List.exists (function
            | Skipped(who, _) -> who = actor
            | Refused(who, reason) -> who = actor && (refusesSpell spell reason || refusesAct isFirst reason)
            | _ -> false)

    match spell.Effect with
    | Spells.OnHit _ -> landed ()
    | _ -> not rolls.IsEmpty && not stopped

/// Each spell cast on a page, once, in the order of the orders. `actions` and `rolls`: the page's.
let onPage (actions: PlannedAction list) (rolls: RollResult list) : Spells.SpellData list =
    actions
    |> List.indexed
    |> List.choose (fun (index, action) ->
        let isFirst = actions |> List.findIndex (fun other -> other.Actor = action.Actor) = index

        match action.Kind with
        | Cast(spell, _) -> Spells.tryFind (Id.spell spell) |> Option.filter (wasCast rolls isFirst action.Actor)
        | _ -> None)
    |> List.distinctBy _.Key

/// The lines that the Narrator and the painter's brief are given for these spells; empty when there are none.
let note (spells: Spells.SpellData list) : string =
    let lines =
        spells
        |> List.choose (fun spell ->
            Spells.looks.TryFind spell.Key |> Option.map (fun look -> $"{spell.Name} looks so: {look}"))

    match lines with
    | [] -> ""
    | [ one ] -> $"{one} Show it, in words of your own; the player's own words for how it looks come first."
    | _ ->
        String.concat
            "\n"
            (lines @ [ "Show them, in words of your own; the player's own words for how they look come first." ])
