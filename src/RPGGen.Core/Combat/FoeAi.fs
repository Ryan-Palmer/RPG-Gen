/// Foe AI in code (#100): how a foe fights, who it targets, and when it breaks. Pure; no model call.
module RPGGen.Core.FoeAi

open FsToolkit.ErrorHandling
open RPGGen.Core.CombatOrders

/// How a combatant fights: its stat block's temperament (`Srd.temperament`; Disciplined without one).
let temperamentOf (world: World) (id: CharacterId) =
    world.Characters.TryFind id |> Option.bind _.StatBlock |> Srd.temperament

/// The downed party members here a Cruel foe may strike (#107: "clever or cruel foes may attack the fallen"), in
/// initiative order; none once nobody stands (the fight is over then).
let fallen (world: World) (combat: Combat) =
    if standingOn world combat PartySide |> List.isEmpty then
        []
    else
        combat.Order
        |> List.filter (fun combatant ->
            combatant.Side = PartySide
            && world.Characters.TryFind combatant.Id
               |> Option.exists (fun character -> character.Life = Down && character.Location = world.PartyLocation))

/// The last round in which a breath is used on a single hero too (#407): later it waits for two.
let private earlyRounds = 2

/// Whether a creature's breath is used up (#407). One that has never breathed has no pool.
let private isSpent (character: Character) =
    character.Resources.TryFind Srd.BreathPool |> Option.exists (fun pool -> pool.Current = 0)

/// Whether the last round page told that this creature draws in its breath (#443).
let private isDrawn (character: Character) =
    character.Resources.TryFind Srd.BreathSign |> Option.exists (fun pool -> pool.Current > 0)

/// The breath that would serve a foe in this round, as the world stands (#407, docs/design/dragon-breath.md section 3): it is
/// ready, the foe is not Far off, and two heroes stand or the fight is young. A rule, so no die is drawn.
let private servingIn round (world: World) (combat: Combat) (foe: Combatant) =
    let character = world.Characters[foe.Id]
    let caught = (standingOn world combat PartySide).Length

    Srd.breathOf character.StatBlock
    |> Option.filter (fun _ ->
        not (isSpent character)
        && foe.Zone <> Some Far
        && (caught >= 2 || (caught = 1 && round <= earlyRounds)))

/// The breath a foe uses this round, at Normal and Hard (`StoryDifficulty.breaths`): one that serves, and that the page
/// before showed coming (#443, `signs`). So no breath comes in a fight's first round, nor unseen in any other.
let private breathNow difficulty (world: World) (combat: Combat) (foe: Combatant) =
    servingIn combat.Round world combat foe
    |> Option.filter (fun _ -> StoryDifficulty.breaths difficulty <> Breaths.Never && isDrawn world.Characters[foe.Id])

let private breathBack (character: Character) = ResourceSet(character.Id, Srd.BreathPool, 1)

/// As a round ends (#407): a d6, from its own stream, for each standing foe whose breath is used up. This is the SRD's roll
/// "at the start of each of the monster's turns", made before the foes choose what to do. At Hard only: at Normal a foe has
/// one breath a fight, so no die is rolled.
let recharge (difficulty: StoryDifficulty option) (streamOf: CharacterId -> Rng) (world: World) =
    world.Combat
    |> Option.filter (fun _ -> StoryDifficulty.breaths difficulty = Breaths.Recharging)
    |> Option.map (fun combat -> standingOn world combat FoeSide)
    |> Option.defaultValue []
    |> List.choose (fun foe ->
        let character = world.Characters[foe.Id]

        Srd.breathOf character.StatBlock
        |> Option.filter (fun breath -> isSpent character && (streamOf foe.Id).Next 6 >= breath.RechargesOn)
        |> Option.map (fun _ -> breathBack character))

let private signGone (character: Character) = ResourceSet(character.Id, Srd.BreathSign, 0)

/// As a round ends (#443, docs/design/dragon-breath.md section 4): each standing foe that can act and whose breath serves in the
/// next round draws it in, and the page tells it (`Slice.facts`). The sign of one whose breath no longer serves is gone, so
/// a later breath is shown again.
let signs (difficulty: StoryDifficulty option) (world: World) =
    match world.Combat with
    | Some combat when StoryDifficulty.breaths difficulty <> Breaths.Never ->
        standingOn world combat FoeSide
        |> List.choose (fun foe ->
            let character = world.Characters[foe.Id]

            if Sheet.canAct character && (servingIn (combat.Round + 1) world combat foe).IsSome then
                Some(
                    ResourceGranted(
                        foe.Id,
                        Srd.BreathSign,
                        { Current = 1
                          Max = 1
                          Recharge = Never }
                    )
                )
            elif isDrawn character then
                Some(signGone character)
            else
                None)
    | _ -> []

