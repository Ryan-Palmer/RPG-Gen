/// A cast the Interpreter missed (#333, docs/design/plain-casts.md): which acts the cast question is asked about, and
/// what its answer makes of one. A wrong cast costs a slot and an honest act, so any doubt leaves the act as it was.
module RPGGen.Core.CastChoice

open System.Text.RegularExpressions

/// Who the player says acts.
type private Doer =
    /// "I", or nobody named.
    | Speaker
    | Member of CharacterId
    /// Someone else: "the priest smites", "while she smites".
    | Other

/// The player's words outside quotes, cut where another person starts to act, each with who acts in it. A member of the
/// party acts where their name starts a clause or stands just before "smites"; anyone else only just before "smites".
let private told (world: World) (input: string) =
    let positions (pattern: string) (text: string) =
        Regex.Matches(text, pattern, RegexOptions.IgnoreCase ||| RegexOptions.CultureInvariant)
        |> Seq.map _.Index
        |> List.ofSeq

    let smites = @"\s+(?:(?!(?:and|then|but)\b)\w+\s+)?(?:smites?|smote)\b"

    let starts (sentence: string) =
        [ for character in world.Characters.Values do
              let isMember = List.contains character.Id world.Party

              for name in Cues.namingWords character.Name do
                  let name = Regex.Escape name
                  let who = if isMember then Member character.Id else Other

                  for at in positions $@"\b{name}{smites}" sentence do
                      at, who

                  if isMember then
                      for at in positions $@"(?:^\s*|,\s*|\b(?:and|then|but|while|as)\s+){name}\b(?!['’])" sentence do
                          at, who
          for at in positions @"\bI\b" sentence do
              at, Speaker
          for at in positions @"\b(?:the|an?)\s+\w+\s+(?:smites|smote)\b|\bwhile\s+(?:s?he|they)\b" sentence do
              at, Other ]
        |> List.sortBy fst

    [ for sentence in Regex.Split(Cues.outsideQuotes input, @"[.!?;\r\n]+") do
          let cuts = (0, Speaker) :: starts sentence @ [ sentence.Length, Speaker ]

          for (from, who), (upTo, _) in List.pairwise cuts do
              who, sentence[from .. upTo - 1] ]

/// The player's words say outright that this member casts this spell: "Fenn casts mage hand", "I cast light" (#441).
let saysCast (world: World) (input: string) (spell: Spells.SpellData) (actor: CharacterId) =
    let name =
        spell.Name.Split ' '
        |> Array.map (fun word -> Regex.Escape(word).Replace("'", "['’]?"))
        |> String.concat @"\s+"

    let cast =
        Regex(
            $@"\bcasts?\s+(?:(?:the|a|an|his|her|their|my)\s+)?{name}\b",
            RegexOptions.IgnoreCase ||| RegexOptions.CultureInvariant
        )

    told world input
    |> List.exists (fun (who, words) -> (who = Speaker || who = Member actor) && cast.IsMatch words)

/// The player's words name this spell where this member acts, whatever the verb: "puts a Hex on them". Not one whose name is a plain word.
let private names (world: World) (input: string) (spell: Spells.SpellData) (actor: CharacterId) =
    not (Spellcasting.plainWordSpells.Contains spell.Key || Spellcasting.everydayNames.Contains spell.Key)
    && told world input
       |> List.exists (fun (who, words) ->
           (who = Speaker || who = Member actor) && (Spellcasting.namedSpells words).Contains spell.Key)

/// `names`, for a spell that harms: "shoots a Fire Bolt at the marauder's hat".
let namesHarm (world: World) (input: string) (spell: Spells.SpellData) (actor: CharacterId) =
    Spells.harms spell && names world input spell actor

/// A refusal whose reason is about this spell by its name: "Pip does not have the Cure Wounds spell" (#588). Asked only of a
/// spell the hero knows (`missedCasts`), so such a reason is false or for Core to judge.
let private isDenied (spell: Spells.SpellData) (reason: string) = (Spellcasting.namedSpells reason).Contains spell.Key

/// A roll of the body: a leap or a climb beside the cast is a deed of its own.
let private isOfBody check =
    match check with
    | SkillCheck(Athletics | Acrobatics | SleightOfHand | Stealth)
    | AbilityCheck(Strength | Dexterity | Constitution) -> true
    | _ -> false

