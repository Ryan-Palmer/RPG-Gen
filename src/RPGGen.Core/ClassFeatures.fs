/// Class features beyond a single use (#27, SRD 5.2.1): their uses as Resources at creation and level-up, features in
/// effect ending, and the rules a round or strike will call (Sneak Attack). Using a feature is `UseFeature.useFeature`;
/// the passive numbers (Unarmored Defense, Martial Arts, Rage Damage, Jack of All Trades) are in `Sheet`.
module RPGGen.Core.ClassFeatures

/// The feature-use pools of a class at a level, full (Features.pools).
let pools (classKey: string) (level: int) (abilities: AbilityScores) = Features.pools classKey level abilities

/// What reaching `level` changes in a character's feature pools: each pool whose size changes (new uses arrive
/// unspent; a pool the sheet lacks, as in a log written before #27, arrives full).
let levelUp (character: Character) (level: int) : Event list =
    match character.Class with
    | None -> []
    | Some classKey ->
        let same (existing: Resource) (pool: Resource) = existing.Max = pool.Max && existing.Recharge = pool.Recharge

        Spellcasting.resized same character (pools classKey level character.Abilities)

/// Where code puts an Ability Score Improvement (#600), one ability for each of its two points: both on the class's main
/// ability; one there and one on another when that evens out two odd scores, or when the main one is at 19; elsewhere once it
/// is at 20, the most a score can be.
let improvement (character: Character) : Ability list =
    let score = Sheet.score character.Abilities

    let main =
        match character.Class with
        | Some("barbarian" | "fighter" | "paladin") when score Dexterity <= score Strength -> Strength
        | Some("ranger") when score Strength > score Dexterity -> Strength
        | Some("cleric" | "druid") -> Wisdom
        | Some "wizard" -> Intelligence
        | Some("bard" | "sorcerer" | "warlock") -> Charisma
        | _ -> Dexterity

    let others = [ Constitution; Dexterity; Wisdom; Strength ] |> List.except [ main ]
    let odd = others |> List.truncate 3 |> List.tryFind (fun ability -> score ability % 2 = 1)

    match score main, odd with
    | own, Some other when own < 20 && own % 2 = 1 -> [ main; other ]
    | own, _ when own <= 18 -> [ main; main ]
    | own, _ ->
        [ if own < 20 then
              main
          yield! others |> List.collect (fun ability -> List.replicate (max 0 (20 - score ability)) ability) ]
        |> List.truncate 2

/// A feature in effect from now until `minutes` from now; in a fight, also until 10 rounds a minute from now (the
/// clock does not move during rounds, so a round end stands in for it, as for conditions' round timers). The minutes
/// count from `World.startMinute`, so the end is right once the fight's rounds reach the clock (#142).
let lasting (world: World) (effect: FeatureEffect) (minutes: int) =
    { Feature = effect
      Ends = Some(GameTime(World.startMinute world + minutes))
      EndsAfterRound = world.Combat |> Option.map (fun combat -> combat.Round + 10 * minutes) }

/// SRD 5.2.1 Rage: it "ends early if you don Heavy armor or have the Incapacitated condition". A character who
/// can no longer act (down, dead, incapacitated) or who wears Heavy armour stops raging.
let private lapse (world: World) (character: Character) =
    if Sheet.raging character then
        let heavy =
            Sheet.bodyArmor world character
            |> Option.exists (fun armor -> armor.Category = Srd.ArmorCategory.Heavy)

        match character.Life with
        | Dead -> [ FeatureEnded(character.Id, Raging, "died") ]
        | Down -> [ FeatureEnded(character.Id, Raging, "fell") ]
        | Alive when not (Sheet.canAct character) -> [ FeatureEnded(character.Id, Raging, "was incapacitated") ]
        | Alive when heavy -> [ FeatureEnded(character.Id, Raging, "put on heavy armour") ]
        | Alive -> []
    else
        []

/// Every feature in effect that has lapsed (a Rage whose bearer can no longer keep it).
let lapses (world: World) = world.Characters.Values |> Seq.toList |> List.collect (lapse world)

/// Features whose time is up when the clock reaches `now`.
let expiries (world: World) (now: int) =
    [ for character in world.Characters.Values do
          for held in Active.all character do
              match held.Ends with
              | Some(GameTime endsAt) when endsAt <= now -> FeatureEnded(character.Id, held.Feature, "its time ran out")
              | _ -> () ]

