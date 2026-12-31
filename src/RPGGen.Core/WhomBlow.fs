/// Whom a blow is at when the log finds nobody (docs/design/real-monsters.md, section 6): a foe whom the log has near by and
/// the page shows with the heroes, or a creature that the page tells of and nobody ever made. Read after every rule that picks
/// a target from those here (`RightTarget`, `AttackChoice`, `Combat.atCalmed`, `Combat.drawnIn`), and never in a fight.
module RPGGen.Core.WhomBlow

open System
open System.Text.RegularExpressions
open RPGGen.Core.Rules

/// What the question offers. Only somebody new changes anything.
type Whom =
    /// A foe whom the log has near by.
    | Known of CharacterId
    | NewPerson
    | NewCreature
    /// Somebody who is here and no enemy.
    | Bystander of CharacterId
    | AHero
    /// An enemy who is not with the heroes: heard, far off, behind a door, gone.
    | EnemyElsewhere
    /// A thing, a noise, the air, a body, a harmless animal.
    | NoEnemy

/// The share an answer must hold in every order to count. Fixed before any run.
let threshold = 0.8

/// The most foes near by that are offered.
let mostKnown = 4

let private isParty (world: World) id = List.contains id world.Party

/// The targets of a hero's blow or harmful spell; None: the act is neither, or aims at a thing or a place.
let private targetsOf (action: PlannedAction) =
    match action.Kind with
    | Attack(target, _) -> Some [ target ]
    | Cast(spell, targets) when not targets.IsEmpty && RightTarget.harms spell -> Some targets
    | _ -> None

/// The log has nobody there for this act: they are elsewhere or dead, or no enemy whom the words name. A blow at somebody
/// absent whom the words do name, and who is no enemy, is not asked about: it was at them.
let private isMissed (world: World) (actor: Character) (intent: string) (target: CharacterId) =
    match world.Characters.TryFind target with
    | None -> true
    // A body that lies here and is named: the blow is at it.
    | Some other when other.Location = actor.Location && other.Life = Dead ->
        not (Cues.namesSomeone other.Name (Id.character other.Id) intent)
    | Some other when other.Location <> actor.Location ->
        other.Attitude = Hostile || not (Cues.namesSomeone other.Name (Id.character other.Id) intent)
    | Some other ->
        other.Kind = NonPlayer
        // A prisoner is an enemy, and no enemy who fights.
        && (other.Attitude <> Hostile || World.isCaptive other)
        && not (Cues.namesSomeone other.Name (Id.character other.Id) intent)

/// A living enemy is with the heroes, seen or not: the page may show that one, so nobody else is looked for.
let private hasEnemyHere (world: World) =
    World.present world
    |> List.exists (fun person ->
        person.Kind = NonPlayer
        && person.Attitude = Hostile
        && person.Life = Alive
        && not (isParty world person.Id || World.isCaptive person))

/// The heroes' blows and harmful spells that find nobody, by their place among the acts, each as it was before a rule refused
/// it. `answer`: the Interpreter's own acts, which still hold the weapon or the spell; a refusal keeps the act's words.
let missed (world: World) (answer: PlannedAction list) (actions: PlannedAction list) : (int * PlannedAction) list =
    if world.Combat.IsSome || hasEnemyHere world then
        []
    else
        actions
        |> List.indexed
        |> List.choose (fun (index, action) ->
            match world.Characters.TryFind action.Actor with
            | Some actor when isParty world actor.Id ->
                match action.Kind, targetsOf action with
                | _, Some targets when targets |> List.forall (isMissed world actor action.Intent) -> Some action
                | Impossible reason, _ when AttackChoice.isNobodyReason reason || Targets.isNobodyHere reason ->
                    answer
                    |> List.tryFind (fun first ->
                        first.Actor = action.Actor && first.Intent = action.Intent && (targetsOf first).IsSome)
                | _ -> None
                |> Option.map (fun blow -> index, blow)
            | _ -> None)

/// The page that the heroes have just read.
let private lastPage (pages: Page list) = pages |> List.tryLast |> Option.map _.Narration |> Option.defaultValue ""

