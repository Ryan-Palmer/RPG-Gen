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

let private wordsMatching (pattern: string) =
    System.Text.RegularExpressions.Regex(
        pattern,
        System.Text.RegularExpressions.RegexOptions.IgnoreCase
        ||| System.Text.RegularExpressions.RegexOptions.CultureInvariant
    )

let private unmistakable =
    Features.usable
    |> List.choose (fun entry -> entry.Unmistakable |> Option.map (fun cue -> entry, wordsMatching $@"\b(?:{cue})\b"))

/// Where a clause starts: after a comma or a colon, and at a joining word ("and", "then", "while", "but", "as").
let private clauseBreak = wordsMatching @"[,:]|\b(?:and|then|while|but|as)\b"

/// Words that hand the feature to someone else: a request ("asks the priest to", "begs Lyra for").
let private request =
    wordsMatching
        @"\b(?:ask(?:s|ed|ing)?|beg(?:s|ged|ging)?|bids?|tell(?:s|ing)?|told|order(?:s|ed|ing)?|urg(?:e|es|ed|ing)|wants?|wanted|for)\b"

/// A determiner just before the feature's name: that name's own ("calls a divine spark", "sends his divine spark").
let private ownDeterminer = wordsMatching @"\b(?:the|a|an|his|her|their|its|my|your|our)\s*$"

/// A noun phrase of its own in the clause ("watches the bandit turn undead"): someone or something else may be the
/// feature's subject.
let private nounPhrase = wordsMatching @"\b(?:the|a|an|this|that|these|those|some)\s+\w+"

/// A reported clause: what the member fears, says, sees or thinks happens is not their own act ("Kai fears Bram will
/// turn undead").
let private reported =
    wordsMatching
        @"\b(?:fears?|feared|says?|said|thinks?|thought|worr(?:y|ies|ied)|knows?|knew|believes?|believed|hopes?|hoped|sees?|saw|watch(?:es|ed)?|wonders?|wondered|dreams?|dreamt|imagines?|imagined|claims?|claimed)\b"

/// A word for someone other than the member who would be the user ("as they turn undead"): never one of the user's own
/// (#311). The user's not known (None): only the words that are seldom a member's.
let private otherPronoun (user: Character) (clause: string) =
    let others =
        match user.Pronouns with
        | None -> [ "it"; "they"; "them" ]
        | Some Pronouns.They -> [ "it"; "she"; "he" ]
        | Some known -> [ "they"; "them"; "it"; "she"; "he" ] |> List.except [ Pronouns.subject known ]

    (Cues.wholeWords ([ "someone"; "somebody"; "everyone" ] @ others)).IsMatch clause

/// The one named first in `text`, of `people`.
let private firstNamed (people: Character list) (text: string) =
    people
    |> List.choose (fun character -> Spellcasting.namedAt character text |> Option.map (fun at -> at, character))
    |> List.sortBy fst
    |> List.tryHead
    |> Option.map snd

/// Whether a member's class can heal by a spell (its spell list has a healing spell: Cure Wounds, Healing Word): their
/// hands laid on someone "by faith" may be that spell (Ryan, 13 Dec: "Cora lays her hands on Bram to heal him by
/// faith" is the cleric's to decide).
let private healsBySpell (character: Character) =
    character.Class
    |> Option.exists (fun classKey ->
        Spells.spells
        |> List.exists (fun spell -> spell.Effect.IsHealing && List.contains classKey spell.Classes))

/// "Channel Divinity" from `ChannelDivinity`: a feature's name, for a cue several of its options share.
let private spaced (feature: Features.Feature) =
    System.Text.RegularExpressions.Regex.Replace(string feature, "(?<=[a-z])(?=[A-Z])", " ")

