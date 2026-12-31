/// The no-magic question (#129, docs/design/no-magic-question.md): "Can a person do this without magic?", asked about
/// an ability or skill check in both option orders and read from the first word's odds. Code refuses the check when
/// both orders say only magic could do it. The question and its call are the Engine's; what is asked and the verdict
/// are here.
module RPGGen.Core.Mundane

/// The answer words, in the order the question offers them first.
let words = [ "YES"; "NO" ]

/// The share NO must hold in every order (of the YES+NO odds) for a refusal. Fixed before any run (the gate).
let private threshold = 0.8

let private anyCase =
    System.Text.RegularExpressions.RegexOptions.IgnoreCase
    ||| System.Text.RegularExpressions.RegexOptions.CultureInvariant

/// Words of looking about.
let private looking =
    System.Text.RegularExpressions.Regex(
        @"\b(?:look|peer|search|examin|scan|inspect|stud(?:y|ies)|watch|investigat|survey)\w*\b",
        anyCase
    )

/// Words that may ask for more than eyes and hands can do: with one of them the question is asked as before.
let private beyondLooking =
    System.Text.RegularExpressions.Regex(
        @"\b(?:magic|arcan|spell|enchant|divin|holy|unholy|sacred|aura|resonan|residue|sens(?:e|es|ing)\b|feel|mind|thought|spirit|soul|ghost|rune|ritual|pray|bless|cast|conjur|summon|ward|energ|power|future|past\b|memor|dead|invisib|scry|glow|vision|supernatural|curse|happen|through)\w*",
        anyCase
    )

/// A look for signs of magic: "examine the water for magical traces", "sense any lingering divine or unholy presence".
let private forTraces =
    System.Text.RegularExpressions.Regex(
        @"\b(?:look|peer|search|examin|scan|inspect|study|investigat|survey|sens|detect)\w*\b.*\b(?:magic(?:al)?|arcane|divine|holy|unholy|spiritual|supernatural)\s+(?:traces?|residues?|signs?|presences?|influences?|signatures?|remnants?)\b",
        anyCase
    )

/// The player only looks about, and the reading gave the look a magical purpose that they did not write (#590): "peer into
/// the dark water" read as "examine the water for magical traces". Such a look is never refused.
let isPlainLook (input: string) (intent: string) =
    looking.IsMatch input && not (beyondLooking.IsMatch input) && forTraces.IsMatch intent

/// The question is asked about this action: an ability or skill check (not a save), when the player's words cast no
/// SRD spell by its full name (Spellcasting.namesACast). Nor when the act could be the cast of a spell the actor knows
/// whose name alone offers none (`Spellcasting.everydayNames`, #404: "uses Entangle"): that is the cast question's. Nor of a plain look (`isPlainLook`). Never a Cast, an Attack, a feature, a rest, NoRoll or a refusal.
let asked (world: World) (input: string) (action: PlannedAction) =
    let mayBeCast =
        lazy
            (world.Characters.TryFind action.Actor
             |> Option.bind _.Spells
             |> Option.defaultValue Set.empty
             |> Set.intersect Spellcasting.everydayNames
             |> Set.intersect (Spellcasting.namedSpells (Cues.outsideQuotes input))
             |> Seq.choose Spells.tryFind
             |> Seq.exists (fun spell -> CastChoice.canBeCast world input spell action))

    match action.Kind with
    | AbilityOrSkillCheck _ ->
        not (Spellcasting.namesACast input) && not mayBeCast.Value && not (isPlainLook input action.Intent)
    | _ -> false

/// Both orders say only magic could do it. False on any missing odds, too little mass or a split.
let needsMagic (odds: Map<string, float> option list) = Odds.allAtLeast threshold words "NO" odds

/// The reason shown for a refusal.
let private refusal (actor: string) = $"only magic could do that, and {actor} casts no spell for it"

/// Refused for this and nothing else.
let isRefusal (reason: string) = reason.StartsWith "only magic could do that"

/// The action after its answer: Impossible when it needs magic, otherwise as it was. `actorName` names the actor.
let settle (actorName: string) (action: PlannedAction) (odds: Map<string, float> option list) =
    if needsMagic odds then
        { action with
            Kind = Impossible(refusal actorName) }
    else
        action
