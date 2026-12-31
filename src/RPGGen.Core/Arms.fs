/// What an ordinary person fights with (#442, docs/design/own-things.md): their own thing, chosen by code as they first come
/// into a fight, and kept. The commoner's stat block hands out nothing; its numbers do not change with the thing.
module RPGGen.Core.Arms

open System.Text.RegularExpressions
open RPGGen.Core.Tables

let private matcher (pattern: string) =
    Regex(pattern, RegexOptions.IgnoreCase ||| RegexOptions.CultureInvariant ||| RegexOptions.Compiled)

/// Where a phrase stops being about the person themself: "a widow | who distrusts the priest", "the son of | a miller".
let private aside =
    matcher
        @"\b(who|whose|whom|that|which|with|without|from|for|by|to|against|in|at|on|near|under|carrying|holding|clutching|fleeing|hunting|chasing|avoiding|fearing|owes?|owed|owing|fears?|hates?|seeking|robbing|guarding|disguised|posing|pretending|(son|daughter|wife|husband|widow|widower|child|brother|sister|mother|father|friend|enemy) of)\b"

/// The part of a phrase that says who somebody is: "a hull reader", of one "who has gone deaf".
let self (phrase: string) =
    let found = aside.Match phrase
    if found.Success then phrase.Substring(0, found.Index) else phrase

let private child =
    matcher
        @"\b(child|children|boys?|girls?|urchins?|orphans?|lads?|lass|lasses|kids?|toddlers?|baby|babies|infants?|youngsters?)\b(?!['’])|\b([4-9]|1[0-2]|four|five|six|seven|eight|nine|ten|eleven|twelve)[- ](years?|winters|summers)[- ]old\b"

/// A child never takes anything up.
let private isChild (person: Character) =
    [ person.Name; person.Concept; person.Visual ] |> List.exists (self >> child.IsMatch)

// Not a possessive: a fisherman's son is no fisherman.
let private workWords (work: string list) =
    let words = String.concat "|" work
    matcher $@"\b({words})s?\b(?!['’])"

let private work = WorkThings.workThings |> List.map (fun row -> workWords row.Work, row.Thing)

let private skills =
    WorkThings.workSkills
    |> List.choose (fun row ->
        Srd.allSkills
        |> List.tryFind (fun skill -> string skill = row.Skill)
        |> Option.map (fun skill -> workWords row.Work, skill))

