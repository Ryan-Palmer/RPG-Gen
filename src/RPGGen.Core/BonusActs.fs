/// A Bonus Action spell or a power that the player orders beside an attack, and that the Interpreter's orders leave out or
/// refuse (#614, docs/design/bonus-acts.md): "marks the wolf and shoots it" comes back as one order. Code finds what might be
/// missing, by its name in the hero's own words, and what the orders would be with it; one closed question on the player's words
/// says whether it is ordered now (`SideQuestions.askBeside`). Only what Core would play now is ever asked about.
module RPGGen.Core.BonusActs

open System.Text.RegularExpressions

/// What the question asks of a hero: do they use this now, or strike now?
type Asked =
    | Uses of name: string
    | Strikes

/// Something the orders may lack, and the orders with it; of `given`, something they have, and the orders without it.
type Opening =
    { Hero: CharacterId
      Asked: Asked
      Orders: PlannedAction list }

[<Literal>]
let Yes = "YES"

let words = [ Yes; "NO" ]

/// The share of YES, in both orders, that adds what is asked about. Fixed before any run: a wrong add spends a slot.
let threshold = 0.8

let isOrdered (odds: Map<string, float> option list) = Odds.allAtLeast threshold words Yes odds

/// The share of NO, in both orders, that takes away what the Interpreter gave. In doubt its order stands.
let isDenied (odds: Map<string, float> option list) = Odds.allAtLeast threshold words "NO" odds

let private pattern text = Regex(text, RegexOptions.IgnoreCase ||| RegexOptions.CultureInvariant)

let private shots =
    pattern @"\b(?:shoots?|shooting|shot|fir(?:es?|ing)|loos(?:es?|ing)|arrows?|bolts?)\b"

let private blasts = pattern @"\bblast(?:s|ing)?\b"

/// Where the words after a spell or a blow turn to something else.
let private turns = pattern @"[,:]|\b(?:and|then|but|while|before|after)\b"

let private towards = pattern @"^\s*(?:on|upon|at|to|for|over|against|into)\s+"

let private someone = pattern @"^\s*(?:the|an?|that|this)\b"

let private pronoun =
    pattern
        @"^\s*(?:(?:him|her|it|them)\b(?=\s*(?:[,.]|and\b|then\b|but\b|with\b|as\b|for\b|$))|(?:his|her|their|my|its)\s+(?:\w+\s+)?(?:target|quarry|prey|foe|back|side|flank|throat|neck|head|face|eyes?|chest|heart|ribs?|belly|gut|legs?|knees?|arms?|shoulders?|hands?|soul|mind|armou?r)\b)"

let private passive = pattern @"^\s+by\b"
let private pair = pattern @"^\s*while\s+(?:s?he|they)\b"
let private casts = pattern @"\bcast(?:s|ing)?\b"

let private self = pattern @"\b(?:my|him|her|them)sel(?:f|ves)\b|\b(?:on|to|for)\s+me\b"

/// Words that say a spell without its name.
let private verbs =
    Map [ "hunters-mark", pattern @"\bmark(?:s|ing)?\b"; "hex", pattern @"\bhex(?:es|ing)\b" ]

/// The words that may name a power used with a blow, misspelt too.
let private powers =
    [ "stunning-strike", pattern @"\bstunn?(?:s|ing)?\b"
      "reckless-attack", pattern @"\brec?kless?(?:ly)?\b"
      "rage", pattern @"\brag(?:es?|ing)\b"
      "steady-aim", pattern @"\bstead(?:y|ys|ies|ying)\s+(?:\w+\s+){0,2}aim\b" ]

let private nameOf (spell: Spells.SpellData) =
    spell.Name.Split ' '
    |> Array.map (fun word -> Regex.Escape(word).Replace("'", "['’]?").Replace("Eldritch", "Eldrit?ch"))
    |> String.concat @"[\s-]*"
    |> fun words -> pattern $@"\b{words}\b"