/// The act is a roll whose own words are the cast ("casting sleep"): Arcana, Religion or a saving throw of the hero's own for any spell,
/// Medicine for one that heals, and any check but one of the body for one that harms, when the player's words say outright that they cast it.
/// A spell whose name is a plain word must be cast in them: "studies the light" is no spell.
let isRolledCast (world: World) (input: string) (spell: Spells.SpellData) (action: PlannedAction) =
    let isIn (words: string) =
        (Spellcasting.namedSpells words).Contains spell.Key
        && (not (Spellcasting.plainWordSpells.Contains spell.Key) || Spellcasting.namesACast words)

    match action.Kind with
    | Check(reason, check, _, _, _) when isIn action.Intent || isIn reason ->
        match check with
        | SkillCheck(Arcana | Religion)
        | SavingThrow _ -> true
        | SkillCheck Medicine when spell.Effect.IsHealing -> true
        | check when isOfBody check -> false
        | _ -> Spells.harms spell && saysCast world input spell action.Actor
    | _ -> false

/// The acts a missed cast is written as, and nothing else, since the cast takes the act's place and its roll goes:
/// - an act with no roll, unless code would read it as drinking a potion;
/// - an easy Religion or Arcana check, or Medicine or Wisdom when the spell heals (never a check to stabilise otherwise);
/// - a Nature or Animal Handling check, up to Medium, for a spell whose name alone offers no cast (`Spellcasting.everydayNames`,
///   #404: "uses Entangle"): this question is its one way to a cast;
/// - any other easy check of a skill or an ability, when the player's words say outright that the member casts it (#441);
/// - a check of any difficulty whose own words are the cast (`isRolledCast`): no spell is cast by a roll of the caster's;
/// - an attack, when the spell harms ("casts hunter's mark and shoots" stays the shot);
/// - when the words say outright that the member casts it, a refusal (Core then judges whether they can, and says why not)
///   and, in a fight, standing on guard;
/// - a refusal outside a fight that says the hero has not the spell (`isDenied`).
/// In a fight, every one of them only when the words say so outright, or, but for a guard and a refusal, name a harmful spell as this
/// member's (`namesHarm`).
let canBeCast (world: World) (input: string) (spell: Spells.SpellData) (action: PlannedAction) =
    let isSaid = lazy (saysCast world input spell action.Actor)

    (world.Combat.IsNone || isSaid.Value || namesHarm world input spell action.Actor)
    && match action.Kind with
       | NoRoll _ -> spell.Effect.IsHealing || (Rulings.drinkAsked world action).IsNone
       | Check _ when isRolledCast world input spell action -> true
       | Check(_, SkillCheck(Religion | Arcana), (VeryEasy | Easy), _, _) -> true
       | Check(_, SkillCheck Medicine, (VeryEasy | Easy), _, _) -> spell.Effect.IsHealing
       | Check(_, AbilityCheck Wisdom, (VeryEasy | Easy), _, _) when spell.Effect.IsHealing -> true
       | Check(_, SkillCheck(Nature | AnimalHandling), (VeryEasy | Easy | Medium), _, _) when
           Spellcasting.everydayNames.Contains spell.Key
           ->
           true
       | Check(_, (SkillCheck _ | AbilityCheck _), (VeryEasy | Easy), _, _) -> isSaid.Value
       | Impossible reason -> isSaid.Value || isDenied spell reason
       | Dodge _ -> world.Combat.IsSome && isSaid.Value
       | Attack _ -> Spells.harms spell
       | _ -> false

/// The other acts that a missed cast was written as, when the player's words cast the spell or name it as this member's
/// (docs/design/plain-casts.md section 10): any roll but one of the body, a contest ("casts Charm Person on Nan" as Deception against
/// Insight), a blow for a spell that does no harm ("puts a Hex on them"). Asked about only when no act of
/// `canBeCast` is the cast: beside a better one, such an act is a deed of its own.
let mayBeCast (world: World) (input: string) (spell: Spells.SpellData) (action: PlannedAction) =
    // "Casts Burning Hands" as a Dexterity check: the ability is the one that the spell's own save asks of its targets.
    let isItsSave check =
        match check, spell.Effect with
        | AbilityCheck ability, Spells.ForcedSave save ->
            save.Ability = ability && saysCast world input spell action.Actor
        | _ -> false

    not (canBeCast world input spell action)
    && (saysCast world input spell action.Actor || names world input spell action.Actor)
    && match action.Kind with
       | Check(_, check, _, _, _)
       | Contest(check, _, _) -> not (isOfBody check) || isItsSave check
       | Attack _ -> true
       | _ -> false

/// The spells to ask about, each with the member who may be casting it: they know it, the player's words name it outside
/// quotes, they do not hold it already (or the words cast it anew), none of their acts casts it, and one of their acts could be it (`canBeCast`, `mayBeCast`).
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
                let isHeld =
                    actor.Concentration |> Option.exists (fun held -> held.Spell = spell.Key)
                    && not (saysCast world input spell id)

                let isCast =
                    own
                    |> List.exists (fun action ->
                        match action.Kind with
                        | Cast(cast, _) -> Id.spell cast = spell.Key
                        | _ -> false)

                not isHeld
                && not isCast
                && own
                   |> List.exists (fun action ->
                       canBeCast world input spell action || mayBeCast world input spell action))
            |> List.map (fun spell -> id, spell)
        | _ -> []

    actions |> List.map _.Actor |> List.distinct |> List.collect missedBy

