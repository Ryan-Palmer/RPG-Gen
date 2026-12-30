/// First aid heals nobody (#587). SRD 5.2.1: a Medicine check stabilises a dying creature and gives no hit points back, and a
/// rest gives them by itself. The Resolver still writes a `Heal` for either, and for a hero who only says that they are well.
module RPGGen.Core.FirstAid

open System.Text.RegularExpressions

/// What gives hit points back at once: potions, salves and magic, in the `Heal`'s reason or the player's words. A word too
/// many here only lets a heal stand.
let private source =
    Regex(
        @"\b(potions?|elixirs?|draughts?|tonics?|vials?|flasks?|salves?|balms?|ointments?|poultices?|herbs?|herbal|magic\w*|spells?|enchant\w*|divin\w*|holy|sacred|bless\w*|prayers?|prays?|miracles?|lay\w* on hands|goodberr\w+)\b",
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

/// Why a `Heal` with this reason is refused on a page whose wounds were only tended (`isTended`). `byHealer`: somebody outside the
/// party has a part in it (paid care, #250).
let refusal (tended: bool) (byHealer: bool) (said: string) (reason: string) =
    if
        tended
        && not (
            byHealer
            || source.IsMatch reason
            || source.IsMatch said
            || Spellcasting.namesHealing $"{reason} {said}"
        )
    then
        Some
            "tending a wound steadies the dying and gives no hit points back, and a rest has already given its own; leave the Heal out"
    else
        None

/// Somebody outside the party who is here is named in one of these texts, or the answer has them tend this member.
let byHealer (world: World) (texts: string list) (ops: Op list) (who: CharacterId) =
    ops
    |> List.exists (function
        | TendWound(_, patient, _, _) -> patient = who
        | _ -> false)
    || World.present world
       |> List.exists (fun person ->
           not (List.contains person.Id world.Party)
           && texts |> List.exists (Cues.namesSomeone person.Name (Id.character person.Id)))

/// A hero's `Heal` that no act of the page explains by the log: the words are asked whether anything heals them.
let asked (world: World) (input: string) (ops: Op list) (op: Op) : (Character * string) option =
    match op with
    | Heal(who, reason, _) when List.contains who world.Party && not (byHealer world [ input; reason ] ops who) ->
        world.Characters.TryFind who |> Option.map (fun hero -> hero, reason)
    | _ -> None

/// NONE: nothing heals them. A clear NONE drops the heal.
let answers = [ "THING"; "NONE" ]

let isNothing (odds: Map<string, float> option list) = Odds.allAtLeast 0.9 answers "NONE" odds