let private segment (words: string) =
    let turn = turns.Match words
    if turn.Success then words.Substring(0, turn.Index) else words

let private after (found: Match) (words: string) = words.Substring(found.Index + found.Length)

/// The words just before, in the same segment: "curses the robber with a hex".
let private before (found: Match) (words: string) =
    let words = words.Substring(0, found.Index)

    match Seq.tryLast (turns.Matches words) with
    | Some turn -> after turn words
    | None -> words

let private knows (spell: Spells.SpellData) (hero: Character) =
    hero.Spells |> Option.exists (fun known -> known.Contains spell.Key)

let private knownSpells (hero: Character) =
    hero.Spells |> Option.defaultValue Set.empty |> Set.toList |> List.choose Spells.tryFind

let private isFoe (person: Character) = person.Kind = NonPlayer && person.Attitude = Hostile && person.Life = Alive

let private foesHere (world: World) = World.present world |> List.filter isFoe

/// The foes these words name, by their name or by what they are ("the skeleton").
let private foesIn (world: World) (words: string) =
    foesHere world
    |> List.filter (fun foe ->
        Cues.namesSomeone foe.Name (Id.character foe.Id) words
        || foe.StatBlock
           |> Option.exists (fun block -> Cues.hasWord (block.Replace('-', ' ')) (words.ToLowerInvariant())))
    |> List.map _.Id

/// The words up to the first foe that they name, with the foes who may be meant ("the wolf", with two here).
let private upToFoe (world: World) (words: string) =
    Regex.Matches(words, @"\S+")
    |> Seq.map (fun word -> words.Substring(0, word.Index + word.Length))
    |> Seq.map (fun words -> words, foesIn world words)
    |> Seq.tryFind (snd >> _.IsEmpty >> not)

/// Of several foes named, the one named first; of two alike, `otherwise`, or the one whose whole name is said.
let private firstNamed (world: World) (otherwise: CharacterId option) (words: string) =
    let spoken = words.ToLowerInvariant()
    let name id = (World.characterName world id).ToLowerInvariant()
    let nearest = upToFoe world words |> Option.map snd |> Option.defaultValue []

    otherwise
    |> Option.filter (fun foe -> List.contains foe nearest)
    |> Option.orElse (
        nearest
        |> List.filter (fun id -> Cues.hasWord (name id) spoken)
        |> List.sortByDescending (fun id -> (name id).Length)
        |> List.tryHead
    )
    |> Option.orElse (List.tryHead nearest)

/// These words, just after a spell or a blow, aim it at somebody or something that is not one of those meant ("on the
/// dragon", with none here).
let private isElsewhere (words: string) =
    let aimed = towards.Replace(words, "")
    not (pronoun.IsMatch aimed) && (aimed <> words || someone.IsMatch aimed)

/// The foe that the words after a spell or a blow mean: the one they name, else the one named just `before` it, else
/// `otherwise`.
let private aimed (world: World) (otherwise: CharacterId option) (before: string) (words: string) =
    firstNamed world otherwise words
    |> Option.orElseWith (fun () ->
        if isElsewhere words then None else firstNamed world otherwise before |> Option.orElse otherwise)

/// The hero's own part of the player's words, clause by clause. Empty when somebody else in the party could be meant.
let private ownWords (world: World) (input: string) (hero: Character) (isAble: Character -> bool) =
    let isNamed = Cues.namesSomeone hero.Name (Id.character hero.Id) input

    if not isNamed && World.heroes world |> List.exists (fun other -> other.Id <> hero.Id && isAble other) then
        []
    else
        // "Odo strikes while he speaks a healing word": he is still Odo, or the question says no.
        (CastChoice.Speaker, CastChoice.told world input)
        ||> List.mapFold (fun last (who, words) ->
            let who = if who = CastChoice.Other && pair.IsMatch words then last else who
            (who, words), who)
        |> fst
        |> List.choose (fun (who, words) ->
            if who = CastChoice.Speaker || who = CastChoice.Member hero.Id then Some words else None)