/// The foes whom the blow may be at though they stand somewhere else: in the next place, or named by the page. Enemies, and
/// those whom only the encounter budget made Indifferent (#529). `world`: as the players see it (`PlayersView.world`).
let known (pages: Page list) (world: World) : Character list =
    let calmed = Encounter.calmed pages

    let nextDoor =
        world.Locations.TryFind world.PartyLocation
        |> Option.map (_.Exits >> List.map _.To)
        |> Option.defaultValue []

    let page = lastPage pages

    world.Characters.Values
    |> Seq.filter (fun foe ->
        foe.Kind = NonPlayer
        && foe.Life = Alive
        && foe.Location <> world.PartyLocation
        && (foe.Attitude = Hostile || calmed.Contains foe.Id)
        && not (isParty world foe.Id || foe.Tags.Contains "hidden" || World.isCaptive foe)
        && (List.contains foe.Location nextDoor || Cues.namesSomeone foe.Name (Id.character foe.Id) page))
    |> Seq.sortBy (fun foe -> not (List.contains foe.Location nextDoor), Id.character foe.Id)
    |> Seq.truncate mostKnown
    |> List.ofSeq

/// The most people who are here and are offered, each as an answer of their own.
let mostBystanders = 8

/// Those who are with the heroes and are no enemies. `world`: as the players see it.
let bystanders (world: World) : Character list =
    World.present world
    |> List.filter (fun person -> person.Life <> Dead && not (isParty world person.Id || person.Tags.Contains "hidden"))
    |> List.truncate mostBystanders

/// Somebody whom the players have not met may be the one the page shows, here or as an enemy in the next place: the question
/// cannot name them, and a new creature could be them a second time. `seen`: the world as the players see it.
let hidesSomebody (world: World) (seen: World) : bool =
    let nextDoor =
        world.Locations.TryFind world.PartyLocation
        |> Option.map (_.Exits >> List.map _.To)
        |> Option.defaultValue []

    seen.Characters.Values
    |> Seq.exists (fun person ->
        person.Tags.Contains "hidden"
        && person.Life = Alive
        && not (isParty world person.Id)
        && (person.Location = world.PartyLocation
            || person.Attitude = Hostile && List.contains person.Location nextDoor))

/// The question's answers.
let options (known: Character list) (bystanders: Character list) =
    (known |> List.map (_.Id >> Known))
    @ [ NewPerson; NewCreature ]
    @ (bystanders |> List.map (_.Id >> Bystander))
    @ [ AHero; EnemyElsewhere; NoEnemy ]

/// The share of each answer in one order; None when its odds could not be read.
let private sharesOf (listed: Whom list, odds: Map<string, float> option) =
    let letters = Creatures.letters listed.Length

    Odds.sharesInEveryOrder letters [ odds ]
    |> Option.bind List.tryHead
    |> Option.map (fun share ->
        fun whom ->
            listed
            |> List.tryFindIndex ((=) whom)
            |> Option.map (fun index -> share letters[index])
            |> Option.defaultValue 0.0)

/// An answer came, and it could not be read.
let isUnread (orders: (Whom list * Map<string, float> option) list) = orders |> List.exists (sharesOf >> Option.isNone)

/// What the odds say, each order with the answers as it listed them: a foe near by, or somebody new (a person and a creature
/// together), that holds `threshold` in every order. None: in doubt the blow stays refused.
let verdict (orders: (Whom list * Map<string, float> option) list) : Whom option =
    let shares = orders |> List.map sharesOf

    if orders.IsEmpty || shares |> List.exists _.IsNone then
        None
    else
        let shares = shares |> List.choose id
        let holds share = shares |> List.forall (fun order -> share order >= threshold)
        let known = orders |> List.collect fst |> List.distinct |> List.filter _.IsKnown

        match known |> List.tryFind (fun whom -> holds (fun order -> order whom)) with
        | Some whom -> Some whom
        | None when holds (fun order -> order NewPerson + order NewCreature) ->
            Some(
                if shares |> List.sumBy (fun order -> order NewPerson - order NewCreature) > 0.0 then
                    NewPerson
                else
                    NewCreature
            )
        | None -> None

let private wordsOf (text: string) = Regex.Matches(text.ToLowerInvariant(), @"\p{L}+") |> Seq.map _.Value |> List.ofSeq

/// The little words of a name: they tell nothing of whom it names.
let private littleWords =
    Set.ofList [ "a"; "an"; "the"; "of"; "in"; "on"; "with"; "and"; "its"; "his"; "her"; "their"; "from" ]