/// A fight begins with every breath ready (#407): outside a fight it comes back within moments. None has been shown yet.
let freshBreaths (world: World) (foes: CharacterId list) =
    foes
    |> List.choose world.Characters.TryFind
    |> List.collect (fun foe ->
        [ if isSpent foe then
              breathBack foe
          if isDrawn foe then
              signGone foe ])

/// The foes' orders this round, chosen by code (#100), for every foe who can act and has no order: a weighted,
/// seeded pick among the party members it could strike (`Tactics.target`, by its temperament), drawn from the
/// foe's own stream (`streamOf`, the instance the round then plays with) and only when there is a real choice. The
/// foes choose in initiative order. A Pack foe follows the first of its stat block to choose this round (one draw
/// for the pack). A foe whose breath serves (`breathNow`, by the story's difficulty) breathes and picks nobody. A foe with
/// nobody to strike gets nothing here (`withDefaults` makes it dodge). A foe's aim comes first (#399, `Aims`): one that wants
/// the party gone holds its blow as they leave, and one robber goes for a fallen hero's things. Orders already given count toward the spread.
let foeOrders
    (difficulty: StoryDifficulty option)
    (streamOf: CharacterId -> Rng)
    (world: World)
    (combat: Combat)
    (lastRound: PlannedAction list)
    (orders: PlannedAction list)
    =
    let already = orders |> List.map _.Actor |> Set.ofList
    let name id = world.Characters.TryFind id |> Option.map _.Name |> Option.defaultValue (Id.character id)

    let struck attacker target =
        lastRound |> List.exists (fun action -> action.Actor = attacker && blowAt action.Kind = Some target)

    let given =
        orders
        |> List.choose (fun order ->
            match order.Kind with
            | Attack(target, _) when
                combatantOf combat order.Actor |> Option.exists (fun combatant -> combatant.Side = FoeSide)
                ->
                Some target
            | _ -> None)
        |> List.countBy id
        |> Map.ofList

    let standingMembers = standingOn world combat PartySide
    let weakest = foeTarget world combat
    let downed = fallen world combat

    let able =
        combat.Order
        |> List.filter (fun combatant ->
            combatant.Side = FoeSide
            && not (already.Contains combatant.Id)
            && standing world combatant.Id
            && world.Characters.TryFind combatant.Id |> Option.exists Sheet.canAct
            && (outOfFight world combatant).IsNone)

    let robbery = Aims.robberyOrder world combat

    let byAim: PlannedAction list =
        able
        |> List.choose (fun foe ->
            if Aims.holdsBlow world combat orders foe.Id then
                Some
                    { Actor = foe.Id
                      Intent = $"{name foe.Id} lets them go"
                      Kind = Dodge "lets the party go" }
            else
                robbery
                |> Option.filter (fun order -> order.Actor = foe.Id)
                |> Option.orElse (Aims.runOrder world combat foe.Id))

    let choosing =
        able |> List.filter (fun foe -> not (byAim |> List.exists (fun order -> order.Actor = foe.Id)))

    let _, _, picked =
        choosing
        |> List.fold
            (fun (assigned: Map<CharacterId, int>, packs: Map<string, CharacterId>, picked) foe ->
                let temperament = temperamentOf world foe.Id
                let block = world.Characters[foe.Id].StatBlock |> Option.defaultValue ""
                let spread = spreadTarget world combat lastRound assigned foe.Id

                // Only a Cruel foe gives the downed any weight (`Tactics.weight`).
                let candidates =
                    [ for down, members in [ false, standingMembers; true, downed ] do
                          for partyMember in members ->
                              { Id = partyMember.Id
                                Down = down
                                Weakest = Some partyMember.Id = weakest
                                StruckMe = struck partyMember.Id foe.Id
                                Spread = Some partyMember.Id = spread } ]

                let choice =
                    match temperament, packs.TryFind block with
                    | _ when (breathNow difficulty world combat foe).IsSome -> None
                    | Srd.Pack, Some target -> Some target
                    | _ -> Tactics.target (streamOf foe.Id) temperament candidates

                match breathNow difficulty world combat foe, choice with
                | Some breath, _ ->
                    let order: PlannedAction =
                        { Actor = foe.Id
                          Intent = $"{name foe.Id} breathes its {breath.Name} at the party"
                          Kind = Breathe breath.Name }

                    assigned, packs, picked @ [ order ]
                | None, None -> assigned, packs, picked
                | None, Some target ->
                    let onTheFallen = downed |> List.exists (fun partyMember -> partyMember.Id = target)

                    let intent =
                        if onTheFallen then
                            $"{name foe.Id} strikes at the fallen {name target}"
                        else
                            $"{name foe.Id} attacks {name target}"

                    let order: PlannedAction =
                        { Actor = foe.Id
                          Intent = intent
                          Kind = Attack(target, None) }

                    assigned.Add(target, (assigned.TryFind target |> Option.defaultValue 0) + 1),
                    (if temperament = Srd.Pack && not (packs.ContainsKey block) then
                         packs.Add(block, target)
                     else
                         packs),
                    picked @ [ order ])
            (given, Map.empty, [])

    byAim @ picked

