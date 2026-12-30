/// First aid heals nobody (#587). SRD 5.2.1: a Medicine check stabilises a dying creature and gives no hit points back, and a
/// rest gives them by itself. The Resolver still writes a `Heal` for either.
module RPGGen.Core.FirstAid

open System.Text.RegularExpressions

/// What gives hit points back at once: potions, salves and magic, in the `Heal`'s reason or the player's words. A word too
/// many here only lets a heal stand.
let private source =
    Regex(
        @"\b(potions?|elixirs?|draughts?|tonics?|vials?|flasks?|salves?|balms?|ointments?|poultices?|herbs?|herbal|magic\w*|spells?|enchant\w*|divin\w*|holy|sacred|bless\w*|prayers?|prays?|miracles?|lay\w* on hands|goodberr\w+|healers?|priests?|priestess\w*|clerics?|druids?)\b",
        RegexOptions.IgnoreCase ||| RegexOptions.CultureInvariant
    )

/// A member won a Medicine check on the page, or the party rested.
let isTended (party: CharacterId list) (played: (PlannedAction * RollResult list) list) =
    played
    |> List.exists (fun (action, rolls) ->
        action.Kind.IsTakeRest
        || rolls
           |> List.exists (function
               | Checked(actor, SkillCheck Medicine, _, _, true) -> List.contains actor party
               | _ -> false))

/// A wound that a hero only dresses, or a body that mends of itself, by the `Heal`'s own reason.
let private dressing =
    Regex(
        @"\b(cloths?|bandag\w*|bind(s|ing)?|bound|wrap\w*|dress(ed|es|ing)|stitch\w*|sew\w*|tourniquet|self-tend\w*|tend(s|ed|ing)?|first aid|field medicine|natural\w*|breath\w*|focus\w*)\b",
        RegexOptions.IgnoreCase ||| RegexOptions.CultureInvariant
    )

/// Why a `Heal` with this reason is refused where the wound was only tended. `byHealer`: the reason names somebody outside the
/// party, whose care may heal (paid care, #250).
let refusal (tended: bool) (byHealer: bool) (said: string) (reason: string) =
    if
        (tended || (dressing.IsMatch reason && not byHealer))
        && not (source.IsMatch reason || source.IsMatch said || Spellcasting.namesHealing $"{reason} {said}")
    then
        Some
            "tending a wound steadies the dying and gives no hit points back, and a rest has already given its own; leave the Heal out"
    else
        None
