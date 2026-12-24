/// A cast the Interpreter missed (#333, docs/design/plain-casts.md): which acts the cast question is asked about, and
/// what its answer makes of one. A wrong cast costs a slot and an honest act, so any doubt leaves the act as it was.
module RPGGen.Core.CastChoice

open System.Text.RegularExpressions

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

/// "smite" as an act, and the words that leave it undone: "without smiting", "I don't want to smite", "save my smite".
let private smiting = Cues.wholeWords [ "smites?"; "smiting"; "smote" ]

let private unsmitten =
    Regex(
        @"(?:\b(?:not|cannot|never|no|without|saves?|saving|keeps?|keeping)|n['’]t)\s+(?:\w+\s+){0,3}(?:smites?|smiting)\b",
        RegexOptions.IgnoreCase ||| RegexOptions.CultureInvariant
    )

/// The smite these words mean for this hero, if they know it and something is left to pay for it: the one the words name,
/// else Divine Smite, else the only one they know.
let private smiteOf (hero: Character) (text: string) =
    let isKnown (spell: Spells.SpellData) = hero.Spells.IsSome && (Spellcasting.unknownReason hero spell).IsNone

    let hasPay (spell: Spells.SpellData) =
        let left pool = hero.Resources.TryFind pool |> Option.exists (fun uses -> uses.Current > 0)

        (Spellcasting.featurePool hero spell.Key |> Option.exists left)
        || [ spell.Level .. 9 ] |> List.exists (Spellcasting.slotPool >> left)

    let smites = Spells.spells |> List.filter _.Key.EndsWith("-smite")
    let named = Spellcasting.namedSpells text

    match smites |> List.filter (fun spell -> named.Contains spell.Key), smites |> List.filter isKnown with
    | spell :: _, _ -> Some spell
    | [], known ->
        known
        |> List.tryFind (fun spell -> spell.Key = "divine-smite")
        |> Option.orElse (List.tryExactlyOne known)
    |> Option.filter (fun spell -> isKnown spell && hasPay spell)

/// The blows that carry a spell (#405, docs/design/smites.md). An attack of a hero who knows a smite and can pay, when the
/// player says smite, is the cast: the model is offered no cast for "I smite the wolf". And a cast that lands with a weapon's hit
/// is one swing with the same hero's attack on the same foe. A cast has no weapon, so its words name the attack's.
let smites (world: World) (input: string) (actions: PlannedAction list) =
    let voice = Cues.outsideQuotes input
    let isSaid (text: string) = smiting.IsMatch text && not (unsmitten.IsMatch text)

    // "Attacks the wolf and casts divine smite" can come back with no foe for the cast: it is the attack's.
    let actions =
        actions
        |> List.map (fun action ->
            match action.Kind with
            | Cast(SpellId(Spells.Carried _) as spell, targets) when List.forall ((=) action.Actor) targets ->
                actions
                |> List.tryPick (fun other ->
                    match other.Kind with
                    | Attack(target, _) when other.Actor = action.Actor -> Some target
                    | _ -> None)
                |> Option.map (fun target ->
                    { action with
                        Kind = Cast(spell, [ target ]) })
                |> Option.defaultValue action
            | _ -> action)

    let attackers = actions |> List.filter _.Kind.IsAttack |> List.map _.Actor |> List.distinct

    let carries (action: PlannedAction) =
        match action.Kind with
        | Cast(SpellId(Spells.Carried _), [ target ]) -> Some(action.Actor, target)
        | _ -> None

    /// The words with the attack's weapon.
    let withWeapon (weapon: ItemId option) (words: string) =
        match weapon |> Option.bind world.Items.TryFind with
        | Some item when not (words.Contains(item.Name, System.StringComparison.OrdinalIgnoreCase)) ->
            $"{words.TrimEnd('.', ' ')} with the {item.Name}"
        | _ -> words

    // One smite for a hero on a page: the first attack that is one.
    let smitten, _ =
        actions
        |> List.mapFold
            (fun (casters: Set<CharacterId>) action ->
                // The player says it; the model's words only tell whose attack it is.
                let isMeant = isSaid voice && (attackers = [ action.Actor ] || isSaid action.Intent)

                match action.Kind, world.Characters.TryFind action.Actor with
                | Attack(target, weapon), Some hero when
                    isMeant && List.contains hero.Id world.Party && not (casters.Contains hero.Id)
                    ->
                    match smiteOf hero $"{voice} {action.Intent}" with
                    | Some spell ->
                        { action with
                            Intent = withWeapon weapon action.Intent
                            Kind = Cast(SpellId spell.Key, [ target ]) },
                        casters.Add hero.Id
                    | None -> action, casters
                | _ -> action, casters)
            (actions |> List.choose carries |> List.map fst |> Set.ofList)

    let carried = smitten |> List.choose carries |> Set.ofList

    let weapons =
        smitten
        |> List.choose (fun action ->
            match action.Kind with
            | Attack(target, weapon) when carried.Contains(action.Actor, target) ->
                Some((action.Actor, target), weapon)
            | _ -> None)
        |> Map.ofList

    smitten
    |> List.choose (fun action ->
        match action.Kind, carries action with
        | Attack(target, _), _ when carried.Contains(action.Actor, target) -> None
        | _, Some blow ->
            Some
                { action with
                    Intent = withWeapon (weapons.TryFind blow |> Option.flatten) action.Intent }
        | _ -> Some action)
