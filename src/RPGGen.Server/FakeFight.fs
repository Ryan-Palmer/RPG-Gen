/// The fake engine's canned fight (#102): three round pages against two wolves, for UI work and Playwright. A turn
/// whose words mention wolves starts it (round 1: the wolves appear, initiative, a foe closing in, a defaulted
/// member); while the fight runs, each turn plays the next round (round 2: a wolf slain, a member downed, a death
/// save; round 3: the last wolf slain and the fight won). Every number is fixed, and every state change comes from
/// Core (`Decide.newNpc`, `Harm.damage`, `Xp.awardFightXp`), so the pages fold like real ones.
module RPGGen.Server.FakeFight

open System
open RPGGen.Core

/// The words that start the canned fight.
let starts (input: string) = input.Contains("wolves", StringComparison.OrdinalIgnoreCase)

let private greyName = "Grey Wolf"
let private scarredName = "Scarred Wolf"

/// The id a wolf gets: its slug, or the next free one when an earlier fight's wolves are still in the story.
let private freshId (world: World) (slug: string) = CharacterId(Slug.unique (World.idTaken world) slug)

/// The foe in the order of battle with this name: the fight's own wolf, whatever id it was given.
let private foeNamed (world: World) (combat: Combat) (name: string) =
    combat.Order
    |> List.filter (fun combatant -> combatant.Side = FoeSide)
    |> List.map _.Id
    |> List.tryFind (fun id -> world.Characters.TryFind id |> Option.exists (fun foe -> foe.Name = name))

let private d20 (kept: int) (modifier: int) =
    { Faces = [ kept ]
      Kept = kept
      Modifier = modifier
      Total = kept + modifier
      Advantage = Normal }

let private wolf (world: World) (id: CharacterId) (name: string) (look: string) =
    Decide.newNpc
        world
        { Name = name
          Pronouns = Some Pronouns.It
          Concept = "a hungry wolf of the pack"
          Visual = look
          Description = $"A {look} wolf, lips drawn back from yellow teeth."
          StatBlock = Some "wolf"
          Attitude = Hostile
          Place = Place "here"
          Carrying = [] }
        world.PartyLocation
        id

/// The party members standing at the party's place, in party order: the one the player speaks for, and the rest.
let private standing (world: World) =
    world.Party
    |> List.choose world.Characters.TryFind
    |> List.filter (fun character -> character.Location = world.PartyLocation && character.Life = Alive)

/// A member's attack with their first equipped weapon (the unarmed strike if none).
let private attackWith (world: World) (attacker: Character) =
    let weapon =
        attacker.Equipped |> Seq.tryFind (fun id -> world.Items.TryFind id |> Option.exists _.Kind.IsWeapon)

    weapon, Sheet.attackWith world attacker weapon

/// One page's worth of state changes, applied in order: each step sees the world the earlier ones left.
type private Script =
    { World: World
      Events: Event list
      Rolls: RollResult list
      Actions: PlannedAction list }

let private apply (events: Event list) (script: Script) =
    { script with
        World = Evolve.fold script.World events
        Events = script.Events @ events }

let private roll (result: RollResult) (script: Script) =
    { script with
        Rolls = script.Rolls @ [ result ] }

let private act (actor: CharacterId) (intent: string) (kind: ActionKind) (script: Script) =
    { script with
        Actions =
            script.Actions
            @ [ { Actor = actor
                  Intent = intent
                  Kind = kind } ] }

/// `attacker` hits or misses `target` with a fixed die; a hit deals `amount` through `Harm.damage`.
let private strike (attacker: CharacterId) (target: CharacterId) (kept: int) (amount: int) (script: Script) =
    let world = script.World
    let attackerSheet = world.Characters[attacker]
    let targetSheet = world.Characters[target]
    let weapon, profile = attackWith world attackerSheet
    let die = d20 kept profile.ToHit
    let critical = kept = 20
    let hit = critical || die.Total >= targetSheet.ArmorClass
    let amount = if hit then max 1 amount else 0

    script
    |> act attacker $"{attackerSheet.Name} attacks {targetSheet.Name}" (Attack(target, weapon))
    |> roll (Attacked(attacker, target, profile.Name, die, targetSheet.ArmorClass, hit, critical, amount))
    |> apply (
        if hit then
            Harm.damage targetSheet amount profile.DamageType $"{attackerSheet.Name}'s {profile.Name}"
        else
            []
    )

let private page
    (number: int)
    (input: string)
    (round: int)
    (defaulted: CharacterId list)
    (script: Script)
    (summary: string)
    (narration: string)
    (shot: string)
    : Page =
    { Number = number
      Input = input
      Actions = script.Actions
      Rolls = script.Rolls
      Round = Some round
      Defaulted = Some defaulted
      Requested = []
      Rejected = []
      Repaired = false
      Asides = None
      Counter = None
      ChapterTitle = None
      Chronicle = None
      Plotted = None
      Arced = None
      Interpreted = None
      Cast = None
      Setting = None
      FirstOps = None
      FirstRejected = None
      Events = script.Events
      Beat = ""
      Summary = summary
      Narration = narration
      Shot =
        Some
            { Shot = shot
              Mood = "grey dusk, teeth and steel" }
      ImagePrompt = None
      Image = None
      Audio = None
      Timings = Map [ "fake", 1.0 ] }

