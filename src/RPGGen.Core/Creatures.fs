/// Which stat block a new creature gets, asked after the Resolver's answer (#406, docs/design/more-creatures.md section 7).
/// The Resolver picks from the fifteen blocks on offer (`Srd.offeredBlocks`), so a giant crab comes as a giant rat. Two
/// closed questions read the creature's own look: what kind of thing is it, then which of that kind. Code decides whom to
/// ask about, reads the odds, and picks a block whose strength the page can bear. Whatever is unsure keeps the Resolver's
/// block; nothing is refused.
module RPGGen.Core.Creatures

[<RequireQualifiedAccess>]
type Kind =
    | Person
    | Animal
    | Dead
    | Made
    | Monster
    /// Not a creature, or the text does not show what it is.
    | Unknown

let kinds = [ Kind.Person; Kind.Animal; Kind.Dead; Kind.Made; Kind.Monster; Kind.Unknown ]

/// A creature the question can answer with.
type Creature =
    {
        /// Its name in the labelled sets and the odds.
        Word: string
        /// The kinds it is listed under: more than one where a reader could take it for either.
        Kinds: Kind list
        /// Its stat blocks, the right one first, then weaker stand-ins for a party that could not face it.
        Blocks: string list
    }

let private creature word kinds blocks =
    { Word = word
      Kinds = kinds
      Blocks = blocks }

let all =
    [ creature "wolf" [ Kind.Animal ] [ "wolf" ]
      creature "great-wolf" [ Kind.Animal ] [ "dire-wolf"; "wolf" ]
      creature "frost-wolf" [ Kind.Animal; Kind.Monster ] [ "winter-wolf"; "dire-wolf"; "wolf" ]
      creature "dog" [ Kind.Animal ] [ "mastiff" ]
      creature "bear" [ Kind.Animal ] [ "brown-bear" ]
      creature "white-bear" [ Kind.Animal ] [ "polar-bear"; "brown-bear" ]
      creature "rat" [ Kind.Animal ] [ "giant-rat" ]
      creature "rats" [ Kind.Animal ] [ "swarm-of-rats" ]
      creature "crab" [ Kind.Animal ] [ "giant-crab" ]
      creature "octopus" [ Kind.Animal; Kind.Monster ] [ "giant-octopus" ]
      creature "shark" [ Kind.Animal ] [ "hunter-shark" ]
      creature "crocodile" [ Kind.Animal ] [ "crocodile" ]
      creature "spider" [ Kind.Animal; Kind.Monster ] [ "giant-spider" ]
      creature "centipede" [ Kind.Animal; Kind.Monster ] [ "giant-centipede" ]
      creature "snake" [ Kind.Animal ] [ "giant-venomous-snake" ]
      creature "skeleton" [ Kind.Dead ] [ "skeleton" ]
      creature "zombie" [ Kind.Dead ] [ "zombie" ]
      creature "ghoul" [ Kind.Dead; Kind.Monster ] [ "ghoul"; "zombie" ]
      creature "wight" [ Kind.Dead ] [ "wight"; "skeleton" ]
      creature "ghost" [ Kind.Dead ] [ "ghost"; "specter" ]
      creature "shadow" [ Kind.Dead; Kind.Monster ] [ "shadow" ]
      creature "armour" [ Kind.Made; Kind.Dead ] [ "animated-armor" ]
      creature "gargoyle" [ Kind.Made; Kind.Monster ] [ "gargoyle" ]
      creature "guardian" [ Kind.Made ] [ "shield-guardian"; "animated-armor" ]
      creature "goblin" [ Kind.Monster ] [ "goblin-warrior" ]
      creature "goblin-chief" [ Kind.Monster ] [ "goblin-boss"; "goblin-warrior" ]
      creature "kobold" [ Kind.Monster ] [ "kobold-warrior" ]
      creature "ogre" [ Kind.Monster ] [ "ogre" ]
      creature "troll" [ Kind.Monster ] [ "troll"; "ogre" ]
      creature "giant" [ Kind.Monster ] [ "hill-giant"; "ogre" ]
      creature "harpy" [ Kind.Monster ] [ "harpy" ]
      creature "merfolk" [ Kind.Monster ] [ "merfolk-skirmisher" ]
      creature "dryad" [ Kind.Monster ] [ "dryad" ]
      creature "hag" [ Kind.Monster ] [ "green-hag" ]
      creature "griffon" [ Kind.Monster; Kind.Animal ] [ "griffon" ]
      creature "owlbear" [ Kind.Monster; Kind.Animal ] [ "owlbear" ]
      creature "ooze" [ Kind.Monster ] [ "gray-ooze" ]
      creature "dragon" [ Kind.Monster ] [ "young-white-dragon" ] ]

/// The answers of the second question: the creatures of a kind, then None for "none of these".
let within (kind: Kind) =
    (all |> List.filter (fun creature -> List.contains kind creature.Kinds) |> List.map Some) @ [ None ]

/// The blocks a person gets. The new ones of #367 wait: a tough or a spy cannot be told from a look.
let private peoplesBlocks =
    set [ "commoner"; "bandit"; "bandit-captain"; "cultist"; "guard"; "noble"; "priest-acolyte"; "scout" ]

