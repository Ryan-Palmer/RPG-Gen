/// The danger that a story's plan means is somebody who can be fought (docs/design/real-dangers.md): the owner of an act's
/// front and the plan's creatures get a stat block of their own kind, as strong as the party can bear, and one who would
/// attack turns on the heroes once the events that need them have been told. Then `Dangers` warns, waits for the answer and
/// strikes, as for any foe. The plot step asks what they are (`MenaceStep`); code does the rest. Pure.
module RPGGen.Core.Menaces

/// The classes with a caster's armour and hit points.
let private casterClasses = set [ "bard"; "cleric"; "druid"; "sorcerer"; "warlock"; "wizard" ]

/// Has every living hero a caster's armour and hit points?
let onlyCasters (world: World) =
    World.heroes world
    |> List.filter (fun hero -> hero.Life <> Dead)
    |> List.forall (fun hero -> hero.Class |> Option.exists casterClasses.Contains)

/// What a foe weighs against a party: its XP, and more for the few that beat pairs of heroes oftener than foes of their XP do.
/// A party should lose at most one fight in five at Normal, one in ten on Gentle and one in three at Hard (coordinator, 31 Dec;
/// measured with weapons and spells: docs/design/real-dangers.md section 18).
let weight (statBlock: string option) =
    let block = statBlock |> Option.bind Srd.tryStatBlock |> Option.defaultValue Srd.commoner

    match block.Key with
    | "giant-venomous-snake" -> 3 * block.Xp
    | "animated-armor"
    | "ghoul"
    | "giant-octopus"
    | "giant-spider"
    | "shadow" -> 3 * block.Xp / 2
    | _ -> block.Xp

/// What this foe weighs: a grown creature as many times its block.
let weightOf (foe: Character) = Encounter.size foe * weight foe.StatBlock

/// What several foes weigh together: more than their sum, for each has a turn. Four bandits beat pairs of level 1 in 57 fights of
/// 100, where one tough of the same XP does in 5 (docs/design/real-dangers.md section 18).
let weighed (foes: Character list) =
    let sum = foes |> List.sumBy weightOf

    match foes with
    | []
    | [ _ ] -> sum
    | [ _; _ ] -> 3 * sum / 2
    | _ -> 2 * sum

/// The most that the plan's danger may weigh, with the other foes beside it: the party's Low budget. Half of it for a hero
/// alone, whom nobody can raise or stand in for.
let limit (world: World) =
    let low = Encounter.budget Low world
    let living = World.heroes world |> List.filter (fun hero -> hero.Life <> Dead)
    if living.Length = 1 then low / 2 else low

/// The block of one of these that this party can bear: the first that is not too heavy. None: it has none of its own, or
/// none is light enough.
let blockFor (world: World) (menace: Menace) : string option =
    let limit = limit world

    menace.Blocks |> List.tryFind (fun key -> weight (Some key) <= limit)

/// People stay as strong as people are; a creature of the plan may be a great one.
let private people =
    set
        [ "bandit-captain"
          "tough"
          "scout"
          "bandit"
          "cultist-fanatic"
          "priest-acolyte"
          "cultist"
          "merfolk-skirmisher" ]

/// The most times its hit points that a grown creature has: a longer fight than that is only long.
let private mostHits = 6

/// How many times its hit points and its damage dice a creature of the plan has, so that a small one is as strong as the party can
/// bear: a crab "of impossible scale" had 13 hit points. Both grow, for hit points alone beat a party by wearing it out. The crab,
/// the rat and the skeleton grow less: grown in full they beat too many pairs. Measured: docs/design/real-dangers.md section 24.
let growth (world: World) (key: string) : int * int =
    let room = limit world / max 1 (weight (Some key))

    let room =
        match key with
        | "giant-crab"
        | "giant-rat"
        | "skeleton" -> 3 * room / 4
        | _ -> room

    if people.Contains key || room < 2 then 1, 1
    elif room < 4 then room, 1
    else min mostHits (room / 2), 2

/// This sheet, just made from its block, grown for the party.
let grown (world: World) (sheet: Character) : Character =
    let hits, blows = sheet.StatBlock |> Option.map (growth world) |> Option.defaultValue (1, 1)
    let hp = hits * sheet.Hp.Max

    { sheet with
        Hp = { sheet.Hp with Current = hp; Max = hp }
        Attacks =
            sheet.Attacks
            |> List.map (fun line ->
                { line with
                    Damage =
                        { line.Damage with
                            Count = blows * line.Damage.Count } }) }