/// The foe in the fight with the most stat-block XP, if one has strictly more than every other (a bandit captain
/// among bandits); None with one foe, or with a tie at the top.
let leader (world: World) (combat: Combat) =
    let xp id =
        world.Characters.TryFind id
        |> Option.bind _.StatBlock
        |> Option.bind Srd.tryStatBlock
        |> Option.map _.Xp
        |> Option.defaultValue 0

    match
        combat.Order
        |> List.filter (fun combatant -> combatant.Side = FoeSide)
        |> List.map (fun combatant -> xp combatant.Id, combatant.Id)
        |> List.sortByDescending fst
    with
    | (top, id) :: (next, _) :: _ when top > next -> Some id
    | _ -> None

/// The first unlocked way out of here (hidden ones too: the foes know their ground); none for a foe that is Grappled or
/// Restrained (#360).
let private wayOut (world: World) (foe: Character) =
    Some world.PartyLocation
    |> Option.filter (fun _ -> not (Sheet.held foe))
    |> Option.bind world.Locations.TryFind
    |> Option.bind (fun location -> location.Exits |> List.tryFind (fun exit -> not (exit.Tags.Contains "locked")))
    |> Option.map _.To

/// The events of a foe whose nerve is gone: it runs, yields, or fights on (none).
let private breaks (rng: Rng) (world: World) (foe: Character) (zone: Zone option) =
    match Tactics.broken rng (temperamentOf world foe.Id) (zone = Some Close) (wayOut world foe) with
    | Flees toward ->
        // With a hero's gold on it, it is a robber who got away (#399).
        let how = if world.Stolen.ContainsKey foe.Id then LeftHow.Robbed else LeftHow.Fled
        [ CombatantLeft(foe.Id, how); CharacterMoved(foe.Id, toward) ]
    | Yields -> [ AttitudeChanged(foe.Id, Indifferent) ]
    | FightsOn -> []

/// How each foe still fighting ends a fight the heroes have won (#401), in initiative order: a held or helpless one is
/// the heroes' captive (it yields), the rest do as their broken morale would have it (`breaks`), and one that will not
/// run or yield (the mindless, a beast with no way out) is struck down. No dice are shown for it. Nothing when that would
/// strike dead a foe with more than half its HP: the fight goes on.
let overcome (streamOf: CharacterId -> Rng) (world: World) (fight: Combat) =
    let ends (combatant: Combatant) =
        let foe = world.Characters[combatant.Id]

        let gaveUp =
            if temperamentOf world foe.Id = Srd.Mindless then []
            elif Sheet.held foe || not (Sheet.canAct foe) then [ AttitudeChanged(foe.Id, Indifferent) ]
            else breaks (streamOf foe.Id) world foe combatant.Zone

        if not gaveUp.IsEmpty then
            Some gaveUp
        elif 2 * foe.Hp.Current > foe.Hp.Max then
            None
        else
            Some
                [ Damaged(
                      foe.Id,
                      foe.Hp.Current + foe.Hp.Temp,
                      Bludgeoning,
                      "the heroes' last blows",
                      { foe.Hp with Current = 0; Temp = 0 }
                  )
                  LifeChanged(foe.Id, Dead) ]

    standingOn world fight FoeSide
    |> List.traverseOptionM ends
    |> Option.map List.concat
    |> Option.defaultValue []