/// Round 1: two wolves come out of the dusk; initiative; the leader strikes the grey wolf (close), which bites the next
/// member; the scarred wolf (far off) spends its turn closing to a move away; the next member, given no order, keeps on guard.
let private roundOne (world: World) (number: int) (input: string) =
    match standing world with
    | leader :: rest ->
        let guard = rest |> List.tryHead
        let bitten = guard |> Option.defaultValue leader
        let dex (character: Character) = Sheet.modifier character Dexterity

        let greyWolf = freshId world "grey-wolf"
        let scarredWolf = freshId world "scarred-wolf"

        let wolves =
            wolf world greyWolf greyName "grey" @ wolf world scarredWolf scarredName "scarred, one-eared"

        let withWolves = Evolve.fold world wolves
        let wolfDex = Sheet.modifier withWolves.Characters[greyWolf] Dexterity
        let leaderRoll = d20 15 (dex leader)
        let wolvesRoll = d20 12 wolfDex
        let guardRoll = guard |> Option.map (fun character -> character, d20 3 (dex character))

        let order =
            [ { Id = leader.Id
                Side = PartySide
                Initiative = leaderRoll.Total
                Zone = None }
              { Id = greyWolf
                Side = FoeSide
                Initiative = wolvesRoll.Total
                Zone = Some Close }
              { Id = scarredWolf
                Side = FoeSide
                Initiative = wolvesRoll.Total
                Zone = Some Far }
              match guardRoll with
              | Some(character, die) ->
                  { Id = character.Id
                    Side = PartySide
                    Initiative = die.Total
                    Zone = None }
              | None -> () ]
            |> Initiative.sortOrder withWolves

        let script =
            { World = world
              Events = []
              Rolls = []
              Actions = [] }
            |> apply wolves
            |> apply
                [ FightBegan
                      { Round = 1
                        Order = order
                        Timers = []
                        StartedOnPage = number
                        Fled = None
                        Edges = None } ]
            |> roll (Initiative([ leader.Id ], leaderRoll, leaderRoll.Total))
            |> roll (Initiative([ greyWolf; scarredWolf ], wolvesRoll, wolvesRoll.Total))
            |> fun script ->
                match guardRoll with
                | Some(character, die) -> script |> roll (Initiative([ character.Id ], die, die.Total))
                | None -> script

        // Turns in initiative order (fixed by the rolls above: the leader, the wolves, then the guard).
        let script =
            script
            |> strike leader.Id greyWolf 14 6
            |> strike greyWolf bitten.Id 13 (min 4 (bitten.Hp.Current - 1))
            |> act scarredWolf $"Scarred Wolf closes on {bitten.Name}" (Attack(bitten.Id, None))
            |> roll (Closed(scarredWolf, bitten.Id, Near))
            |> apply [ ZoneChanged(scarredWolf, Near) ]
            |> fun script ->
                match guard with
                | Some character ->
                    script
                    |> act character.Id $"{character.Name} keeps on guard" (Dodge "no order given")
                    |> roll (Unrolled character.Id)
                | None -> script
            |> apply [ RoundBegan 2 ]

        Ok(
            page
                number
                input
                1
                (guard |> Option.map _.Id |> Option.toList)
                script
                "Two wolves come out of the dusk and the fight begins."
                $"Two wolves slid out of the dusk, a grey one in front and a scarred one circling wide. {leader.Name} was quickest: steel flashed and the grey wolf yelped, but it lunged past and its teeth found {bitten.Name}. The scarred wolf loped nearer, and the pack's breath steamed in the cold."
                $"{leader.Name} strikes at a grey wolf while a scarred wolf circles in"
        )
    | [] -> Error "nobody in the party can fight"

