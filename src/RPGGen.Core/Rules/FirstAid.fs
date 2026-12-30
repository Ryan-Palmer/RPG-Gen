/// First aid heals nobody, and no hero is well again by saying so (#587). SRD 5.2.1: a Medicine check stabilises a dying creature and gives no hit points back, and a
/// rest gives them by itself. The Resolver still writes a `Heal` for either.
module RPGGen.Core.FirstAid

open System.Text.RegularExpressions

/// What gives hit points back at once: potions, salves, magic, good food, in the `Heal`'s reason or the player's words. A word too
/// many here only lets a heal stand.
let private source =
    Regex(
        @"\b(potions?|elixirs?|draughts?|tonics?|vials?|flasks?|salves?|balms?|ointments?|poultices?|herbs?|herbal|magic\w*|spells?|enchant\w*|divin\w*|holy|sacred|bless\w*|prayers?|prays?|miracles?|lay\w* on hands|goodberr\w+|healers?|priests?|priestess\w*|clerics?|druids?|second wind|stews?|broths?|soups?|meals?|food|ales?|wine|brandy|honey|(healing|sacred|warm|hot) (springs?|waters?|light)|fountains?|shrines?|altars?|relics?|amulets?|unicorns?|angels?|fey|fairy|fairies|spirits?|gods?|goddess|gifts?)\b",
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

/// Why this `Heal` is refused. `tended`: the wound was only tended on this page, or slept off. `isHero`: it is a member's.
/// `byHealer`: the player names somebody outside the party, whose care may heal (paid care, #250).
let refusal (tended: bool) (isHero: bool) (byHealer: bool) (said: string) (reason: string) =
    let hasSource =
        source.IsMatch reason || source.IsMatch said || Spellcasting.namesHealing $"{reason} {said}"

    if hasSource || (byHealer && not tended) then
        None
    elif tended then
        Some
            "tending a wound steadies the dying and gives no hit points back, and a rest has already given its own; leave the Heal out"
    elif isHero then
        Some
            "nothing on this page heals them: hit points come back by a rest, a potion, a salve, magic or a healer's care, not by a bandage, a breath or the will; leave the Heal out"
    else
        None