// ---------- Sneak Attack (Rogue 1), for the strike paths to call ----------

/// SRD 5.2.1 Sneak Attack: "you don't need Advantage on the attack roll if at least one of your allies is within 5
/// feet of the target, the ally doesn't have the Incapacitated condition". With zones (docs/rules-cuts.md): in a fight
/// an able ally on the attacker's side counts when the target is Close to the party; outside a fight, an able party
/// member present does.
let allyBeside (world: World) (attacker: Character) (target: Character) =
    let able (id: CharacterId) =
        id <> attacker.Id
        && world.Characters.TryFind id
           |> Option.exists (fun ally -> ally.Location = target.Location && Sheet.canAct ally)

    match world.Combat with
    | Some combat ->
        let sideOf id = combat.Order |> List.tryFind (fun combatant -> combatant.Id = id) |> Option.map _.Side

        let targetClose =
            combat.Order
            |> List.exists (fun combatant -> combatant.Id = target.Id && combatant.Zone = Some Close)

        targetClose
        && combat.Order
           |> List.exists (fun combatant -> Some combatant.Side = sideOf attacker.Id && able combatant.Id)
    | None -> attacker.Kind = PlayerCharacter && world.Party |> List.exists able

/// Whether an attack earns Sneak Attack: a Rogue's attack with a Finesse or Ranged weapon (`weapon`: None for an
/// Unarmed Strike or an improvised weapon, which are neither), rolled with Advantage, or with an able ally beside the
/// target and no Disadvantage on the roll. A roll whose Advantage and Disadvantage cancelled "has neither" (SRD 5.2.1),
/// so with an ally beside the target it qualifies (#360).
let sneakAttackApplies
    (world: World)
    (attacker: Character)
    (target: Character)
    (weapon: Srd.WeaponData option)
    (advantage: Advantage)
    =
    Sheet.hasFeature attacker Features.SneakAttack
    && weapon |> Option.exists (fun data -> data.Ranged || data.Properties |> List.contains "finesse")
    && advantage <> Disadvantage
    && (advantage = Advantage || allyBeside world attacker target)

/// Sneak Attack's extra dice: d6s from the Rogue table, doubled on a Critical Hit (SRD: "roll the attack's damage
/// dice twice", and the extra dice are the attack's).
let sneakAttackDice (attacker: Character) (critical: bool) =
    Dice.d (Features.sneakAttackDice attacker.Level * (if critical then 2 else 1)) 6

// ---------- features the model is offered (#27 wiring; docs/design/class-features.md section 2) ----------

let private cues =
    Features.usable |> List.map (fun entry -> entry.Key, Cues.wholeWords [ entry.Cue ]) |> Map.ofList

/// Whose features the Interpreter is offered this turn, and which: the feature kind and its note are there only when
/// the player's words name a feature, so every other turn keeps the schema and prompt it had before (#119 measured
/// what an unasked kind does to the other choices). Of `members` (the party, or in a fight the members who can act),
/// those the words name, or all of them when the words name none; for each, the usable features of their class and
/// level whose cue the words contain. Spent uses do not hide a feature: code refuses it with the reason. Quoted lines
/// are a character speaking, not the player's orders.
let offered (world: World) (input: string) (members: CharacterId list) : (Character * Features.Usable list) list =
    let voice = Cues.outsideQuotes input
    let people = members |> List.choose world.Characters.TryFind

    let named =
        people
        |> List.filter (fun character -> Cues.namesSomeone character.Name (Id.character character.Id) voice)

    (if named.IsEmpty then people else named)
    |> List.choose (fun character ->
        match
            Features.usable
            |> List.filter (fun entry ->
                Features.canUse character.Class character.Level entry && cues[entry.Key].IsMatch voice)
        with
        | [] -> None
        | entries -> Some(character, entries))

/// The keys of the class features that the text names outside quotes, whoever may have them.
let namedFeatures (text: string) =
    let voice = Cues.outsideQuotes text
    cues |> Map.filter (fun _ cue -> cue.IsMatch voice) |> Map.keys |> Set.ofSeq

/// The keys of the offered features, each once, sorted (the schema's enum).
let offeredKeys (offers: (Character * Features.Usable list) list) =
    offers |> List.collect snd |> List.map _.Key |> List.distinct |> List.sort