/// Each clause that names this spell, with the name.
let private named (world: World) (input: string) (hero: Character) (spell: Spells.SpellData) =
    ownWords world input hero (knows spell)
    |> List.collect (fun words ->
        nameOf spell :: Option.toList (verbs.TryFind spell.Key)
        |> List.map (fun name -> name.Matches words |> List.ofSeq)
        |> List.tryFind (_.IsEmpty >> not)
        |> Option.defaultValue []
        |> List.map (fun found -> words, found))

/// Whom the spell is cast on. None: the words leave it in doubt, or mean somebody who is not here.
let private targetsOf
    (world: World)
    (hero: Character)
    (foe: CharacterId option)
    (spell: Spells.SpellData)
    (words, found)
    =
    let rest = segment (after found words)

    let friends (text: string) =
        World.present world
        |> List.filter (fun person ->
            person.Id <> hero.Id
            && person.Life <> Dead
            && (List.contains person.Id world.Party || person.Attitude = Friendly)
            && Cues.namesSomeone person.Name (Id.character person.Id) text)
        |> List.map _.Id

    let friend =
        match friends rest, friends words with
        | [ one ], _ -> Some one
        | [], _ when self.IsMatch rest -> Some hero.Id
        | [], [ one ] when not (isElsewhere rest) -> Some one
        | _ -> None

    match spell.Key with
    | "mass-healing-word" ->
        World.heroes world
        |> List.filter (fun other -> other.Life <> Dead && other.Hp.Current < other.Hp.Max)
        |> List.truncate 6
        |> function
            | [] -> None
            | hurt -> Some(hurt |> List.map _.Id)
    | "hunters-mark"
    | "hex"
    | "spiritual-weapon" when
        // "Marks the robber beside Korga" is for the robber.
        not (friends (upToFoe world rest |> Option.map fst |> Option.defaultValue rest)).IsEmpty
        ->
        None
    | "hunters-mark"
    | "hex"
    | "spiritual-weapon" ->
        aimed world (foe |> Option.orElse (foesIn world words |> List.tryExactlyOne)) (before found words) rest
        |> Option.map List.singleton
    | _ when spell.Effect.IsHealing -> friend |> Option.map List.singleton
    | _ when spell.Targets = Spells.SelfOnly -> Some [ hero.Id ]
    | _ when friend.IsNone && isElsewhere rest -> None
    | _ -> friend |> Option.defaultValue hero.Id |> List.singleton |> Some

/// The weapon that these words strike with: one of the hero's that they name, one that shoots for a shot, else the one in hand.
let private weaponFor (world: World) (hero: Character) (words: string) =
    let own = AttackChoice.offeredWeapons world hero

    let shoots (item: Item) =
        match item.Kind with
        | Weapon key -> Srd.tryWeapon key |> Option.exists _.Ranged
        | _ -> false

    own
    |> List.tryFind (Cues.namesThing words)
    |> Option.orElse (if shots.IsMatch words then List.tryFind shoots own else None)
    |> Option.map _.Id
    |> Option.orElse (Mechanics.weaponInHand world hero)

/// The spells of this hero that take a Bonus Action and that the words name, each as an order that Core would play now. `foe`:
/// the one it is for when the words name none.
let private bonusSpells (world: World) (input: string) (hero: Character) foe (action: PlannedAction) =
    let isHeld (spell: Spells.SpellData) = hero.Concentration |> Option.exists (fun held -> held.Spell = spell.Key)

    knownSpells hero
    |> List.filter (fun spell -> isBonusCast (Cast(SpellId spell.Key, [])) && not (isHeld spell))
    |> List.choose (fun spell ->
        named world input hero spell
        |> List.choose (targetsOf world hero foe spell)
        |> List.distinct
        // Two mentions for two people leave it in doubt.
        |> List.tryExactlyOne
        |> Option.map (fun targets ->
            let on =
                match targets with
                | [ one ] when one = hero.Id -> ""
                | targets -> $" on {targets |> List.map (World.characterName world) |> Names.joinAnd}"

            spell,
            { action with
                Intent = $"{hero.Name} casts {spell.Name}{on}"
                Kind = Cast(SpellId spell.Key, targets) }))
    |> List.filter (snd >> Mechanics.isUsable world)

