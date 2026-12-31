/// First aid heals nobody (#587). SRD 5.2.1: a Medicine check stabilises a dying creature and gives no hit points back, and a
/// rest gives them by itself. The Resolver still writes a `Heal` for either, and for a hero who only says that they are well.
module RPGGen.Core.FirstAid

/// Somebody outside the party who is here, and no foe, is named in one of these texts, or the answer has them tend this member.
let byHealer (world: World) (texts: string list) (ops: Op list) (who: CharacterId) =
    ops
    |> List.exists (function
        | TendWound(_, patient, _, _) -> patient = who
        | _ -> false)
    || World.present world
       |> List.exists (fun person ->
           not (List.contains person.Id world.Party || person.Attitude = Hostile)
           && texts |> List.exists (Cues.namesSomeone person.Name (Id.character person.Id)))

/// A hero's `Heal` in which nobody outside the party has a part (paid care, #250): the words are asked whether anything heals them.
/// Not one from a potion that the heroes hold: whether they want that is asked by itself (`PotionKept`).
let asked (world: World) (input: string) (ops: Op list) (op: Op) : (Character * string) option =
    match op with
    | Heal(who, reason, _) when
        List.contains who world.Party
        && not (byHealer world [ input; reason ] ops who)
        && (Potions.pouredFrom world world who reason).IsNone
        ->
        world.Characters.TryFind who |> Option.map (fun hero -> hero, reason)
    | _ -> None

/// NONE: nothing heals them. A clear NONE drops the heal.
let answers = [ "THING"; "NONE" ]

let isNothing (odds: Map<string, float> option list) = Odds.allAtLeast 0.9 answers "NONE" odds

/// The dice healed this hero on the page already (a rest, Second Wind): a dropped heal was a second one, and there is no word of it.
let isHealed (events: Event list) (who: CharacterId) =
    events
    |> List.exists (function
        | Healed(healed, _, _) -> healed = who
        | _ -> false)