let private castOn (world: World) (spell: Spells.SpellData) (people: Character list) (action: PlannedAction) =
    let caster = world.Characters[action.Actor].Name
    let aimed = if people.IsEmpty then "" else " on " + String.concat " and " (people |> List.map _.Name)

    { action with
        Intent = $"{caster} casts {spell.Name}{aimed}: {action.Intent}"
        Kind = Cast(SpellId spell.Key, people |> List.map _.Id) }

/// A spell that only gives a condition: Sleep. Not a charm, which angers nobody.
let private givesOnlyCondition (spell: Spells.SpellData) =
    match spell.Effect with
    | Spells.ForcedSave { OnFail = [ Charmed ] } -> false
    | Spells.ForcedSave { Damage = None } -> true
    | _ -> false

let private nobodyYet (spell: Spells.SpellData) = $"there is nobody here yet to cast {spell.Name} on"

/// The act refused, with the slot kept: those the spell is meant for are not here.
let onNobody (spell: Spells.SpellData) (action: PlannedAction) =
    { action with
        Kind = Impossible(nobodyYet spell) }

/// The cast that `onNobody` refused, for somebody whom only the page has (`WhomBlow.missed`).
let refusedForNobody (action: PlannedAction) : PlannedAction option =
    match action.Kind with
    | Impossible reason ->
        Spells.spells
        |> List.tryFind (fun spell -> nobodyYet spell = reason)
        |> Option.map (fun spell ->
            { action with
                Kind = Cast(SpellId spell.Key, []) })
    | _ -> None

/// The act as a `Cast` of the spell on these people. Of several in an area, a spell that harms is on those it can be meant for: the others are
/// somebody the model counted in. The act stays as it was for:
/// - healing aimed at nobody here, which the rules would refuse;
/// - harm to someone not hostile whom neither the player's words nor the act name, or to anyone the named-target check
///   refuses ("fire bolt at the wolf", with no wolf here; `story` is the slice that check reads);
/// - a spell that only gives a condition (Sleep), aimed at a companion or a friend: the rules would refuse it or make
///   them hostile;
/// - an attack on a foe, unless the cast is on a foe or the spell does no harm.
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

    let losesAttack =
        match action.Kind with
        | Attack(target, _) when Spells.harms spell ->
            world.Characters.TryFind target |> Option.exists isFoe && not (people |> List.exists isFoe)
        | _ -> false

    let isDoubted (person: Character) =
        (givesOnlyCondition spell && isFriend person)
        // A curse too: its aim (`SpellAim`) reads the intent that `castOn` writes, where everybody is named.
        || (Spells.curses.Contains spell.Key && isUnnamed person)
        || (Spells.harms spell && (isUnnamed person || (Targets.refusal world story input person.Id).IsSome))

    // Those it can be meant for, when there are any: a companion or a stranger counted in would have the whole cast refused.
    let people =
        match people |> List.filter (fun person -> not (isDoubted person || List.contains person.Id world.Party)) with
        | meant when Spells.harms spell && spell.Targets = Spells.Area && not meant.IsEmpty -> meant
        | _ -> people

    let isDoubtful =
        (spell.Effect.IsHealing && people.IsEmpty) || losesAttack || people |> List.exists isDoubted

    if isDoubtful then action else castOn world spell people action

/// The act as a `Cast` on somebody at another place, which the rules refuse for that reason, with the slot kept (#624). None unless one
/// such person is named by both the player's words and the act; for an attack, which stays a blow at whoever is here; and for a spell
/// whose effect the story tells: a light or a message may be meant for somebody far off.
let onAway (world: World) (input: string) (spell: Spells.SpellData) (action: PlannedAction) =
    match NotHere.named world input with
    | [ person ] when
        not spell.Effect.IsNarrated
        && not action.Kind.IsAttack
        && PlayersView.named person.Name action.Intent
        ->
        let cast = castOn world spell [ person ] action

        Some
            { cast with
                Intent = $"{cast.Intent.TrimEnd('.')}, but {person.Name} is not here" }
    | _ -> None

/// The words name a spell that this member knows and that does something to somebody: not one whose effect the story tells (a light by the
/// moon, a message far off), and not one whose name is an everyday word.
let private namesOwnSpell (world: World) (input: string) (who: CharacterId) =
    let known = world.Characters.TryFind who |> Option.bind _.Spells |> Option.defaultValue Set.empty

    Set.intersect known (Spellcasting.namedSpells (Cues.outsideQuotes input))
    - Spellcasting.everydayNames
    |> Seq.choose Spells.tryFind
    |> Seq.exists (fun spell -> not spell.Effect.IsNarrated)