/// Each party member the player's words make use a feature their class lacks, with the feature's name. Only the
/// names that cannot be plain English count (`Features.Usable.Unmistakable`). The user is the member named first in
/// the clause before the feature's name, else in the sentence before it, else the only party member with an action;
/// in a clause in the first person ("while I lay on hands"), only that actor, and only when the sentence does not name
/// them. Left out, for the Interpreter to decide, whenever someone else may be the user:
/// - the sentence names a party member who can use the feature, anywhere ("Kai turns to Pell and asks her to lay on
///   hands", "Kai asks for a bardic inspiration from Lyra"); for Channel Divinity, any option the sentence names counts
///   ("Pell channels divinity to turn undead" is Divine Sense's use);
/// - it names someone else here before the feature's name, or anyone here who is not Hostile at all ("Old Tam kneels
///   by Kai, then lays on hands"; a Hostile foe is a target, "a divine spark down on the grey wolf");
/// - the clause asks for it ("asks the priest to"), has a noun phrase of its own ("watches the bandit turn undead"),
///   or a pronoun for someone else ("as they turn undead");
/// - the sentence reports it before the name ("Kai fears Bram will turn undead", "sees a divine spark");
/// - hands laid on someone "by faith" by a member whose class heals by a spell (it may be the spell);
/// - the member holds a Bardic Inspiration die (they received it: "uses the bardic inspiration Lyra gave him").
/// Quoted lines are a character speaking, not the player's orders.
let lacking (world: World) (input: string) (actors: CharacterId list) =
    let party = world.Party |> List.choose world.Characters.TryFind

    let others =
        World.present world |> List.filter (fun character -> not (List.contains character.Id world.Party))

    let named (text: string) (character: Character) = (Spellcasting.namedAt character text).IsSome

    let soleActor =
        match actors |> List.filter (fun actor -> List.contains actor world.Party) |> List.distinct with
        | [ actor ] -> world.Characters.TryFind actor
        | _ -> None

    (Cues.outsideQuotes input).Split([| '.'; '!'; '?'; ';' |])
    |> List.ofArray
    |> List.collect (fun sentence ->
        let userAt (at: int) =
            let before = sentence.Substring(0, at)

            let clause =
                match clauseBreak.Matches before |> Seq.tryLast with
                | Some last -> before.Substring(last.Index + last.Length)
                | None -> before

            let someoneElse =
                others |> List.exists (named before)
                || others |> List.exists (fun character -> character.Attitude <> Hostile && named sentence character)
                || request.IsMatch clause
                || nounPhrase.IsMatch(ownDeterminer.Replace(clause, ""))
                || reported.IsMatch before

            let user =
                if someoneElse then None
                elif Cues.firstPerson.IsMatch clause then soleActor |> Option.filter (not << named sentence)
                else firstNamed party clause |> Option.orElse (firstNamed party before) |> Option.orElse soleActor

            user |> Option.filter (fun user -> not (otherPronoun user clause))

        let holders = party |> List.filter (named sentence)

        unmistakable
        |> List.collect (fun (entry, cue) ->
            cue.Matches sentence
            |> Seq.toList
            |> List.choose (fun found ->
                userAt found.Index
                |> Option.filter (fun user -> not (found.Groups["faith"].Success && healsBySpell user))
                |> Option.map (fun user -> user, entry)))
        |> List.groupBy (fun (user, entry) -> user.Id, entry.Feature)
        |> List.choose (fun (_, uses) ->
            let user = fst uses.Head
            let entries = uses |> List.map snd |> List.distinct

            let canUse (character: Character) =
                entries |> List.exists (Features.canUse character.Class character.Level)

            let received =
                entries |> List.exists (fun entry -> entry.Feature = Features.BardicInspiration)
                && Active.has (Inspired(0, user.Id)) user

            if canUse user || holders |> List.exists canUse || received then
                None
            else
                let name =
                    match entries |> List.map _.Name |> List.distinct with
                    | [ one ] -> one
                    | _ -> spaced entries.Head.Feature

                // A class that gains it later: "not yet", and the level.
                let later =
                    [ user.Level + 1 .. 20 ]
                    |> List.tryFind (fun level -> entries |> List.exists (Features.canUse user.Class level))

                Some(user, name, later)))

/// The feature check (#177): a party member the player's words make use a class feature their class lacks ("Shen
/// lays his hands on Korga to heal him", from a monk) has their actions refused, as a spent feature is
/// (`Mechanics.featureReady`), before the Interpreter's guess at a check counts. `offered` gives such a member no
/// feature, so the Interpreter turned the words into a plain check (#27 feature set). The first feature named for a
/// member gives the reason.
let refuseLacking (world: World) (input: string) (actions: PlannedAction list) =
    let refusals =
        lacking world input (actions |> List.map _.Actor)
        |> List.rev
        |> List.map (fun (user, name, later) ->
            let lacks =
                match later, user.Class with
                | Some level, Some classKey -> $"{user.Name} has no {name} yet (a level {level} {classKey} feature)"
                | _ -> $"{user.Name} has no {name}"

            user.Id, $"no {name} is used: {lacks}")
        |> Map.ofList // the first reason for a member wins

    actions
    |> List.map (fun action ->
        match refusals.TryFind action.Actor with
        | Some reason when not action.Kind.IsImpossible -> { action with Kind = Impossible reason }
        | _ -> action)
