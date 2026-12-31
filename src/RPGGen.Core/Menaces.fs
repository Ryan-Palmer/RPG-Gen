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

/// Whether a stat block is fair to this party beyond its XP: a skeleton is left out against casters alone, who fell
/// to one in 29% of fights (spikes/dangers-286/onefoe.fsx).
let suits (world: World) (statBlock: string option) = not (onlyCasters world && statBlock = Some "skeleton")

/// What a foe weighs against a party. XP alone is not enough: weapons do little to a specter or an animated armour, and a
/// hero who is held, charmed or poisoned does not strike back. These beat parties that a ghoul of the same XP does not
/// (docs/design/real-dangers.md sections 5 and 12).
let weight (statBlock: string option) =
    let block = statBlock |> Option.bind Srd.tryStatBlock |> Option.defaultValue Srd.commoner

    match block.Key with
    | "specter"
    | "animated-armor"
    | "giant-spider"
    | "giant-octopus"
    | "dryad" -> 2 * block.Xp
    | "giant-venomous-snake" -> 3 * block.Xp
    // Two attacks at Hard (#346): there they won 49 to 90% of their fights with most pairs of heroes of level 2.
    | "brown-bear"
    | "ghoul"
    | "goblin-boss"
    | "shadow" -> 3 * block.Xp / 2
    | _ -> block.Xp

/// The most that the plan's danger may weigh, with the other foes beside it: the party's Low budget. Casters alone lose to a
/// foe of 100 XP by weapons in nineteen fights of twenty, so half of it for them.
let limit (world: World) =
    let low = Encounter.budget Low world
    if onlyCasters world then low / 2 else low

/// The block of one of these that this party can bear: the first that is not too heavy. None: it has none of its own, or
/// none is light enough.
let blockFor (world: World) (menace: Menace) : string option =
    let limit = limit world

    menace.Blocks |> List.tryFind (fun key -> weight (Some key) <= limit && suits world (Some key))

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
/// before the party gained a level. Nobody who is hurt or dealt with: they have been fought, and a prisoner would be armed anew.
let unfitted (world: World) : (Character * string) list =
    if world.Combat.IsSome then
        []
    else
        [ for entry, menace in entries world do
              match bound world entry, blockFor world menace with
              | Some person, Some key when
                  person.StatBlock <> Some key && person.Hp.Current = person.Hp.Max && not (isDealtWith world person)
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
    match Encounter.foesAt world person.Location with
    | [] -> true
    | foes -> person :: foes |> List.sumBy (_.StatBlock >> weight) <= limit world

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
                    && person.Attitude = Indifferent
                    && person.StatBlock <> Some Srd.commoner.Key
                    && not (isDealtWith now person || isAwaited now person)
                    && isOver arc entry
                    && hasRoom now person
                    ->
                    let turned = [ MenaceRisen(entry.Key, page); AttitudeChanged(person.Id, Hostile) ]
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
