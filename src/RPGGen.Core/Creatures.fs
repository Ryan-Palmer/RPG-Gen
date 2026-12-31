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
      creature "armour" [ Kind.Made ] [ "animated-armor" ]
      creature "gargoyle" [ Kind.Made; Kind.Monster ] [ "gargoyle" ]
      creature "guardian" [ Kind.Made ] [ "shield-guardian"; "animated-armor" ]
      creature "goblin" [ Kind.Monster ] [ "goblin-warrior" ]
      creature "goblin-chief" [ Kind.Monster ] [ "goblin-boss"; "goblin-warrior" ]
      creature "kobold" [ Kind.Monster; Kind.Animal ] [ "kobold-warrior" ]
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

/// Is this a block that people have?
let isPeoples (block: string) = peoplesBlocks.Contains block

/// Someone new as the story will hold them: with the look the player asked for (#222) and the pronouns the arc gave
/// them (#311), as `Decide.newNpc` makes them.
let private asMade (world: World) (spec: NewCharacter) =
    { spec with
        Visual = StoryArc.askedLook world spec.Name |> Option.defaultValue spec.Visual
        Pronouns = StoryArc.castPronouns world spec.Name |> Option.orElse spec.Pronouns }

/// Whom the question is asked about, as the story will hold them; None: nobody. Not when the Resolver made a person of
/// them twice over, with a person's block and she, he or they; and not when the arc's own person comes instead of being
/// made again (`Decide.castNamesake`), who has a block already.
let asked (world: World) (spec: NewCharacter) : NewCharacter option =
    let made = asMade world spec

    let aPersonsBlock =
        Srd.chosen spec.StatBlock
        |> Option.forall (fun key -> peoplesBlocks.Contains key || (Srd.tryStatBlock key).IsNone)

    let anIt = made.Pronouns |> Option.forall _.IsIt

    if (anIt || not aPersonsBlock) && (Decide.castNamesake world spec).IsNone then Some made else None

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

/// The average share an answer must pass: at exactly half, one order alone could decide.
let leastShare = 0.5

/// From this average share of "a person" on, the Resolver's block stays, whatever leads: no miller gets a monster's block.
let personShare = 0.2

/// The answer that leads, if it has the least share.
let private leading (found: ('option * float) list) =
    let answer, share = found |> List.maxBy snd
    if share > leastShare then Some answer else None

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

/// From this average share of "none of these" on, the Resolver's block stays: one order alone could otherwise outvote a
/// plain "none" in the other (a shape in the dark became a living shadow).
let noneShare = 0.25

/// The creature; None: none of these, or not sure.
let creatureOf (orders: (Creature option list * Map<string, float> option) list) =
    shares orders
    |> Option.filter (List.forall (fun (creature, share) -> creature.IsSome || share < noneShare))
    |> Option.bind leading
    |> Option.flatten

/// The blocks of a creature of the plan that is to be fought (docs/design/real-dangers.md), the right one first, then weaker
/// ones of its kind for a party that could not bear it. Something that is no creature of ours has the kind's own.
let ladder (kind: Kind option) (creature: Creature option) : string list =
    let ofKind =
        match kind with
        | Some Kind.Animal -> [ "dire-wolf"; "wolf"; "giant-rat" ]
        | Some Kind.Dead -> [ "ghoul"; "shadow"; "zombie" ]
        | Some Kind.Made -> [ "animated-armor"; "skeleton"; "zombie" ]
        | Some Kind.Monster -> [ "ogre"; "ghoul"; "wolf" ]
        | Some Kind.Person
        | Some Kind.Unknown
        | None -> [ "ghoul"; "zombie" ]

    (creature |> Option.map _.Blocks |> Option.defaultValue []) @ ofKind |> List.distinct

let private xpOf (statBlock: string option) =
    Srd.chosen statBlock |> Option.bind Srd.tryStatBlock |> Option.defaultValue Srd.commoner |> _.Xp

/// The strength the page may set against the party, in XP: the Hostile foes where the party is, where it goes and where
/// the page's new characters stand; those the page turns Hostile or moves; and everyone new, Hostile or not, since a party
/// may attack anyone. The arc's own person who comes instead of being made again counts with the block they have.
let private danger (world: World) (ops: Op list) =
    let at (Place place) = LocationId place

    let places =
        world.PartyLocation
        :: (ops
            |> List.choose (fun op ->
                match op with
                | CreateCharacter spec -> Some(at spec.Place)
                | MoveParty toward -> Some toward
                // A member's move is the party's (`Mechanics.shapeMoves`).
                | MoveCharacter(who, toward) when List.contains who world.Party -> Some(at toward)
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
            | CreateCharacter spec -> Decide.castNamesake world spec
            | _ -> None)
        |> List.filter (fun character -> character.Kind = NonPlayer && character.Life = Alive)

    let known = standing @ coming |> List.distinctBy _.Id |> List.sumBy Encounter.xp

    let made =
        ops
        |> List.sumBy (fun op ->
            match op with
            | CreateCharacter spec when (Decide.castNamesake world spec).IsNone -> xpOf spec.StatBlock
            | _ -> 0)

    known + made

/// The blocks a creature may get, the right one first. Someone who is not Hostile does not lose their voice to a stand-in:
/// a ghost can be spoken to, a specter cannot.
let private blocksFor (spec: NewCharacter) (creature: Creature) =
    let talks key = Srd.talks (Some key)

    match creature.Blocks with
    | right :: standIns when spec.Attitude <> Hostile && talks right -> right :: List.filter talks standIns
    | blocks -> blocks

/// The page's ops with each new character `found` names given a block of its creature: the first with which the whole page
/// is within the party's encounter budget. The chapter's one foe over the budget is the Resolver's to spend, never used
/// here, so a page that is over it already changes nothing. No such block: the Resolver's stays.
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
                |> Option.bind (blocksFor spec >> List.tryFind (fun key -> danger world (changed key) <= budget))
                |> Option.map changed
                |> Option.defaultValue settled
            | _ -> settled)
        ops