let private article = Regex(@"^\s*(the|an?|some)\s+", RegexOptions.IgnoreCase)

/// A new creature's name as the log keeps it, from words copied out of the page: None when no telling word of it is in the page
/// or the player's words, or when somebody of the story could be meant by it.
let nameFrom (world: World) (page: string) (input: string) (copied: string) : string option =
    let bare = article.Replace(copied, "").Trim().TrimEnd('.', ',')
    let words = wordsOf bare
    let told = wordsOf (page + " " + input) |> Set.ofList

    let isTaken =
        world.Characters.Values
        |> Seq.exists (fun other ->
            Names.nameKey other.Name = Names.nameKey bare
            || (other.Life <> Dead && Cues.namesSomeone other.Name (Id.character other.Id) bare))

    if
        words.IsEmpty
        || words.Length > 6
        || isTaken
        || not (words |> List.exists (fun word -> told.Contains word && not (littleWords.Contains word)))
    then
        None
    else
        bare.Split(' ', StringSplitOptions.RemoveEmptyEntries)
        |> Array.map (fun word ->
            if littleWords.Contains word then
                word
            else
                word.Substring(0, 1).ToUpperInvariant() + word.Substring 1)
        |> String.concat " "
        |> Some

/// The page's own sentences about it: the two that hold the most telling words of its name, as the page orders them, and of
/// equals first one with the name's last word; else the name.
let lookFrom (page: string) (name: string) : string =
    let telling = wordsOf name |> List.filter (littleWords.Contains >> not)

    let weight sentence =
        let words = wordsOf sentence |> Set.ofList
        telling |> List.filter words.Contains |> List.length, telling |> List.tryLast |> Option.exists words.Contains

    match
        Regex.Split(page.Trim(), @"(?<=[.!?])\s+")
        |> List.ofArray
        |> List.indexed
        |> List.filter (snd >> weight >> fst >> (<) 0)
        |> List.sortByDescending (snd >> weight)
        |> List.truncate 2
        |> List.sortBy fst
    with
    | [] -> name
    | sentences -> sentences |> List.map snd |> String.concat " "

/// The new creature as an op, so that it is made as the storyteller's own are. A person is a bandit and anything else a wolf
/// until the creature question finds a better stat block.
let made (whom: Whom) (name: string) (look: string) (pronouns: Pronouns) : NewCharacter =
    { Name = name
      Pronouns = Some pronouns
      Concept = name.ToLowerInvariant()
      Visual = look
      Description = look
      StatBlock = Some(if whom.IsNewPerson then "bandit" else "wolf")
      Attitude = Hostile
      Place = Place "here"
      Carrying = [] }

/// These events, and the acts with every missed blow at this foe; None when no blow would then pass the guards of the rules:
/// nobody comes for nothing.
let private struckAt storySeed page (world: World) missed (actions: PlannedAction list) (foe: Character) events =
    let blows = Map.ofList missed

    let struck =
        actions
        |> List.mapi (fun index action ->
            match blows.TryFind index with
            | None -> action
            | Some(blow: PlannedAction) ->
                { blow with
                    Intent = RightTarget.withName blow foe
                    Kind =
                        match blow.Kind with
                        | Attack(_, weapon) -> Attack(foe.Id, weapon)
                        | Cast(spell, _) -> Cast(spell, [ foe.Id ])
                        | other -> other })

    if
        Combat.partyAttacks storySeed page (Evolve.fold world events) struck
        |> List.exists (fun (id, _) -> id = foe.Id)
    then
        Some(events, struck)
    else
        None

/// The heroes' harmful spells that found nobody in another way than `missed` knows, each as a cast: code refused it because
/// nobody was here yet; or the model, with no enemy to pick, put it on the caster, or on a companion whom the act does not name.
let private astray (world: World) (actions: PlannedAction list) =
    let isNoTarget (action: PlannedAction) id =
        id = action.Actor
        || isParty world id
           && not (Cues.namesSomeone world.Characters[id].Name (Id.character id) action.Intent)

    if world.Combat.IsSome || hasEnemyHere world then
        []
    else
        [ for index, action in List.indexed actions do
              if isParty world action.Actor then
                  match action.Kind with
                  | Impossible reason ->
                      match CastChoice.awaiting reason with
                      | Some spell when Spells.harms spell ->
                          index,
                          { action with
                              Kind = Cast(SpellId spell.Key, []) }
                      | _ -> ()
                  | Cast(spell, targets) when
                      not targets.IsEmpty && RightTarget.harms spell && targets |> List.forall (isNoTarget action)
                      ->
                      index, action
                  | _ -> () ]