/// The act that may go with a Bonus Action spell given alone: a cantrip or a blow, at the foe named, else at the one the spell is
/// on, else at the only one here.
let private actBeside
    (world: World)
    (input: string)
    (hero: Character)
    (order: PlannedAction)
    (targets: CharacterId list)
    =
    let foes = foesHere world |> List.map _.Id
    let marked = targets |> List.tryFind (fun id -> List.contains id foes)

    let atFoe (found: Match) words =
        aimed
            world
            (marked |> Option.orElse (List.tryExactlyOne foes))
            (before found words)
            (segment (after found words))

    let act asked told kind =
        let made =
            { order with
                Intent = told
                Kind = kind }

        if Mechanics.isUsable world made then Some(asked, made) else None

    let clauses = ownWords world input hero (fun _ -> false)

    let striking =
        knownSpells hero
        |> List.filter (fun spell -> spell.Level = 0 && spell.CastingTime = Spells.Action && Spells.harms spell)

    let cantrips =
        striking
        |> List.collect (fun spell ->
            [ nameOf spell
              // "Blasts him": Eldritch Blast, or the hero's only one that strikes.
              if spell.Key = "eldritch-blast" || striking.Length = 1 then
                  blasts ]
            |> List.map (fun name -> spell, name))

    let weapons =
        AttackChoice.offeredWeapons world hero
        |> List.collect (Cues.ownName >> Cues.namingWords)
        |> List.map Regex.Escape
        |> fun own -> String.concat "|" (own @ [ "arrow"; "bolt" ])

    // "Mace for the robber", "sends an arrow after him".
    let going = pattern $@"\b(?:{weapons})\s+(?:down\s+)?(?=(?:for|on|at|into|through|against|after)\s)"

    let cantrip =
        List.allPairs clauses cantrips
        |> List.tryPick (fun (words, (spell, name)) ->
            let found = name.Match words

            if found.Success then
                atFoe found words
                |> Option.bind (fun foe ->
                    act
                        (Uses spell.Name)
                        $"{hero.Name} casts {spell.Name} at {World.characterName world foe}"
                        (Cast(SpellId spell.Key, [ foe ])))
            else
                None)

    let others =
        knownSpells hero
        |> List.filter (fun spell -> order.Kind <> Cast(SpellId spell.Key, targets))
        |> List.map nameOf

    let blow () =
        let blows =
            [ for kind, words in List.allPairs [ LetGo.strikes; shots; going ] clauses do
                  for found in kind.Matches words do
                      let near = before found words + found.Value + segment (after found words)

                      // "Hurls a guiding bolt" is a spell, "struck by the zombie" somebody else's blow.
                      if not (passive.IsMatch(after found words)) && not (others |> List.exists _.IsMatch(near)) then
                          match atFoe found words with
                          | Some foe -> foe, words, not (foesIn world near).IsEmpty
                          | None -> () ]

        // Blows at two foes, one perhaps somebody else's, leave it in doubt.
        match blows |> List.filter (fun (_, _, isNamed) -> isNamed), blows with
        | (foe, words, _) :: more, _
        | [], (foe, words, _) :: more when more |> List.forall (fun (other, _, _) -> other = foe) -> Some(foe, words)
        | _ -> None
        |> Option.bind (fun (foe, words) ->
            // The player's words with it: they tell a throw from a blow.
            act
                Strikes
                $"{hero.Name} attacks {World.characterName world foe}: {words.Trim()}"
                (Attack(foe, weaponFor world hero words)))

    cantrip |> Option.orElseWith blow

