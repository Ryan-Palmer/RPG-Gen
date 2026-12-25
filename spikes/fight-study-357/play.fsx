// #357: whole fights played by Core alone, at fixed seeds. The parties are made by the wizard's own rules (Creation), the
// foes come from the encounter budget (Encounter). No model. Loaded by sim.fsx.
#load "../refs.fsx"

open RPGGen.Core

// The machine is shared: below-normal priority (and at most six threads, in sim.fsx).
System.Diagnostics.Process.GetCurrentProcess().PriorityClass <- System.Diagnostics.ProcessPriorityClass.BelowNormal

let get result =
    match result with
    | Ok value -> value
    | Error error -> failwithf "%A" error

// ---------- parties ----------

let allClasses = Srd.classes |> List.map _.Key

let private mainAbility =
    function
    | "barbarian" | "fighter" | "paladin" -> Strength
    | "monk" | "ranger" | "rogue" -> Dexterity
    | "cleric" | "druid" -> Wisdom
    | "wizard" -> Intelligence
    | _ -> Charisma

let private hero index classKey : Creation.PcChoice =
    let data = (Srd.tryClass classKey).Value
    let skills = data.SkillChoices |> List.truncate data.SkillCount

    { Name = $"Hero{index} {classKey}"
      Pronouns = Some Pronouns.They
      Concept = classKey
      Looks = classKey
      Class = classKey
      Array = (Creation.suggested classKey).Value
      Plus2 = mainAbility classKey
      Plus1 = Constitution
      Skills = skills
      Expertise = skills |> List.truncate (Creation.expertiseCount classKey) }

let private levelled (level: int) (world: World) =
    if level = 1 then
        world
    else
        world.Party
        |> List.collect (fun id -> Xp.gain world.Characters[id] (Srd.xpForLevel[level - 1]))
        |> Evolve.fold world

/// A party of these classes at `level`, rested, with their hit points at `health` of the most; a place with a way out.
let party (level: int) (health: float) (classes: string list) =
    let choice: Creation.WorldChoice =
        { Title = "Fights"; Genre = "fantasy"; Tone = ""; Magic = ""; Limits = ""; ArtStyle = "ink"; Place = "Glade"
          PlaceDescription = "A glade"; PlaceLooks = "A glade"; Weather = "clear"; StartHour = 10
          Party = classes |> List.mapi hero }

    let opened = get (Creation.opening choice) |> Setup.opening |> get |> Evolve.fold Evolve.empty |> levelled level
    let beyond = LocationId "beyond"

    let world =
        [ LocationCreated { Id = beyond; Name = "Beyond"; Description = ""; Visual = ""; Exits = []; Tags = Set.empty }
          ExitAdded(opened.PartyLocation, { To = beyond; Label = "a path"; Tags = Set.empty }) ]
        |> Evolve.fold opened

    { world with
        Characters =
            world.Characters
            |> Map.map (fun id one ->
                if one.Level <> level || one.Hp.Current <> one.Hp.Max then failwithf "%A is not level %d at full health" id level
                { one with Hp = { one.Hp with Current = max 1 (int (float one.Hp.Max * health)) } }) }

/// Names with nothing in common: "bandit 0" and "bandit 1" would be the same bandit to `Decide`.
let private foeNames = [ "Ash"; "Birch"; "Cedar"; "Dogwood"; "Elder"; "Fir"; "Gorse"; "Hazel" ]

/// The party's place with these foes in it, Hostile.
let withFoes (foes: string list) (world: World) =
    let context: Decide.Context =
        { Rng = Rng.fixedRolls [ 4 ]; AttackedThisPage = Set.empty; Denials = None; MayStopFighting = Set.empty
          RoundPage = false; Budget = Decide.Budget.Unchecked }

    let create index block =
        CreateCharacter
            { Name = foeNames[index]; Pronouns = Some Pronouns.It; Concept = block; Visual = block; Description = block
              StatBlock = Some block; Attitude = Hostile; Place = Place "here"; Carrying = [] }

    // Three at a time: a page may not create more.
    foes
    |> List.mapi create
    |> List.chunkBySize 3
    |> List.fold
        (fun world ops ->
            let after, _, rejected = Decide.applyOps context world ops
            if not rejected.IsEmpty then failwithf "%A" rejected
            after)
        world