let private entries (world: World) =
    [ match world.Arc with
      | Some arc ->
          for entry in arc.Cast do
              match world.Menaces.TryFind entry.Key with
              | Some menace -> entry, menace
              | None -> ()
      | None -> () ]

/// The block for a new character of this name, when the plan means a danger by it.
let named (world: World) (name: string) : string option =
    entries world
    |> List.tryFind (fun (entry, _) -> StoryArc.canAct entry.Kind && Names.nameKey entry.Name = Names.nameKey name)
    |> Option.bind (snd >> blockFor world)

/// Whom to ask about: the owner of the front of the act in play, once its events are written, and the creatures of the plan.
/// Not in a campaign file's story, whose own words say who fights (#515).
let unjudged (world: World) : CastEntry list =
    match world.Arc with
    | Some arc when arc.Closed.IsNone && not (StoryArc.fromFile arc) ->
        match StoryArc.current arc with
        | Some act when act.Detailed ->
            arc.Cast
            |> List.filter (fun entry ->
                StoryArc.canAct entry.Kind
                && (act.Front.Owner = Some entry.Key || entry.Kind = CastCreature)
                && not (world.Menaces.ContainsKey entry.Key)
                && not (StoryArc.gone world entry))
        | _ -> []
    | _ -> []

let private bound (world: World) (entry: CastEntry) : Character option =
    match StoryArc.entityOf entry with
    | Some(Character id) ->
        world.Characters.TryFind id
        |> Option.filter (fun person -> person.Kind = NonPlayer && person.Life = Alive && person.Joined.IsNone)
    | _ -> None

/// Beaten, driven off, won over or tied up by the party, or settled by a deed at an act's great moment, whatever the plan still says
/// of them: they are no danger again by code.
let private isDealtWith (world: World) (person: Character) =
    (StoryArc.dealtWith world).Contains person.Id
    || (person.Attitude <> Hostile && world.PaidFoes.Contains person.Id)
    || World.isBound world person
    || World.isCaptive person

/// Those whose block is not the one that this party should meet, and the right one: made before anybody asked what they are, or
/// before the party gained a level, for which a creature grows. Nobody who is hurt or dealt with: they have been fought, and a prisoner would be armed anew.
let unfitted (world: World) : (Character * string) list =
    if world.Combat.IsSome then
        []
    else
        [ for entry, menace in entries world do
              match bound world entry, blockFor world menace with
              | Some person, Some key when
                  (person.StatBlock <> Some key || Encounter.size person <> (growth world key ||> (*)))
                  && person.Hp.Current = person.Hp.Max
                  && not (isDealtWith world person)
                  ->
                  person, key
              | _ -> () ]

/// Every event that needs them is over, and one of them was told.
let private isOver (arc: Arc) (entry: CastEntry) =
    let events = arc.Beats |> List.filter (fun beat -> List.contains entry.Key beat.Needs)

    events |> List.exists _.Reached.IsSome
    && events |> List.forall (fun beat -> beat.Reached.IsSome || beat.Lost.IsSome)

/// Those who would attack and were part of the event that `page` told, their last, but whom nobody has made: the page brought
/// them in by its words alone, or by others of theirs. They are made where the party is. Not where a foe stands already:
/// that one is the danger; nor in a safe place, where nobody comes to attack (#575).
let unmade (world: World) (page: int) : CastEntry list =
    match world.Arc with
    | Some arc when
        world.Combat.IsNone
        && not (StoryArc.isSafe world)
        && (Encounter.foesAt world world.PartyLocation).IsEmpty
        ->
        entries world
        |> List.filter (fun (entry, menace) ->
            menace.Attacks
            && entry.Bound.IsNone
            && (StoryArc.namesake world entry).IsNone
            && isOver arc entry
            && arc.Beats
               |> List.exists (fun beat -> beat.Reached = Some page && List.contains entry.Key beat.Needs))
        |> List.map fst
    | _ -> []

/// The party has a job from them, or brings one back to them: turned, they would take its end from it.
let private isAwaited (world: World) (person: Character) =
    let theirs = ContactPerson person.Id

    let isOpen quest = world.Quests.TryFind quest |> Option.exists _.Status.IsActive

    world.Hooks
    |> List.exists (fun hook -> hook.Holder = theirs && hook.Taken |> Option.exists (fst >> isOpen))
    || world.Sides |> List.exists (fun side -> side.HandIn = Some theirs && not side.Stage.IsSideEnded)

