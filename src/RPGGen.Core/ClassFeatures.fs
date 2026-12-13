/// Class features beyond a single use (#27, SRD 5.2.1): their uses as Resources at creation and level-up, features in
/// effect ending, and the rules a round or strike will call (Sneak Attack). Using a feature is `Decide.useFeature`;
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
        [ for KeyValue(name, pool) in pools classKey level character.Abilities do
              match character.Resources.TryFind name with
              | Some existing when existing.Max = pool.Max && existing.Recharge = pool.Recharge -> ()
              | Some existing ->
                  ResourceGranted(
                      character.Id,
                      name,
                      { pool with
                          Current = max 0 (min pool.Max (existing.Current + pool.Max - existing.Max)) }
                  )
              | None -> ResourceGranted(character.Id, name, pool) ]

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
/// target. SRD: either way, "you don't have Disadvantage on the attack roll", so Advantage that only cancelled a
/// Disadvantage (a roll that shows Normal) does not qualify: the sources from the two sheets are checked too.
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
    && not (
        Checks.attackSources world attacker target (weapon |> Option.exists _.Ranged)
        |> List.contains Disadvantage
    )
    && (advantage = Advantage || allyBeside world attacker target)

/// Sneak Attack's extra dice: d6s from the Rogue table, doubled on a Critical Hit (SRD: "roll the attack's damage
/// dice twice", and the extra dice are the attack's).
let sneakAttackDice (attacker: Character) (critical: bool) =
    Dice.d (Features.sneakAttackDice attacker.Level * (if critical then 2 else 1)) 6

// ---------- features the model is offered (#27 wiring; docs/design/class-features.md section 2) ----------

let private cues =
    Features.usable
    |> List.map (fun entry ->
        entry.Key,
        System.Text.RegularExpressions.Regex(
            $@"\b(?:{entry.Cue})\b",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase
            ||| System.Text.RegularExpressions.RegexOptions.CultureInvariant
        ))
    |> Map.ofList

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

/// The keys of the offered features, each once, sorted (the schema's enum).
let offeredKeys (offers: (Character * Features.Usable list) list) =
    offers |> List.collect snd |> List.map _.Key |> List.distinct |> List.sort

// ---------- a feature named for a member who lacks it (#177) ----------

let private unmistakable =
    Features.usable
    |> List.choose (fun entry ->
        entry.Unmistakable
        |> Option.map (fun cue ->
            entry,
            System.Text.RegularExpressions.Regex(
                $@"\b(?:{cue})\b",
                System.Text.RegularExpressions.RegexOptions.IgnoreCase
                ||| System.Text.RegularExpressions.RegexOptions.CultureInvariant
            )))

/// Where a clause starts: after a comma or a colon, and at a joining word ("and", "then", "while", "but", "as").
let private clauseBreak =
    System.Text.RegularExpressions.Regex(
        @"[,:]|\b(?:and|then|while|but|as)\b",
        System.Text.RegularExpressions.RegexOptions.IgnoreCase
        ||| System.Text.RegularExpressions.RegexOptions.CultureInvariant
    )

/// The one named first in `text`, of `people`.
let private firstNamed (people: Character list) (text: string) =
    people
    |> List.choose (fun character -> Spellcasting.namedAt character text |> Option.map (fun at -> at, character))
    |> List.sortBy fst
    |> List.tryHead
    |> Option.map snd

/// "Channel Divinity" from `ChannelDivinity`: a feature's name, for a cue several of its options share.
let private spaced (feature: Features.Feature) =
    System.Text.RegularExpressions.Regex.Replace(string feature, "(?<=[a-z])(?=[A-Z])", " ")

/// Each party member the player's words make use a feature their class lacks, with the feature's name: the member
/// named first in the clause before the feature's name, else in the sentence before it, else the only party member
/// with an action. Only the names that cannot be plain English count (`Features.Usable.Unmistakable`). Left out (the
/// Interpreter decides): a name given in a clause that names someone else here ("Mira asks Old Tam to channel
/// divinity") or a party member who can use it ("Kai asks Pell to lay on hands"), and any where the member can use one
/// of the options the words name (a paladin's "channels divinity" is Divine Sense). Quoted lines are a character
/// speaking, not the player's orders.
let lacking (world: World) (input: string) (actors: CharacterId list) =
    let party = world.Party |> List.choose world.Characters.TryFind

    let here = World.present world
    let others = here |> List.filter (fun character -> not (List.contains character.Id world.Party))

    let soleActor =
        match actors |> List.filter (fun actor -> List.contains actor world.Party) |> List.distinct with
        | [ actor ] -> world.Characters.TryFind actor
        | _ -> None

    (Cues.outsideQuotes input).Split([| '.'; '!'; '?'; ';' |])
    |> List.ofArray
    |> List.collect (fun sentence ->
        unmistakable
        |> List.collect (fun (entry, cue) ->
            cue.Matches sentence
            |> Seq.filter (fun found ->
                // Hands laid on with healing count only on someone here (`Features` layingOnCue).
                let touched = found.Groups["touched"]

                not touched.Success
                || here |> List.exists (fun character -> (Spellcasting.namedAt character touched.Value).IsSome))
            |> Seq.map (fun found -> found.Index, entry)
            |> Seq.toList)
        |> List.groupBy fst
        |> List.sortBy fst
        |> List.choose (fun (at, matched) ->
            let entries = matched |> List.map snd
            let before = sentence.Substring(0, at)

            let clause =
                match clauseBreak.Matches before |> Seq.tryLast with
                | Some last -> before.Substring(last.Index + last.Length)
                | None -> before

            let namedInClause = List.filter (fun character -> (Spellcasting.namedAt character clause).IsSome)

            let aUser =
                party
                |> namedInClause
                |> List.exists (fun character ->
                    entries |> List.exists (Features.canUse character.Class character.Level))

            if aUser || not (namedInClause others).IsEmpty then
                None
            else
                firstNamed party clause
                |> Option.orElse (firstNamed party before)
                |> Option.orElse soleActor
                |> Option.filter (fun user -> not (entries |> List.exists (Features.canUse user.Class user.Level)))
                |> Option.map (fun user ->
                    let name =
                        match entries |> List.map _.Name |> List.distinct with
                        | [ one ] -> one
                        | _ -> spaced entries.Head.Feature

                    user, name)))

/// The feature check (#177): a party member the player's words make use a class feature their class lacks ("Shen
/// lays his hands on Korga to heal him", from a monk) has their actions refused, as a spent feature is
/// (`Mechanics.featureReady`), before the Interpreter's guess at a check counts. `offered` gives such a member no
/// feature, so the Interpreter turned the words into a plain check (#27 feature set). The first feature named for a
/// member gives the reason.
let refuseLacking (world: World) (input: string) (actions: PlannedAction list) =
    let refusals =
        lacking world input (actions |> List.map _.Actor)
        |> List.rev
        |> List.map (fun (user, name) -> user.Id, $"no {name} is used: {user.Name} has no {name}")
        |> Map.ofList // the first reason for a member wins

    actions
    |> List.map (fun action ->
        match refusals.TryFind action.Actor with
        | Some reason when not action.Kind.IsImpossible -> { action with Kind = Impossible reason }
        | _ -> action)
