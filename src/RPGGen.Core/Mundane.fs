/// The no-magic question (#129, docs/design/no-magic-question.md): "Can a person do this without magic?", asked about
/// an ability or skill check in both option orders and read from the first word's odds. Code refuses the check when
/// both orders say only magic could do it. The question and its call are the Engine's; what is asked and the verdict
/// are here.
module RPGGen.Core.Mundane

/// The answer words, in the order the question offers them first.
let words = [ "YES"; "NO" ]

/// The share NO must hold in every order (of the YES+NO odds) for a refusal. Fixed before any run (the gate).
let private threshold = 0.8

/// The question is asked about this action: an ability or skill check (not a save), when the player's words cast no
/// SRD spell by its full name (Spellcasting.namesACast). Nor when the act could be the cast of a spell the actor knows
/// whose name alone offers none (`Spellcasting.everydayNames`, #404: "uses Entangle"): "has no spell for it" would be
/// false. Never a Cast, an Attack, a feature, a rest, NoRoll or a refusal.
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
    | AbilityOrSkillCheck _ -> not (Spellcasting.namesACast input) && not mayBeCast.Value
    | _ -> false

/// Both orders say only magic could do it. False on any missing odds, too little mass or a split.
let needsMagic (odds: Map<string, float> option list) = Odds.allAtLeast threshold words "NO" odds

/// Both orders say that a person could do it without magic (#590), asked of the player's own line after a no to one of its
/// acts: the magic was the Interpreter's word, not the player's. Unsure keeps the refusal.
let needsNone (odds: Map<string, float> option list) = Odds.allAtLeast threshold words "YES" odds

/// The reason shown for a refusal.
let private refusal (actor: string) = $"only magic could do that, and {actor} has no spell for it"

/// The action after its answer: Impossible when it needs magic, otherwise as it was. `actorName` names the actor.
let settle (actorName: string) (action: PlannedAction) (odds: Map<string, float> option list) =
    if needsMagic odds then
        { action with
            Kind = Impossible(refusal actorName) }
    else
        action