/// Whether they and the foes who stand with them are a fair fight, or they stand alone: two dangers of one event are not.
let private hasRoom (world: World) (person: Character) =
    match Encounter.foesAt world person.Location |> List.filter (fun foe -> foe.Id <> person.Id) with
    | [] -> true
    | foes -> weighed (person :: foes) <= limit world

/// Those who turn on the heroes after `page`: they would attack, they have a block to fight with, and every event that needs
/// them is over, one of them told. Before that they would keep the event from being told: nobody Hostile comes in with one,
/// and none is told on top of a danger. Once each: one who gave way does not turn again. Not while the party works for them, nor beside
/// other foes when all of them would be too many: one after the other.
let rising (world: World) (page: int) : Event list =
    match world.Arc with
    | Some arc when world.Combat.IsNone ->
        entries world
        |> List.mapFold
            (fun (now: World) (entry, menace) ->
                match bound now entry with
                | Some person when
                    menace.Attacks
                    && menace.Risen.IsNone
                    && person.Attitude <> Friendly
                    && person.StatBlock <> Some Srd.commoner.Key
                    && not (isDealtWith now person || isAwaited now person)
                    && isOver arc entry
                    && hasRoom now person
                    ->
                    let turned =
                        [ MenaceRisen(entry.Key, page)
                          // A page may have made them an enemy already.
                          if person.Attitude <> Hostile then
                              AttitudeChanged(person.Id, Hostile) ]

                    turned, Evolve.fold now turned
                | _ -> [], now)
            world
        |> fst
        |> List.concat
    | _ -> []

/// Words, which may win somebody over.
let isTalk (check: CheckKind) =
    match check with
    | SkillCheck(Persuasion | Deception | Intimidation | Performance)
    | AbilityCheck Charisma -> true
    | _ -> false

/// `rising` after this page, but those whom the party won over by words on it stay as they are: they have had their chance.
let turning (world: World) (page: Page) : Event list =
    let isWonOver (person: CharacterId) =
        page.Actions
        |> List.exists (fun action ->
            List.contains action.Actor world.Party
            && (match action.Kind with
                | Contest(mine, opponent, _) when opponent = person && isTalk mine ->
                    page.Rolls
                    |> List.exists (function
                        | Contested(actor, _, other, _, true) -> actor = action.Actor && other = person
                        | _ -> false)
                | Check(_, check, _, _, Some against) when against = ObstacleId(Id.character person) && isTalk check ->
                    page.Rolls
                    |> List.exists (function
                        | Checked(actor, rolled, _, _, true) -> actor = action.Actor && rolled = check
                        | _ -> false)
                | _ -> false))

    rising world page.Number
    |> List.filter (function
        | AttitudeChanged(person, Hostile) -> not (isWonOver person)
        | _ -> true)

/// The danger of the act in play that attacks, for its own people or beasts on a road (`Road`): the plan's words for it and what
/// it is in a fight. None when it is gone, or has made its peace with the heroes.
let abroad (world: World) : (CastEntry * Menace) option =
    world.Arc
    |> Option.bind StoryArc.current
    |> Option.bind _.Front.Owner
    |> Option.bind (fun owner -> entries world |> List.tryFind (fun (entry, _) -> entry.Key = owner))
    |> Option.filter (fun (entry, menace) ->
        let atPeace (person: Character) =
            person.Attitude = Friendly
            || (person.Attitude = Indifferent && menace.Risen.IsSome)
            || isDealtWith world person

        let isCompanion =
            match StoryArc.entityOf entry with
            | Some(Character id) -> world.Characters.TryFind id |> Option.exists _.Joined.IsSome
            | _ -> false

        menace.Attacks
        && not (StoryArc.gone world entry || isCompanion)
        && not (bound world entry |> Option.exists atPeace))

/// Whether this is a danger of the plan that has turned on the heroes: a foe like any other from then on, until a deed settles it.
let hasRisen (world: World) (id: CharacterId) =
    not ((StoryArc.dealtWith world).Contains id)
    && entries world
       |> List.exists (fun (entry, menace) -> menace.Risen.IsSome && StoryArc.entityOf entry = Some(Character id))
