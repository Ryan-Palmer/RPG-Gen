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
        allOn combat PartySide
        |> List.filter (fun combatant ->
            world.Characters.TryFind combatant.Id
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
/// the party gone holds its blow as they leave. Orders already given count toward the spread.
let foeOrders
    (difficulty: StoryDifficulty option)
    (streamOf: CharacterId -> Rng)
    (world: World)
    (combat: Combat)
    (lastRound: PlannedAction list)
    (orders: PlannedAction list)
    =
    let already = orders |> List.map _.Actor |> Set.ofList
    let name = World.characterName world
    let standingMembers = standingOn world combat PartySide
    let weakest = foeTarget world combat
    let downed = fallen world combat

    let able =
        standingOn world combat FoeSide
        |> List.filter (fun combatant ->
            not (already.Contains combatant.Id) && Sheet.canAct world.Characters[combatant.Id])

    let holding, choosing = able |> List.partition (fun foe -> Aims.holdsBlow world combat orders foe.Id)

    let held: PlannedAction list =
        [ for foe in holding ->
              if Aims.of' world foe.Id = Some FoeAim.Rob then
                  { Actor = foe.Id
                    Intent = $"{name foe.Id} strikes no blow and waits for the gold"
                    Kind = Dodge "is paid" }
              else
                  { Actor = foe.Id
                    Intent = $"{name foe.Id} lets them go"
                    Kind = Dodge "lets the party go" } ]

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
                                StruckMe = attackedLast lastRound partyMember.Id foe.Id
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

                    sentToo target assigned,
                    (if temperament = Srd.Pack && not (packs.ContainsKey block) then
                         packs.Add(block, target)
                     else
                         packs),
                    picked @ [ order ])
            (sentAt combat orders, Map.empty, [])

    held @ picked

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
        allOn combat FoeSide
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
    | Flees toward -> [ CombatantLeft(foe.Id, LeftHow.Fled); CharacterMoved(foe.Id, toward) ]
    | Yields -> [ AttitudeChanged(foe.Id, Indifferent) ]
    | FightsOn -> []

/// A band goes one way (docs/design/gangs.md): what its leader does with a broken nerve, or the first who can run, all of
/// them do. One who is held or cannot act gives up where the others run.
let private breaksAsOne (rng: Rng) (world: World) (members: (Character * Zone option) list) =
    let free, stuck = members |> List.partition (fun (foe, _) -> not (Sheet.held foe) && Sheet.canAct foe)

    let yields (foe: Character) = [ AttitudeChanged(foe.Id, Indifferent) ]

    match free @ stuck with
    | [] -> []
    | (first, zone) :: _ ->
        let lead = breaks rng world first zone

        let toward =
            lead
            |> List.tryPick (function
                | CharacterMoved(_, toward) -> Some toward
                | _ -> None)

        match lead, toward with
        | [], _ -> []
        | _, None -> members |> List.collect (fst >> yields)
        | _, Some toward ->
            (free
             |> List.collect (fun (foe, _) -> [ CombatantLeft(foe.Id, LeftHow.Fled); CharacterMoved(foe.Id, toward) ]))
            @ (stuck |> List.collect (fst >> yields))

/// The members of a band who are in the fight's order, its leader first.
let private ofBand (fight: Combat) (band: Band) = World.bandMembers band |> List.filter (inOrder fight)

let private stillFights (world: World) (id: CharacterId) =
    standing world id
    && not (Spare.isKnockedOut world id)
    && world.Characters.TryFind id
       |> Option.exists (fun foe -> foe.Attitude = Hostile && not (World.isBound world foe))

/// The bands who are several in this fight, each with its members in it.
let private bandsIn (world: World) (fight: Combat) =
    world.Bands
    |> List.map (fun band -> band, ofBand fight band)
    |> List.filter (fun (_, members) -> members.Length > 1)

/// Half of them are down or gone.
let private isHalved (world: World) (members: CharacterId list) =
    2 * (members |> List.filter (stillFights world)).Length <= members.Length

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

    let foes = standingOn world fight FoeSide

    // A band runs or gives up together.
    let banded =
        bandsIn world fight
        |> List.choose (fun (_, members) ->
            let theirs =
                members
                |> List.choose (fun id -> foes |> List.tryFind (fun foe -> foe.Id = id))
                |> List.map (fun foe -> world.Characters[foe.Id], foe.Zone)

            match theirs with
            | (first, _) :: _ when temperamentOf world first.Id <> Srd.Mindless ->
                match breaksAsOne (streamOf first.Id) world theirs with
                | [] -> None
                | gone -> Some(theirs |> List.map (fst >> _.Id), gone)
            | _ -> None)

    let isBanded id = banded |> List.exists (fst >> List.contains id)

    foes
    |> List.filter (fun foe -> not (isBanded foe.Id))
    |> List.traverseOptionM ends
    |> Option.map (fun ended -> (banded |> List.collect snd) @ List.concat ended)
    |> Option.defaultValue []

