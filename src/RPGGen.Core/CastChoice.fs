/// A cast the Interpreter missed (#333, docs/design/plain-casts.md): which acts the cast question is asked about, and
/// what its answer makes of one. A wrong cast costs a slot and an honest act, so any doubt leaves the act as it was.
module RPGGen.Core.CastChoice

/// The acts a missed cast is written as, and nothing else, since the cast takes the act's place and its roll goes:
/// - an act with no roll, unless code would read it as drinking a potion;
/// - an easy Religion or Arcana check, or Medicine when the spell heals (never a check to stabilise otherwise);
/// - an attack, when the spell harms ("casts hunter's mark and shoots" stays the shot).
let canBeCast (world: World) (spell: Spells.SpellData) (action: PlannedAction) =
    match action.Kind with
    | NoRoll _ -> spell.Effect.IsHealing || (Rulings.drinkAsked world action).IsNone
    | Check(_, SkillCheck(Religion | Arcana), (VeryEasy | Easy), _, _) -> true
    | Check(_, SkillCheck Medicine, (VeryEasy | Easy), _, _) -> spell.Effect.IsHealing
    | Attack _ -> Spells.harms spell
    | _ -> false

/// The spells to ask about, each with the member who may be casting it: they know it, the player's words name it outside
/// quotes, they do not hold it already, none of their acts casts it, and one of their acts could be it (`canBeCast`).
let missedCasts (world: World) (input: string) (actions: PlannedAction list) =
    let named = Spellcasting.namedSpells (Cues.outsideQuotes input)

    let missedBy (id: CharacterId) =
        let own = actions |> List.filter (fun action -> action.Actor = id)

        match world.Characters.TryFind id with
        | Some({ Spells = Some known } as actor) when List.contains id world.Party ->
            Set.intersect named known
            |> Set.toList
            |> List.choose Spells.tryFind
            |> List.filter (fun spell ->
                let isHeld = actor.Concentration |> Option.exists (fun held -> held.Spell = spell.Key)

                let isCast =
                    own
                    |> List.exists (fun action ->
                        match action.Kind with
                        | Cast(cast, _) -> Id.spell cast = spell.Key
                        | _ -> false)

                not isHeld && not isCast && own |> List.exists (canBeCast world spell))
            |> List.map (fun spell -> id, spell)
        | _ -> []

    actions |> List.map _.Actor |> List.distinct |> List.collect missedBy

/// The act as a `Cast` of the spell on these people. It stays as it was for:
/// - healing aimed at nobody here, which the rules would refuse;
/// - harm to someone not hostile whom neither the player's words nor the act name, or to anyone the named-target check
///   refuses ("fire bolt at the wolf", with no wolf here; `story` is the slice that check reads);
/// - a spell that only gives a condition (Sleep), aimed at a companion or a friend: the rules would refuse it or make
///   them hostile;
/// - an attack on a foe, unless the cast is on a foe.
let settle
    (world: World)
    (story: string)
    (input: string)
    (spell: Spells.SpellData)
    (targets: CharacterId list)
    (action: PlannedAction)
    =
    let people = targets |> List.distinct |> List.choose world.Characters.TryFind
    let isFoe (person: Character) = person.Attitude = Hostile && person.Life <> Dead

    let isUnnamed (person: Character) =
        person.Attitude <> Hostile
        && not (Cues.namesSomeone person.Name (Id.character person.Id) $"{input} {action.Intent}")

    let isFriend (person: Character) =
        person.Kind = PlayerCharacter || List.contains person.Id world.Party || person.Attitude = Friendly

    let givesOnlyCondition =
        match spell.Effect with
        | Spells.ForcedSave { Damage = None } -> true
        | _ -> false

    let losesAttack =
        match action.Kind with
        | Attack(target, _) ->
            world.Characters.TryFind target |> Option.exists isFoe && not (people |> List.exists isFoe)
        | _ -> false

    let isDoubtful =
        (spell.Effect.IsHealing && people.IsEmpty)
        || losesAttack
        || (givesOnlyCondition && people |> List.exists isFriend)
        || (Spells.harms spell
            && people
               |> List.exists (fun person -> isUnnamed person || (Targets.refusal world story input person.Id).IsSome))

    if isDoubtful then
        action
    else
        let caster = world.Characters[action.Actor].Name
        let aimed = if people.IsEmpty then "" else " on " + String.concat " and " (people |> List.map _.Name)

        { action with
            Intent = $"{caster} casts {spell.Name}{aimed}: {action.Intent}"
            Kind = Cast(SpellId spell.Key, people |> List.map _.Id) }