// ---------- players ----------

type Player =
    /// The first act is an attack with the weapon in hand; after that code's default (the same again) plays.
    | Plain
    /// A player who knows the sheet: the class's best attack or spell, its features, and healing when hurt.
    | Able
    /// `Plain`, but each hero does something else (looks, talks, waits) on half of their turns.
    | Hesitant
    /// `Able`, and the party leaves when a hero is down or at a third of their hit points.
    | Careful
    /// The party leaves on the first round.
    | Runner
    /// `Careful`, but every hero strikes as the party leaves (#399).
    | Parting

let private weaponOf (world: World) (who: Character) =
    World.itemsHeldBy who.Id world
    |> List.filter (fun item -> item.Kind.IsWeapon && who.Equipped.Contains item.Id)
    |> List.tryHead
    |> Option.map _.Id

let private left (who: Character) pool = who.Resources.TryFind pool |> Option.map _.Current |> Option.defaultValue 0

/// The highest slot level this caster still has for a spell of `level`.
let private slotFor (who: Character) (spell: Spells.SpellData) =
    if spell.Level = 0 then Some 0
    elif left who Spellcasting.pactPool > 0 then
        Some(Spellcasting.pactSlotLevel who.Level) |> Option.filter (fun slot -> slot >= spell.Level)
    else [ spell.Level .. 9 ] |> List.tryFind (fun slot -> left who (Spellcasting.slotPool slot) > 0)

let private mean (dice: Dice) = float dice.Count * float (dice.Sides + 1) / 2.0 + float dice.Bonus

/// What an act is worth against these foes: rough hit points taken, capped by what they have.
let private worthOfSpell (who: Character) (foes: Character list) (spell: Spells.SpellData) =
    let casting = 3.0
    let toHit (foe: Character) = min 0.95 (max 0.05 ((21.0 + casting + 2.0 - float foe.ArmorClass) / 20.0))
    let rays = if spell.Key = "eldritch-blast" && who.Level >= 5 then 2.0 else 1.0
    let grown = if spell.Level = 0 && who.Level >= 5 && spell.Key <> "eldritch-blast" then 2.0 else 1.0
    let cap (foe: Character) amount = min amount (float foe.Hp.Current + 2.0)

    let first = foes |> List.truncate 1

    let aimed =
        match spell.Targets with
        | Spells.Area -> foes
        | _ -> first

    let worth =
        match spell.Effect with
        | Spells.SpellAttack attack ->
            aimed |> List.sumBy (fun foe -> cap foe (toHit foe * mean attack.Damage.Dice * float attack.Rays * rays * grown))
        | Spells.ForcedSave { Damage = Some damage; Half = half } ->
            aimed |> List.sumBy (fun foe -> cap foe ((if half then 0.8 else 0.6) * mean damage.Dice * grown))
        | Spells.AutoHit(damage, darts) -> aimed |> List.sumBy (fun foe -> cap foe (mean damage.Dice * float darts))
        | _ -> 0.0

    worth, aimed |> List.map _.Id