/// The other heroes' spells at the foe whom a blow has brought: with nobody to pick, the model put them on their own caster.
/// `world`: with the foe in it.
let private besides (world: World) missed astray (foe: Character) =
    let taken = missed |> List.map fst

    astray
    |> List.filter (fun (index, act: PlannedAction) ->
        let spell =
            match act.Kind with
            | Cast(SpellId key, _) -> Spells.tryFind key
            | _ -> None

        match spell, world.Characters.TryFind act.Actor with
        | Some spell, Some caster ->
            not (List.contains index taken) && SpellAim.isMeantFor world caster spell act.Intent foe
        | _ -> false)

/// The new creature is made by the rules for the storyteller's own, the encounter budget too, and the missed blows are at it,
/// with the spells that other heroes cast at it.
let bringNew storySeed page (tier: XpAward) (pages: Page list) (world: World) missed actions (op: Op) =
    let context =
        { Decide.unchecked (Rng.forKey storySeed page "whomblow") with
            Budget = Decide.budgetFor tier pages }

    let _, events, rejected = Decide.applyOps context world [ op ]

    if not rejected.IsEmpty then
        None
    else
        events
        |> List.tryPick (function
            | CharacterCreated foe -> Some foe
            | _ -> None)
        |> Option.bind (fun foe ->
            let blows = missed @ besides (Evolve.fold world events) missed (astray world actions) foe
            struckAt storySeed page world blows actions foe events)

/// A foe whom the page's own answer made, whom a refused blow or spell was for (section 7).
type Late =
    {
        Foe: Character
        /// What makes them, with what they carry: first on the page that is played again.
        Events: Event list
        /// The page's acts, each refused one that names the foe at them now.
        Struck: PlannedAction list
        /// The places of those acts.
        At: Set<int>
    }

/// The answer's events that make this person, with what they hold.
let private making (foe: CharacterId) (events: Event list) =
    events
    |> List.filter (function
        | CharacterCreated made -> made.Id = foe
        | ItemCreated item -> item.Holder = HeldBy foe
        | Equipped(who, _)
        | TookUp(who, _)
        | ArmorClassSet(who, _) -> who = foe
        | _ -> false)

/// A blow with a thing that the hero does not hold is one with nothing named: the rules would refuse it, and the weapon is asked
/// about afterwards.
let private withOwnWeapon (world: World) (action: PlannedAction) =
    match action.Kind with
    | Attack(target, Some weapon) when
        world.Items.TryFind weapon |> Option.forall (fun item -> item.Holder <> HeldBy action.Actor)
        ->
        { action with
            Kind = Attack(target, None) }
    | _ -> action

/// The acts are judged before the answer is written, so a first blow at somebody whom the answer brings finds nobody. Some only
/// when the answer makes one enemy where the heroes are, the party stays there, and a refused act's own words name that enemy.
/// `world`: the page's own before the acts; `after` and `events`: what the answer came to.
let late storySeed page (world: World) (after: World) (events: Event list) answer (actions: PlannedAction list) =
    let foes =
        events
        |> List.choose (function
            | CharacterCreated made -> after.Characters.TryFind made.Id
            | _ -> None)
        |> List.filter (fun foe ->
            foe.Attitude = Hostile
            && foe.Life = Alive
            && foe.Location = world.PartyLocation
            && not (foe.Tags.Contains "hidden"))

    match foes with
    | [ foe ] when after.PartyLocation = world.PartyLocation ->
        let meant =
            missed world answer actions @ astray world actions
            |> List.filter (fun (_, act) -> Cues.namesSomeone foe.Name (Id.character foe.Id) act.Intent)
            |> List.map (fun (index, act) -> index, withOwnWeapon world act)

        if meant.IsEmpty then
            None
        else
            making foe.Id events
            |> struckAt storySeed page world meant actions foe
            |> Option.map (fun (events, struck) ->
                { Foe = foe
                  Events = events
                  Struck = struck
                  At = meant |> List.map fst |> Set.ofList })
    | _ -> None