/// Round 2: the leader slays the grey wolf (whose turn is lost); the scarred wolf drops the bitten member, who makes
/// a death save on their turn. Words that do not name the leader give them no order: they repeat last round's attack.
let private roundTwo (world: World) (combat: Combat) (number: int) (input: string) =
    let inOrder side = combat.Order |> List.filter (fun combatant -> combatant.Side = side) |> List.map _.Id

    match
        inOrder PartySide |> List.choose world.Characters.TryFind,
        foeNamed world combat greyName,
        foeNamed world combat scarredName
    with
    | leader :: rest, Some greyWolf, Some scarredWolf ->
        let bitten = rest |> List.tryHead |> Option.defaultValue leader
        let grey = world.Characters[greyWolf]

        let script =
            { World = world
              Events = []
              Rolls = []
              Actions = [] }
            |> strike leader.Id greyWolf 16 (grey.Hp.Current + 2)
            |> roll (Skipped(greyWolf, "dead"))
            |> fun script ->
                // With nobody else to bite, the wolf only grazes the leader, who must stand for round 3.
                // It closes the last of the distance as it strikes (Near to Close, as Combat does).
                let amount = if bitten.Id = leader.Id then 1 else script.World.Characters[bitten.Id].Hp.Current
                script |> apply [ ZoneChanged(scarredWolf, Close) ] |> strike scarredWolf bitten.Id 17 amount
            |> fun script ->
                // The bitten member's turn comes after the wolves': a death save by Core's rules (#26), a 13.
                if bitten.Id <> leader.Id && script.World.Characters[bitten.Id].Life = Down then
                    let save, events = Harm.deathSave (Rng.fixedRolls [ 13 ]) script.World.Characters[bitten.Id]
                    script |> roll save |> apply events
                else
                    script
            |> apply [ RoundBegan 3 ]

        Ok(
            page
                number
                input
                2
                (if input.Contains(leader.Name, StringComparison.OrdinalIgnoreCase) then [] else [ leader.Id ])
                script
                $"The grey wolf falls; {bitten.Name} goes down under the scarred wolf."
                $"{leader.Name} drove the blade home and the grey wolf lay still. The scarred wolf did not stop: it hit {bitten.Name} at the knees and bore them down into the frost. {bitten.Name} lay there, breath ragged, holding on."
                $"{bitten.Name} down in the frost, a scarred wolf over them, {leader.Name} turning"
        )
    | _ -> Error "nobody in the party can fight the wolves"

/// Round 3: the leader slays the scarred wolf with a critical hit and the fight is won; fight XP by Core.
let private roundThree (world: World) (combat: Combat) (number: int) (input: string) =
    match
        combat.Order
        |> List.filter (fun combatant -> combatant.Side = PartySide)
        |> List.choose (fun combatant -> world.Characters.TryFind combatant.Id),
        foeNamed world combat greyName,
        foeNamed world combat scarredName
    with
    | leader :: _, Some greyWolf, Some scarredWolf ->
        let scarred = world.Characters[scarredWolf]

        let script =
            { World = world
              Events = []
              Rolls = []
              Actions = [] }
            |> strike leader.Id scarredWolf 20 (scarred.Hp.Current + 3)
            |> fun script ->
                script
                |> apply [ FightEnded FightEnd.Won ]
                |> apply (Xp.awardFightXp script.World [ greyWolf; scarredWolf ])

        Ok(
            page
                number
                input
                3
                []
                script
                "The scarred wolf falls and the fight is won."
                $"{leader.Name} met the scarred wolf's leap with the point of the blade. It fell without a sound, and the dusk was quiet again."
                $"{leader.Name} standing over two still wolves in the frost"
        )
    | _ -> Error "nobody in the party can fight the wolves"

/// The words that bring the canned avalanche down (#126).
let buries (input: string) = input.Contains("avalanche", StringComparison.OrdinalIgnoreCase)

/// The canned end of the tale (#126): an avalanche kills every party member still alive, outright (damage of twice
/// their HP through `Harm.damage`, so Core's rules do the killing). Not a fight page: no round, no dice.
let private avalanche (world: World) (number: int) (input: string) : Result<Page, string> =
    let living =
        world.Party
        |> List.choose world.Characters.TryFind
        |> List.filter (fun character -> character.Life <> Dead)

    if living.IsEmpty then
        Error "the party is already dead"
    else
        let script =
            living
            |> List.fold
                (fun script character ->
                    script
                    |> apply (
                        Harm.damage character (character.Hp.Current + character.Hp.Max) Bludgeoning "an avalanche"
                    ))
                { World = world
                  Events = []
                  Rolls = []
                  Actions = [] }

        let names = living |> List.map _.Name |> String.concat " and "

        let buried =
            page
                number
                input
                0
                []
                script
                "An avalanche buries the whole party."
                $"The mountain let go. A white wall came down the pass with a sound like the sky tearing, and {names} had no time even to turn. Then there was only the quiet, and the snow settling over the place where they had been."
                "snow burying the pass where the party stood"

        Ok
            { buried with
                Round = None
                Defaulted = None }

/// The canned fight's next page after `world` (the story so far), if this turn belongs to it: the next round while
/// a fight runs, or round 1 when the words mention wolves; or, outside a fight, the avalanche that ends the tale when
/// the words mention one. None: not a canned turn.
let next (world: World) (number: int) (input: string) : Result<Page, string> option =
    match world.Combat with
    | Some combat when combat.Round = 2 -> Some(roundTwo world combat number input)
    | Some combat when combat.Round >= 3 -> Some(roundThree world combat number input)
    | Some _ -> Some(Error "the canned fight only knows rounds 1 to 3")
    | None when starts input -> Some(roundOne world number input)
    | None when buries input -> Some(avalanche world number input)
    | None -> None