let private able (world: World) (who: Character) (foes: Character list) : ActionKind list =
    let known = who.Spells |> Option.defaultValue Set.empty |> Set.toList |> List.choose Spells.tryFind
    let foe = foes.Head
    let party = world.Party |> List.map (fun id -> world.Characters[id])
    let hurt share (one: Character) = one.Life <> Dead && float one.Hp.Current <= share * float one.Hp.Max

    let feature key pool target = if left who pool > 0 then [ UseFeature(FeatureId key, target) ] else []

    let bonus =
        match who.Class with
        | Some "barbarian" when not (Sheet.raging who) -> feature "rage" Features.Pools.rage None
        | Some "fighter" when hurt 0.5 who -> feature "second-wind" Features.Pools.secondWind None
        | Some "monk" when who.Level >= 2 -> feature "flurry-of-blows" Features.Pools.focusPoints (Some foe.Id)
        | Some "paladin" ->
            party
            |> List.filter (hurt 0.34)
            |> List.sortBy _.Hp.Current
            |> List.tryHead
            |> Option.map (fun one -> feature "lay-on-hands" Features.Pools.layOnHands (Some one.Id))
            |> Option.defaultValue []
        | _ -> []

    let heal =
        known
        |> List.filter (fun spell -> spell.Effect.IsHealing && spell.Level = 1 && (slotFor who spell).IsSome)
        |> List.sortBy (fun spell -> if spell.Key = "cure-wounds" then 0 else 1)
        |> List.tryHead
        |> Option.bind (fun spell ->
            party
            |> List.filter (hurt 0.34)
            |> List.sortBy _.Hp.Current
            |> List.tryHead
            |> Option.map (fun one -> Cast(SpellId spell.Key, [ one.Id ])))

    let blow =
        let weapon = weaponOf world who
        let line = Sheet.attackWith world who weapon
        let sneak = if who.Class = Some "rogue" && party.Length > 1 then 3.5 * float (Features.sneakAttackDice who.Level) else 0.0
        let chance = min 0.95 (max 0.05 ((21.0 + float line.ToHit - float foe.ArmorClass) / 20.0))
        chance * (mean line.Damage + sneak), Attack(foe.Id, weapon)

    let spells =
        known
        |> List.filter (fun spell -> (slotFor who spell).IsSome)
        |> List.map (fun spell ->
            let worth, targets = worthOfSpell who foes spell
            worth, Cast(SpellId spell.Key, targets))

    let act = heal |> Option.defaultWith (fun () -> blow :: spells |> List.maxBy fst |> snd)
    bonus @ [ act ]

let private losing (world: World) =
    let party = world.Party |> List.map (fun id -> world.Characters[id]) |> List.filter (fun one -> one.Life <> Dead)
    party |> List.exists (fun one -> one.Life = Down || float one.Hp.Current <= float one.Hp.Max / 3.0)

/// The orders the player gives this round; anyone left out has code's default.
let private orders player (mood: Rng) round (world: World) (foes: Character list) : PlannedAction list =
    let up = world.Party |> List.map (fun id -> world.Characters[id]) |> List.filter Sheet.canAct
    let order (who: Character) kind : PlannedAction = { Actor = who.Id; Intent = "acts"; Kind = kind }

    match player with
    | Runner -> up |> List.map (fun who -> order who (Flee(LocationId "beyond")))
    | Careful when round > 1 && losing world -> up |> List.map (fun who -> order who (Flee(LocationId "beyond")))
    | Parting when round > 1 && losing world ->
        up |> List.collect (fun who -> [ order who (Attack(foes.Head.Id, weaponOf world who)); order who (Flee(LocationId "beyond")) ])
    | Careful
    | Parting
    | Able -> up |> List.collect (fun who -> able world who foes |> List.map (order who))
    | Plain ->
        // The target of last round may have fallen: a new attack, as a player would write.
        up |> List.map (fun who -> order who (Attack(foes.Head.Id, weaponOf world who)))
    | Hesitant ->
        up
        |> List.map (fun who ->
            if round > 1 && mood.Next 2 = 1 then
                order who (NoRoll "waits")
            else
                order who (Attack(foes.Head.Id, weaponOf world who)))

// ---------- fights ----------

type Fight =
    { End: FightEnd option
      Rounds: int
      Downs: int
      Deaths: int
      /// Rounds in which nobody on either side lost a hit point.
      Blank: int
      /// A hero went from more than three quarters of their hit points to 0 in one round.
      FromFull: bool
      /// The most of the party's hit points lost in one round, as a share of all of them.
      WorstRound: float
      /// The share of the party's hit points left at the end.
      Left: float
      /// Foes that broke (fled or yielded), foes that a hero felled.
      Broke: int
      Felled: int
      Refused: int
      /// Turns of heroes lost: down, or stood up and could only close in.
      Lost: int
      HeroTurns: int
      Fallen: string list
      /// #399: a robber took the gold; got away with it; rounds in which a foe let the party go; beasts that left to live.
      Robbed: bool
      GotAway: bool
      LetGo: int
      Hunted: int }