/// The refusal of an act that only magic could do, by a hero whose words name a spell that they know: that they have none would be false.
/// None unless the one person whom the words name is at another place, which is the reason then, and the act is for them: it names them, or it
/// is a healer's. `players`: the world as the players know it.
let whyNoMagic (players: World) (input: string) (action: PlannedAction) =
    match NotHere.named players input with
    | [ person ] when
        namesOwnSpell players input action.Actor
        && (Cues.namesSomeone person.Name (Id.character person.Id) action.Intent
            || (match action.Kind with
                | Check(_, SkillCheck Medicine, _, _, _) -> true
                | _ -> false))
        ->
        Some(NotHere.reason person)
    | _ -> None

/// Of these people, those whom a spell of this page was meant for and refused, as they are not here: the cast itself, or the act beside or in
/// place of it (`withAway`, `whyNoMagic`). Not a blow or a grab refused for that reason: the page before may have them there still.
let soughtByMagic
    (world: World)
    (input: string)
    (played: (PlannedAction * RollResult list) list)
    (people: Character list)
    =
    people
    |> List.filter (fun person ->
        played
        |> List.exists (fun (action, rolls) ->
            let isMagic =
                match action.Kind with
                | Cast(_, targets) -> List.contains person.Id targets
                | Impossible why -> why = NotHere.reason person && namesOwnSpell world input action.Actor
                | _ -> false

            isMagic
            && rolls
               |> List.exists (function
                   | Refused(_, why) -> why.EndsWith(NotHere.reason person)
                   | _ -> false)))

/// A healer's check on somebody whom their own cast has just been refused for (`onAway`) goes with it: won, it is told as the healing. Not a
/// check on somebody who is here, or that may be for one who is dying here.
let withAway (world: World) (actions: PlannedAction list) =
    let away =
        actions
        |> List.choose (fun action ->
            match action.Kind with
            | Cast(_, [ target ]) ->
                world.Characters.TryFind target
                |> Option.filter (fun person -> person.Location <> world.PartyLocation)
                |> Option.map (fun person -> action.Actor, person)
            | _ -> None)
        |> Map.ofList

    let isForSomebodyHere (action: PlannedAction) =
        World.present world
        |> List.exists (fun person ->
            person.Id <> action.Actor
            && (person.Life = Down || Cues.namesSomeone person.Name (Id.character person.Id) action.Intent))

    actions
    |> List.map (fun action ->
        match action.Kind, away.TryFind action.Actor with
        | Check(_, SkillCheck Medicine, _, _, _), Some person when not (isForSomebodyHere action) ->
            { action with
                Kind = Impossible(NotHere.reason person) }
        | _ -> action)

/// "smite" as an act, and the words that leave it undone: "without smiting", "I don't want to smite", "save my smite",
/// "instead of a smite".
let private smiting = Cues.wholeWords [ "smites?"; "smiting"; "smote" ]

let private unsmitten =
    Regex(
        @"(?:\b(?:not|cannot|never|no|without|saves?|saving|keeps?|keeping|instead\s+of|rather\s+than|refus\w+|avoid\w*|hold\w*\s+back)|n['’]t)\s+(?:\w+\s+){0,3}(?:smites?|smiting)\b",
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
/// player says that this hero smites, is the cast: the model is offered no cast for "I smite the wolf". And a cast that lands with a weapon's hit
/// is one swing with the same hero's attack on the same foe. A cast has no weapon, so its words name the attack's.
let smites (world: World) (input: string) (actions: PlannedAction list) =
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

    let attackers = actions |> List.filter _.Kind.IsAttack |> List.map _.Actor
    let smiting = told world input |> List.filter (snd >> isSaid)

    /// The player's words that make this attack a smite: the hero's own, or those that name nobody when this is the only
    /// attack or its words say smite too. The model's word alone spends no slot.
    let meant (action: PlannedAction) =
        let isIts actors = actors = [ action.Actor ] || isSaid action.Intent

        smiting
        |> List.tryPick (fun (who, words) ->
            match who with
            | Member id when id = action.Actor && isIts (attackers |> List.filter ((=) id)) -> Some words
            | Speaker when isIts attackers -> Some words
            | _ -> None)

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
                match action.Kind, world.Characters.TryFind action.Actor, meant action with
                | Attack(target, weapon), Some hero, Some words when
                    List.contains hero.Id world.Party && not (casters.Contains hero.Id)
                    ->
                    match smiteOf hero words with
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