/// Whether the question is asked about someone new: not when the Resolver made a person of them twice over, with a
/// person's block and she, he or they.
let asked (spec: NewCharacter) =
    let aPersonsBlock =
        Srd.chosen spec.StatBlock
        |> Option.forall (fun key -> peoplesBlocks.Contains key || (Srd.tryStatBlock key).IsNone)

    let anIt = spec.Pronouns |> Option.forall _.IsIt
    anIt || not aPersonsBlock

/// Answers are single letters: the odds are read from the first token, and too many of the creatures' words begin alike.
let letters (count: int) = [ for index in 0 .. count - 1 -> string (char (int 'A' + index)) ]

/// Each option's share of the odds, averaged over the orders. An order: the options as listed, lettered from A, and the
/// odds of the letters. None when any order has no odds.
let shares (orders: ('option list * Map<string, float> option) list) : ('option * float) list option =
    match orders with
    | [] -> None
    | (options, _) :: _ ->
        Odds.sharesInEveryOrder (letters options.Length) (orders |> List.map snd)
        |> Option.map (fun shares ->
            options
            |> List.map (fun option ->
                option,
                List.zip (orders |> List.map fst) shares
                |> List.averageBy (fun (listed, share) ->
                    share (letters listed.Length |> List.item (List.findIndex ((=) option) listed)))))

/// The least average share an answer needs.
let leastShare = 0.5

/// From this average share of "a person" on, the Resolver's block stays, whatever leads: no miller gets a monster's block.
let personShare = 0.2

/// The answer that leads, if it has the least share.
let private leading (found: ('option * float) list) =
    let answer, share = found |> List.maxBy snd
    if share >= leastShare then Some answer else None

/// The kind to ask the second question of; None: the Resolver's block stays.
let kindOf (orders: (Kind list * Map<string, float> option) list) =
    shares orders
    |> Option.filter (List.forall (fun (kind, share) -> kind <> Kind.Person || share < personShare))
    |> Option.bind leading
    |> Option.filter (fun kind -> kind <> Kind.Unknown)

/// Whether one order alone already says "a person" so surely that no later order can take it under `personShare`.
let surelyPerson (order: Kind list * Map<string, float> option) =
    shares [ order ]
    |> Option.exists (List.exists (fun (kind, share) -> kind = Kind.Person && share >= 2.0 * personShare))

/// The creature; None: none of these, or not sure.
let creatureOf (orders: (Creature option list * Map<string, float> option) list) =
    shares orders |> Option.bind leading |> Option.flatten

let private xpOf (statBlock: string option) =
    Srd.chosen statBlock |> Option.bind Srd.tryStatBlock |> Option.defaultValue Srd.commoner |> _.Xp

/// The strength the page may set against the party, in XP: the Hostile foes where the party is, where it goes and where
/// the page's new characters stand; those the page turns Hostile or moves; and everyone new, Hostile or not, since a party
/// may attack anyone.
let private danger (world: World) (ops: Op list) =
    let places =
        world.PartyLocation
        :: (ops
            |> List.choose (fun op ->
                match op with
                | CreateCharacter spec ->
                    let (Place place) = spec.Place
                    Some(LocationId place)
                | MoveParty toward -> Some toward
                | _ -> None))
        |> List.distinct

    let standing = places |> List.collect (Encounter.foesAt world)

    let coming =
        ops
        |> List.choose (fun op ->
            match op with
            | SetAttitude(who, Hostile) -> world.Characters.TryFind who
            | MoveCharacter(who, _) ->
                world.Characters.TryFind who |> Option.filter (fun character -> character.Attitude = Hostile)
            | _ -> None)
        |> List.filter (fun character -> character.Kind = NonPlayer && character.Life = Alive)

    let known = standing @ coming |> List.distinctBy _.Id |> List.sumBy Encounter.xp

    let made =
        ops
        |> List.sumBy (fun op ->
            match op with
            | CreateCharacter spec -> xpOf spec.StatBlock
            | _ -> 0)

    known + made

/// The page's ops with each new character `found` names given a block of its creature: the first that is no stronger than
/// the Resolver's own, or that leaves the whole page within the party's encounter budget. The chapter's one foe over the
/// budget is the Resolver's to spend, never used here. No such block: the Resolver's stays.
let settle (tier: XpAward) (world: World) (found: NewCharacter -> Creature option) (ops: Op list) : Op list =
    let budget = Encounter.budget tier world

    ops
    |> List.indexed
    |> List.fold
        (fun settled (index, op) ->
            match op with
            | CreateCharacter spec ->
                let changed key = settled |> List.updateAt index (CreateCharacter { spec with StatBlock = Some key })

                found spec
                |> Option.bind (fun creature ->
                    creature.Blocks
                    |> List.tryFind (fun key ->
                        xpOf (Some key) <= xpOf spec.StatBlock || danger world (changed key) <= budget))
                |> Option.map changed
                |> Option.defaultValue settled
            | _ -> settled)
        ops