let limit = 40

let playFrom (ambushed: bool) player (difficulty: StoryDifficulty option) (start: World) (seed: uint64) =
    let foeIds = Encounter.foesAt start start.PartyLocation |> List.map _.Id
    let isHero id = List.contains id start.Party
    let mood = Rng.forKey seed 0 "mood"
    let health (world: World) = world.Party |> List.sumBy (fun id -> world.Characters[id].Hp.Current)
    let most = start.Party |> List.sumBy (fun id -> start.Characters[id].Hp.Max)

    let begun =
        if ambushed then
            Evolve.fold start (fst (Combat.ambush seed 1 start [ StartFight(foeIds, false, "an attack") ]))
        else
            start

    let rec go (world: World) (last: PlannedAction list) round (soFar: Fight) =
        let foes =
            match world.Combat with
            | Some fight ->
                CombatOrders.standingOn world fight FoeSide
                |> List.sortBy (fun one -> (if one.Zone = Some Close then 0 else 1), world.Characters[one.Id].Hp.Current)
                |> List.map (fun one -> world.Characters[one.Id])
            | None -> foeIds |> List.map (fun id -> world.Characters[id])

        let given = orders player mood round world foes
        let arrivals = if world.Combat.IsNone then foeIds |> List.mapi (fun index id -> id, (if index = 0 then Close else Near)) else []

        match Combat.playRoundWith difficulty seed (round + 1) world arrivals last given with
        | None -> failwith "no fight"
        | Some played ->
            let closing = Combat.close played.Outcome.World
            let after = Evolve.fold played.Outcome.World closing
            let events = played.Outcome.Events @ closing
            let count test = events |> List.filter test |> List.length
            let fell = events |> List.choose (function LifeChanged(who, life) when isHero who && life <> Alive -> Some who | _ -> None)

            let hurt =
                events |> List.exists (function Damaged(_, amount, _, _, _) -> amount > 0 | _ -> false)

            let turns = played.Outcome.Turns |> List.filter (fst >> isHero)

            let soFar =
                { End = closing @ played.Outcome.Events |> List.tryPick (function FightEnded how -> Some how | _ -> None)
                  Rounds = round
                  Downs = soFar.Downs + count (function LifeChanged(who, Down) -> isHero who | _ -> false)
                  Deaths = soFar.Deaths + count (function LifeChanged(who, Dead) -> isHero who | _ -> false)
                  Blank = soFar.Blank + (if hurt then 0 else 1)
                  FromFull =
                    soFar.FromFull
                    || fell |> List.exists (fun who -> 4 * world.Characters[who].Hp.Current > 3 * world.Characters[who].Hp.Max)
                  WorstRound = max soFar.WorstRound (float (health world - health after) / float most)
                  Left = float (health after) / float most
                  Broke =
                    soFar.Broke
                    + count (function
                        | CombatantLeft(_, LeftHow.Fled) -> true
                        | AttitudeChanged(who, Indifferent) -> not (isHero who)
                        | _ -> false)
                  Felled = soFar.Felled + count (function LifeChanged(who, Dead) -> not (isHero who) | _ -> false)
                  Refused =
                    soFar.Refused
                    + (played.Outcome.Rolls |> List.filter (function Refused(who, _) -> isHero who | _ -> false) |> List.length)
                  Lost =
                    soFar.Lost
                    + (turns
                       |> List.filter (fun (_, rolls) ->
                           rolls |> List.exists (function Skipped _ | DeathSave _ | Closed _ -> true | _ -> false))
                       |> List.length)
                  HeroTurns = soFar.HeroTurns + turns.Length
                  Fallen = soFar.Fallen @ (fell |> List.map (fun who -> start.Characters[who].Class.Value))
                  Robbed =
                    soFar.Robbed
                    || events |> List.exists (function
                        | PurseTaken _ -> true
                        | _ -> false)
                  GotAway =
                    soFar.GotAway
                    || events |> List.exists (function
                        | CombatantLeft(_, LeftHow.Robbed) -> true
                        | _ -> false)
                  LetGo =
                    soFar.LetGo
                    + (if played.Orders |> List.exists (fun order -> order.Kind = Dodge "lets the party go") then 1 else 0)
                  Hunted =
                    soFar.Hunted
                    + count (function
                        | CombatantLeft(who, LeftHow.Fled) -> start.FoeAims.TryFind who = Some FoeAim.Feed
                        | _ -> false) }

            if soFar.End.IsSome || round = limit then soFar else go after played.Orders (round + 1) soFar

    go begun [] 1
        { End = None; Rounds = 0; Downs = 0; Deaths = 0; Blank = 0; FromFull = false; WorstRound = 0.0; Left = 1.0; Broke = 0
          Felled = 0; Refused = 0; Lost = 0; HeroTurns = 0; Fallen = []; Robbed = false; GotAway = false; LetGo = 0; Hunted = 0 }