/// Of the first work that their name, then their concept, says is theirs.
let private ofWork (rows: (Regex * 'a) list) (person: Character) : 'a option =
    [ person.Name; person.Concept ]
    |> List.tryPick (fun phrase ->
        let said = self phrase

        rows
        |> List.choose (fun (words, thing) ->
            let found = words.Match said
            if found.Success then Some(found.Index, thing) else None)
        |> List.sortBy fst
        |> List.tryHead
        |> Option.map snd)

/// What suits their work.
let private byWork (person: Character) = ofWork work person

/// The work may be what they hide: "an alchemist disguised as a beggar", "the missing surveyor".
let private hiding =
    matcher
        @"\b(disguis\w*|pos(es|ing|ed)|pretend\w*|secret\w*|hidden|hiding|undercover|false|fake|impost[eo]rs?|really|actually|smugglers?|pirates?|spy|spies|thie(f|ves)|bandits?|outlaws?|assassins?)\b"

/// Of the work itself, not of what follows: "a ferrywoman who lost her boat" hides nothing.
let private doubtful =
    matcher @"\b(true|missing|lost|vanished|wanted|exiled|fugitive|runaway|believed|supposed\w*|former)\b"

let private hides (person: Character) = hiding.IsMatch person.Concept || doubtful.IsMatch(self person.Concept)

/// The skill of their work, where their name or concept says one and hides nothing.
let skillOf (person: Character) : Skill option = if hides person then None else ofWork skills person

/// Do they go armed by their work: a guard, a hunter?
let isArmedWork (person: Character) = (ofWork [ workWords WorkThings.armedWork, () ] person).IsSome

/// Their plain work in the concept's own words, which anybody who goes about with them knows (#582): "A hull reader", of one "who has gone deaf".
let plainWork (person: Character) : string option =
    let work = (self (person.Concept.Split(',')[0])).Trim().TrimEnd('.')

    let isPlain =
        Regex.IsMatch(work, @"^an? \S+(?: \S+){0,3}$", RegexOptions.IgnoreCase)
        && not (hides person)
        && (let named =
                { person with
                    Name = ""
                    Concept = work }

            (ofWork skills named).IsSome || (byWork named).IsSome || isArmedWork named)

    if isPlain then Some work else None

let private title (words: string) =
    words.Split ' '
    |> Array.map (fun word -> string (System.Char.ToUpperInvariant word[0]) + word.Substring 1)
    |> String.concat " "

/// A thing that a look or a name can say: how it is written, what it is called, and its kind.
let private sayable =
    [ for weapon in Srd.weapons do
          if not (WorkThings.notInLooks.Contains weapon.Name) then
              weapon.Name, Weapon weapon.Key
      for thing in WorkThings.strikers do
          title thing, Gear ]

/// Not in a likeness: "a nose like a hammer".
let private inLooks =
    sayable
    |> List.map (fun (name, kind) ->
        matcher
            $@"(?<!\b(like|as)\s+((an?|the)\s+)?(\w+\s+)?)\b{Regex.Escape name}s?\b(?!-|\s+(of|wounds?|scars?|marks?)\b)",
        name,
        kind)

/// What their own look, or else what is said of who they are, says that they have: the first thing named.
let private byLook (person: Character) =
    let look = $"{person.Visual} {person.Description} {person.Concept}"

    inLooks
    |> List.choose (fun (words, name, kind) ->
        let found = words.Match look
        if found.Success then Some((found.Index, -found.Length), (name, kind)) else None)
    |> List.sortBy fst
    |> List.tryHead
    |> Option.map snd

let private endsIn = sayable |> List.map (fun (name, _) -> matcher $@"\b{Regex.Escape name}s?$")

/// Can a thing of this name strike a blow? Its words may be an id's ("gondola-oar"), and "of" ends them ("Pot of Grease").
let private strikes (name: string) =
    let plain = (name.Replace('-', ' ').Split " of ")[0]
    endsIn |> List.exists _.IsMatch(plain.Trim())

/// How a blow with their own thing hurts; the numbers are the stat block's.
let hurts (item: Item) =
    match item.Kind with
    | Weapon key -> Srd.tryWeapon key |> Option.map _.DamageType |> Option.defaultValue Bludgeoning
    | _ when WorkThings.edged |> List.exists (fun name -> Cues.namesSomeone name name item.Name) -> Slashing
    | _ -> Bludgeoning

/// Is it a thing of this name? A quarterstaff is a staff and a battleaxe an axe, but a horseshoe is no hoe, nor taxes an axe.
let private isA (name: string) (thing: string) =
    let start =
        match name.ToLowerInvariant() with
        | "axe" -> @"(?<!\b[tw])"
        | "staff"
        | "hammer"
        | "club" -> ""
        | _ -> @"\b"

    Regex.IsMatch(
        thing.Replace('-', ' '),
        $@"{start}{Regex.Escape name}(?:e?s)?\b",
        RegexOptions.IgnoreCase ||| RegexOptions.CultureInvariant
    )

let private isCommoner (person: Character) = person.StatBlock = Some Srd.commoner.Key

/// What a new commoner's look says that they have, unless `carrying` names it already: it is made with them.
let withLook (person: Character) (carrying: string list) : (string * ItemKind) option =
    if not (isCommoner person) || isChild person then
        None
    else
        byLook person |> Option.filter (fun (name, _) -> not (carrying |> List.exists (isA name)))

/// What they will fight with, and the item to make if they have none like it: what their look names, what they carry, what
/// suits their work, else their bare hands.
let choose (world: World) (person: Character) : OwnThing * Item option =
    let held =
        World.itemsHeldBy person.Id world
        |> List.filter (fun item -> not (item.Tags.Contains "destroyed"))
        |> List.sortBy (fun item -> not item.Kind.IsWeapon, not (person.Equipped.Contains item.Id), item.Id)

    let like (name: string) = held |> List.tryFind (_.Name >> isA name)

    let make (name, kind) =
        let id = ItemId(Slug.unique (World.idTaken world) (Slug.ofName name))

        let item =
            { Id = id
              Name = name
              Kind = kind
              Description = ""
              Holder = HeldBy person.Id
              Quantity = 1
              Tags = Set.empty }

        OwnThing.Thing id, Some item

    let have (item: Item) = OwnThing.Thing item.Id, None

    if isChild person || person.Pronouns = Some Pronouns.It then
        OwnThing.BareHands, None
    else
        match byLook person, held |> List.tryFind (fun item -> item.Kind.IsWeapon || strikes item.Name) with
        | Some(name, kind), _ -> like name |> Option.map have |> Option.defaultWith (fun () -> make (name, kind))
        | None, Some item -> have item
        | None, None ->
            byWork person
            |> Option.map (fun thing -> make (thing, Gear))
            |> Option.defaultValue (OwnThing.BareHands, None)

/// As these people come into a fight: each commoner who has never been in one takes up their own thing, for good.
let takeUp (world: World) (fighters: CharacterId list) : Event list =
    (([]: Event list), fighters)
    ||> List.fold (fun events id ->
        let now = Evolve.fold world events

        match now.Characters.TryFind id with
        | Some person when isCommoner person && person.FightsWith.IsNone ->
            let thing, made = choose now person
            events @ (made |> Option.map ItemCreated |> Option.toList) @ [ TookUp(id, thing) ]
        | _ -> events)

/// The ops, then those left out on a round: they make a person's own thing once more in their hands (#565,
/// docs/design/one-thing.md).
let dropMade (world: World) (ops: Op list) : Op list * Op list =
    ops
    |> List.partition (function
        | CreateItem { Name = name
                       Destination = Destination target
                       Quantity = 1 } ->
            match world.Characters.TryFind(CharacterId target) with
            | Some { FightsWith = Some(OwnThing.Thing id) } ->
                world.Items.TryFind id
                |> Option.forall (fun own ->
                    own.Holder <> HeldBy(CharacterId target) || not (Names.isSameThing own.Name name))
            | _ -> true
        | _ -> true)

/// The ops, then those left out on a round (#607): they hand a hero what a foe who still fights holds, though no hero won
/// a roll this round. A foe is disarmed by the dice, never by the storyteller's word.
let keepFoes (world: World) (rolls: RollResult list) (ops: Op list) : Op list * Rejection list =
    let isMember id = List.contains id world.Party

    let isWon =
        rolls
        |> List.exists (function
            | Checked(who, _, _, _, true)
            | Contested(who, _, _, _, true) -> isMember who
            | _ -> false)

    let isStanding id =
        world.Characters.TryFind id
        |> Option.exists (fun other ->
            other.Attitude = Hostile
            && other.Life = Alive
            && not (isMember id)
            && not (world.PaidFoes.Contains id))

    let isTaken =
        function
        | TransferItem(id, Destination target) when not isWon && isMember (CharacterId target) ->
            match world.Items.TryFind id with
            | Some { Holder = HeldBy foe } -> isStanding foe
            | _ -> false
        | _ -> false

    let taken, others = ops |> List.partition isTaken

    others,
    taken
    |> List.map (fun op ->
        { Op = op
          Errors = [ "a foe who still fights keeps what they hold: nobody won it from them" ] })

/// Somebody just made whose look names a thing: it is theirs from the start (#467), so that when the party gets it before
/// their first fight, no second one is made. `world`: with them and their things in it.
let settled (world: World) (id: CharacterId) : Event list =
    match world.Characters.TryFind id with
    | Some person when (withLook person []).IsSome -> takeUp world [ id ]
    | _ -> []