/// A refusal for the count of acts in a turn. One Bonus Action spell is always one more than the act, so it is false.
let private ofCount =
    pattern
        @"\b(?:in|during|per|within)\s+(?:one|an?|the\s+same|a\s+single)\s+(?:combat\s+)?(?:action|round|turn)\b|\bper\s+(?:round|turn)\b|\balready\b.{0,20}\baction\b|\b(?:one|two|second)\s+(?:actions?|orders?|spells?)\b"

let private ofLacking =
    pattern
        @"\b(?:not|n['’]t|cannot|no)\b.{0,30}\b(?:have|has|know|known|list|possess)\b|\bhas\s+no\b|\bis\s+an?\s+\w+\s+spell\b"

/// The hero's words cast another levelled spell too, so a refusal for the count of spells may be true.
let private hasOtherSpell (world: World) (input: string) (hero: Character) (spell: Spells.SpellData) =
    let clauses = ownWords world input hero (knows spell)

    knownSpells hero
    |> List.exists (fun other ->
        other.Level > 0
        && other.Key <> spell.Key
        && clauses
           |> List.exists (fun words ->
               // "Keeps his shield up" is no spell.
               (nameOf other).IsMatch words && (other.Name.Contains ' ' || casts.IsMatch words)))

/// An order that may stand where the hero's words cast this spell: a refusal for the count of acts, one that says they lack the
/// spell they know, or in a fight an easy check that a missed cast is written as.
let private stoodFor (world: World) input hero (spell: Spells.SpellData) (action: PlannedAction) =
    match action.Kind with
    | Impossible reason ->
        (ofCount.IsMatch reason && not (hasOtherSpell world input hero spell))
        || (ofLacking.IsMatch reason && (nameOf spell).IsMatch reason)
    | Check(_, SkillCheck(Religion | Arcana), (VeryEasy | Easy), _, _) -> world.Combat.IsSome
    | Check(_, (SkillCheck Medicine | AbilityCheck Wisdom), (VeryEasy | Easy), _, _) ->
        world.Combat.IsSome && spell.Effect.IsHealing
    | _ -> false