let play player difficulty start seed = playFrom false player difficulty start seed

// ---------- encounters by the budget ----------

let xpOf key = (Srd.tryStatBlock key).Value.Xp

/// Bands of creatures that belong together, as a leader and its followers (a leader None: all of one kind).
let private bands =
    [ for block in Srd.statBlocks do None, block.Key
      Some "bandit-captain", "bandit"
      Some "ogre", "goblin-warrior"
      Some "scout", "bandit"
      Some "scout", "guard"
      Some "priest-acolyte", "cultist"
      Some "skeleton", "zombie"
      Some "wolf", "goblin-warrior" ]

/// The line-ups that spend a budget: each band with as many as fit (and fit the fight's eight), if it spends at least
/// two thirds of it. When no band can (the budget is past eight of the weak), the dearest there is.
let lineUps (budget: int) (heroes: int) =
    let room = 8 - heroes

    [ for leader, follower in bands do
          let led = leader |> Option.map xpOf |> Option.defaultValue 0
          let count = min (room - (if leader.IsSome then 1 else 0)) ((budget - led) / xpOf follower)

          if led <= budget && count > 0 then
              let foes = Option.toList leader @ List.replicate count follower
              if 3 * (List.sumBy xpOf foes) >= 2 * budget then foes ]

/// One foe over the budget and within its ceiling: the chapter's one.
let bosses (budget: int) =
    Srd.statBlocks |> List.filter (fun block -> block.Xp > budget && block.Xp <= Encounter.ceiling budget) |> List.map (fun block -> [ block.Key ])

let lone (budget: int) = Srd.statBlocks |> List.filter (fun block -> block.Xp <= budget) |> List.map (fun block -> [ block.Key ])

let nameOf (foes: string list) =
    foes |> List.countBy id |> List.map (fun (block, count) -> if count = 1 then block else $"{count} {block}") |> String.concat " + "

// ---------- figures ----------

let percent test (fights: Fight list) = 100.0 * float (fights |> List.filter test |> List.length) / float (max 1 fights.Length)
let won (fight: Fight) = fight.End = Some FightEnd.Won || fight.End = Some FightEnd.Routed
let lost (fight: Fight) = fight.End = Some FightEnd.PartyFell
let fled (fight: Fight) = fight.End = Some FightEnd.Fled
let died (fight: Fight) = fight.Deaths > 0
let downed (fight: Fight) = fight.Downs + fight.Deaths > 0
let inline average pick (fights: Fight list) = if fights.IsEmpty then nan else fights |> List.averageBy (pick >> float)

/// The value at a share of the sorted list.
let inline at share pick (fights: Fight list) =
    if fights.IsEmpty then nan
    else fights |> List.map (pick >> float) |> List.sort |> fun sorted -> sorted[int (share * float (sorted.Length - 1))]

let difficulties = [ StoryDifficulty.Gentle; StoryDifficulty.Normal; StoryDifficulty.Hard ]
let budgetOf difficulty world = Encounter.budget (Encounter.tierFor (Some difficulty)) world