/// Morale at the round's end (#100), from the world the round began with (`before`) and ended with (`after`): each
/// foe still standing, Hostile and able to act whose temperament says so (`Tactics.checksMorale`) makes a DC 10
/// Wisdom save from its own stream when it dropped to half its HP or fewer this round, or when its leader (`leader`)
/// fell this round. Each trigger happens once, so a foe that holds is not asked again next round. On a failure:
/// a fleeing foe leaves the fight and the place (`CombatantLeft Fled`, then `CharacterMoved` through the first
/// unlocked way out, hidden ones included: the foes know their ground); a yielding one turns Indifferent (out of
/// the fight but in the order, so it counts for the fight's XP, as #101). Returns the saves and the events, in
/// initiative order. Nothing once the fight has ended this round (the party fled or yielded), and nothing when no
/// party member stands (#159: the foes have won; `close` ends it PartyFell and stabilises the dying).
/// `moraleWith` the story's difficulty (#154): it sets the share of HP that bloodies (`Tactics.bloodiedAt`).
/// A beast that hunts to eat (#399) leaves when it is bloodied, with no save.
/// `demanded`: the foes a hero's won act told to give up (#398): each that is not mindless saves too when it has half its
/// HP or fewer, or is the last left of several.
let moraleWith
    (difficulty: StoryDifficulty option)
    (streamOf: CharacterId -> Rng)
    (demanded: CharacterId list)
    (before: World)
    (after: World)
    =
    let share = Tactics.bloodiedAt difficulty

    match before.Combat, after.Combat with
    | Some fight, Some current when not (standingOn after current PartySide).IsEmpty ->
        let boss = leader before fight

        let leaderFell =
            boss
            |> Option.exists (fun id ->
                standing before id
                && after.Characters.TryFind id |> Option.exists (fun character -> character.Life <> Alive))

        let lastOfSeveral =
            let foes = fight.Order |> List.filter (fun combatant -> combatant.Side = FoeSide)
            let ran = fight.Fled |> Option.defaultValue []
            // Whoever left with their loot is on no list of the fight, but had an aim in it (#399).
            let robbed = before.FoeAims |> Map.keys |> Seq.toList

            ((foes |> List.map _.Id) @ ran @ robbed |> List.distinct).Length > 1
            && (standingOn after current FoeSide).Length = 1

        // The fallen leader is not standing, so it never checks.
        fight.Order
        |> List.filter (fun combatant -> combatant.Side = FoeSide)
        |> List.fold
            (fun (world: World, rolls, events) combatant ->
                let bloodied =
                    match before.Characters.TryFind combatant.Id, world.Characters.TryFind combatant.Id with
                    | Some was, Some now -> Tactics.crossed share now.Hp.Max was.Hp.Current now.Hp.Current
                    | _ -> false

                let temperament = temperamentOf world combatant.Id
                // A beast breaks off when it is hurt; the mindless never do.
                let hunts = temperament = Srd.Pack && Aims.of' world combatant.Id = Some FoeAim.Feed
                let current = world.Combat |> Option.defaultValue fight

                let leaves =
                    match world.Characters.TryFind combatant.Id with
                    | Some foe when hunts && bloodied && standing world foe.Id && Sheet.canAct foe ->
                        breaks (streamOf foe.Id) world foe combatant.Zone
                    | _ -> []

                match world.Characters.TryFind combatant.Id, combatantOf current combatant.Id with
                | Some _, Some _ when not leaves.IsEmpty -> Evolve.fold world leaves, rolls, events @ leaves
                | Some foe, Some now when
                    standing world foe.Id
                    && foe.Attitude = Hostile
                    && Sheet.canAct foe
                    && (Tactics.checksMorale temperament bloodied leaderFell
                        || List.contains foe.Id demanded
                           && temperament <> Srd.Mindless
                           && not (Edges.steeled current foe.Id)
                           && (2 * foe.Hp.Current <= foe.Hp.Max || lastOfSeveral))
                    ->
                    let rng = streamOf foe.Id
                    let save = Checks.checkDc rng world foe (SavingThrow Wisdom) Tactics.moraleDc Normal

                    let broke =
                        match save with
                        | Checked(_, _, _, _, false) -> breaks rng world foe now.Zone
                        // It held when told to give up, and is not asked again.
                        | _ when List.contains foe.Id demanded ->
                            [ EdgeWon
                                  { On = foe.Id
                                    Kind = EdgeKind.Steeled
                                    By = foe.Id
                                    EndsAfterRound = System.Int32.MaxValue } ]
                        | _ -> []

                    Evolve.fold world broke, rolls @ [ save ], events @ broke
                | _ -> world, rolls, events)
            (after, [], [])
        |> fun (_, rolls, events) -> rolls, events
    | _ -> [], []