/// What this hero's orders may lack.
let private openingsOf (world: World) (input: string) (actions: PlannedAction list) (hero: Character) =
    let own = actions |> List.filter (fun action -> action.Actor = hero.Id)

    let opening asked added =
        { Hero = hero.Id
          Asked = asked
          Orders = added }

    /// The orders with these in place of one of them.
    let instead (one: PlannedAction) (orders: PlannedAction list) =
        actions
        |> List.collect (fun action -> if obj.ReferenceEquals(action, one) then orders else [ action ])

    let isBonus (kind: ActionKind) =
        isBonusCast kind
        || usableOf kind |> Option.exists (fun entry -> entry.Timing = Features.BonusAction)

    let hasBonus = own |> List.exists (fun action -> isBonus action.Kind)

    let foeOf (action: PlannedAction) =
        match action.Kind with
        | Attack(foe, _) -> Some foe
        | Cast(_, targets) -> targets |> List.tryFind (fun id -> world.Characters.TryFind id |> Option.exists isFoe)
        | _ -> None

    let acts =
        own
        |> List.filter (fun action -> not (isBonus action.Kind || isWithBlow action.Kind || isFree action.Kind))

    let isStriking (action: PlannedAction) =
        match action.Kind with
        | Attack _ -> true
        | Cast(SpellId key, _) -> Spells.tryFind key |> Option.exists (fun spell -> spell.Level = 0)
        | _ -> false

    let uses (spell: Spells.SpellData, order) added = opening (Uses spell.Name) (added order)

    let spells =
        match acts with
        | _ when hasBonus -> []
        // Beside the one act.
        | [ act ] when isStriking act ->
            bonusSpells world input hero (foeOf act) act
            |> List.map (fun found -> uses found (fun order -> instead act [ order; act ]))
        // In place of a refusal or an easy check; the hero's other false refusals go with it.
        | acts ->
            let foe =
                acts |> List.tryPick foeOf |> Option.orElse (foesHere world |> List.map _.Id |> List.tryExactlyOne)

            match acts with
            | [] -> []
            | first :: _ ->
                bonusSpells world input hero foe first
                |> List.choose (fun (spell, order) ->
                    acts
                    |> List.tryFind (stoodFor world input hero spell)
                    |> Option.map (fun one ->
                        opening
                            (Uses spell.Name)
                            (instead one [ order ]
                             |> List.filter (fun action ->
                                 not (
                                     action.Actor = hero.Id
                                     && action.Kind.IsImpossible
                                     && stoodFor world input hero spell action
                                 )))))

    let act =
        match own with
        | [ { Kind = Cast(SpellId key, targets) } as order ] when isBonusCast order.Kind ->
            // Only when the words name the spell too: else nothing says that there are two acts.
            Spells.tryFind key
            |> Option.filter (named world input hero >> _.IsEmpty >> not)
            |> Option.bind (fun _ -> actBeside world input hero order targets)
            |> Option.map (fun (asked, act) -> opening asked (instead order [ order; act ]))
            |> Option.toList
        | _ -> []

    let withBlow =
        match own |> List.tryFind _.Kind.IsAttack with
        | None -> []
        | Some blow ->
            [ for key, naming in powers do
                  let entry = (Features.tryUsable key).Value
                  let has (other: Character) = Features.canUse other.Class other.Level entry
                  let isGiven = own |> List.exists (fun action -> usableOf action.Kind = Some entry)
                  let isRoom = entry.Timing <> Features.BonusAction || not hasBonus
                  let isOver = entry.Feature = Features.Rage && Sheet.raging hero

                  if
                      isRoom
                      && not (isGiven || isOver)
                      && (Mechanics.featureReady hero entry).IsOk
                      && ownWords world input hero has |> List.exists naming.IsMatch
                  then
                      let used =
                          { blow with
                              Kind = UseFeature(FeatureId key, None) }

                      opening (Uses entry.Name) (instead blow [ blow; used ]) ]

    spells @ act @ withBlow

/// The powers and Bonus Action spells that the Interpreter gave beside another order, and that the words name: it is offered Rage
/// for "the storm rages" too. Each with the orders without it.
let given (world: World) (input: string) (actions: PlannedAction list) =
    let spoken = Cues.outsideQuotes input

    actions
    |> List.choose (fun action ->
        let isBeside =
            actions |> List.exists (fun other -> other.Actor = action.Actor && other.Kind <> action.Kind)

        let name =
            match action.Kind with
            | UseFeature(FeatureId key, _) ->
                powers
                |> List.tryFind (fun (power, naming) -> power = key && naming.IsMatch spoken)
                |> Option.bind (fst >> Features.tryUsable)
                |> Option.map _.Name
            | Cast(SpellId key, _) when isBonusCast action.Kind ->
                Spells.tryFind key
                |> Option.filter (fun spell ->
                    nameOf spell :: Option.toList (verbs.TryFind key) |> List.exists _.IsMatch(spoken))
                |> Option.map _.Name
            | _ -> None

        name
        |> Option.filter (fun _ -> isBeside && List.contains action.Actor world.Party)
        |> Option.map (fun name ->
            { Hero = action.Actor
              Asked = Uses name
              Orders = actions |> List.filter (fun other -> not (obj.ReferenceEquals(other, action))) }))

/// The next thing that the orders may lack, by the player's words outside quotes, and that is not `asked` about yet.
let next (world: World) (input: string) (asked: (CharacterId * Asked) list) (actions: PlannedAction list) =
    let words = Cues.outsideQuotes input

    World.heroes world
    |> List.collect (openingsOf world words actions)
    |> List.tryFind (fun opening -> not (List.contains (opening.Hero, opening.Asked) asked))