/// Would this foe answer when a hero's won act tells it to give up (#398)? It still stands against the party and can act, and it has half its HP or fewer, or is the last left of several. Not a
/// mindless one, nor one that held before. `fight`: as the round began; `world`: now.
let mayGiveUp (fight: Combat) (world: World) (foe: CharacterId) =
    let current = world.Combat |> Option.defaultValue fight

    let lastOfSeveral =
        let gone = fight.Fled |> Option.defaultValue []
        (allOn fight FoeSide).Length + gone.Length > 1 && (standingOn world current FoeSide).Length = 1

    // A band answers as one: when half of it is out, or one of them is as badly hurt.
    let isBandShaken =
        bandsIn world fight
        |> List.exists (fun (_, members) -> List.contains foe members && isHalved world members)

    List.contains foe (actors world current FoeSide)
    && temperamentOf world foe <> Srd.Mindless
    && not (Edges.steeled current foe)
    && world.Characters.TryFind foe
       |> Option.exists (fun foe -> 2 * foe.Hp.Current <= foe.Hp.Max || lastOfSeveral || isBandShaken)

/// The morale of a band, once for all of them (docs/design/gangs.md): their leader fell in this round, or the fight's own, or
/// half of them are out by now, or one of them was told to give up and may. One saves, the leader if they can, and all go
/// the same way. Beasts that hunt leave with no save.
let private bandMorale
    streamOf
    (demanded: CharacterId list)
    (before: World)
    (fight: Combat)
    (after: World)
    chiefFell
    (band: Band, members: CharacterId list)
    =
    let current = after.Combat |> Option.defaultValue fight

    let left =
        members
        |> List.filter (stillFights after)
        |> List.choose (fun id -> combatantOf current id |> Option.map (fun one -> after.Characters[id], one.Zone))

    let leaderFell =
        List.contains band.Leader members
        && stillFights before band.Leader
        && not (stillFights after band.Leader)

    let halved = not (isHalved before members) && isHalved after members

    let told =
        left |> List.exists (fun (foe, _) -> List.contains foe.Id demanded && mayGiveUp fight after foe.Id)

    match left |> List.filter (fst >> Sheet.canAct) with
    | [] -> [], []
    | (first, _) :: _ ->
        let temperament = temperamentOf after first.Id
        let rng = streamOf first.Id

        if temperament = Srd.Pack && Aims.of' after first.Id = Some FoeAim.Feed && (halved || leaderFell) then
            [], breaksAsOne rng after left
        elif Tactics.checksMorale temperament halved (leaderFell || chiefFell) || told then
            let save = Checks.checkDc rng after first (SavingThrow Wisdom) Tactics.moraleDc Normal

            match save with
            | Checked(_, _, _, _, false) -> [ save ], breaksAsOne rng after left
            // They held when told to give up, and are not asked again.
            | _ when told ->
                [ save ],
                left
                |> List.map (fun (foe, _) ->
                    EdgeWon
                        { On = foe.Id
                          Kind = EdgeKind.Steeled
                          By = foe.Id
                          EndsAfterRound = System.Int32.MaxValue })
            | _ -> [ save ], []
        else
            [], []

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
                && (after.Characters.TryFind id |> Option.exists (fun character -> character.Life <> Alive)
                    || Spare.isKnockedOut after id))

        let bands = bandsIn after fight
        let isBanded id = bands |> List.exists (snd >> List.contains id)

        let ofBands =
            bands
            |> List.fold
                (fun (world: World, rolls, events) band ->
                    let saves, broke = bandMorale streamOf demanded before fight world leaderFell band
                    Evolve.fold world broke, rolls @ saves, events @ broke)
                (after, [], [])

        // The fallen leader is not standing, so it never checks.
        allOn fight FoeSide
        |> List.filter (fun combatant -> not (isBanded combatant.Id))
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
                    && not (World.isBound world foe)
                    && Sheet.canAct foe
                    && (Tactics.checksMorale temperament bloodied leaderFell
                        || List.contains foe.Id demanded && mayGiveUp fight after foe.Id)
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
            ofBands
        |> fun (_, rolls, events) -> rolls, events
    | _ -> [], []
