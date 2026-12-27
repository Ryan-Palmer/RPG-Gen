/// A weapon that a hero throws or drops in a fight (#535, docs/design/thrown-weapons.md). The Resolver rarely asks an op for
/// it, so code moves it: to the ground where they fight, never to the foe. The hero has it again with the next blow made
/// with it, for picking up a weapon is part of the attack (SRD 5.2.1), or when the party holds the field.
///
/// The plan of an order says which weapon a blow is made with, never that it is thrown: only the words do. They are read
/// narrowly, for a weapon that stays in hand though it was thrown is a small fault, and one lost by an honest order is a
/// large one. Whatever is in doubt stays in hand.
module RPGGen.Core.Throws

open System.Text.RegularExpressions

let private matcher (pattern: string) = Regex(pattern, RegexOptions.IgnoreCase ||| RegexOptions.CultureInvariant)

// ---------- the words ----------

/// The weapon's own noun as the words may say it: the last of its name, and "sword" for a longsword.
let private nounOf (item: Item) =
    let name = (Cues.ownName item).Split " of " |> Array.head

    match Cues.namingWords name |> List.tryLast with
    | None -> None
    | Some word ->
        let short =
            [ "sword"; "bow"; "axe"; "hammer"; "staff" ]
            |> List.filter (fun ending -> word.EndsWith(ending, System.StringComparison.OrdinalIgnoreCase))

        word :: short |> List.map Regex.Escape |> String.concat "|" |> Some

/// "her small dagger": the thing itself, never a part of it ("the tip of her dagger") or another's ("the guard's dagger").
let private thing (noun: string) =
    $@"(?:his|her|their|my|the|an?)\s+(?:(?!(?:of|and|from|with|at|to|or)\b)[\w-]+\s+){{0,2}}(?:{noun})\b(?!['’-])"

let private throwing =
    @"(?:throw(?:s|ing)?|threw|hurl(?:s|ed|ing)?|fling(?:s|ing)?|flung|toss(?:es|ed|ing)?|lob(?:s|bed|bing)?|chuck(?:s|ed|ing)?)"

let private dropping =
    @"(?:drop(?:s|ped|ping)?|discard(?:s|ed|ing)?|let(?:s|ting)? go of|(?:lay(?:s|ing)?|laid|put(?:s|ting)?|set(?:s|ting)?|throw(?:s|ing)?|threw) down)"

let private laying =
    @"(?:lay(?:s|ing)?|laid|put(?:s|ting)?|set(?:s|ting)?|plac(?:es?|ed|ing)|throw(?:s|ing)?|threw)"

let private picking =
    @"(?:pick(?:s|ed|ing)? up|retriev(?:es?|ed|ing)|recover(?:s|ed|ing)?|grab(?:s|bed|bing)?|snatch(?:es|ed|ing)?(?: up)?|scoop(?:s|ed|ing)?(?: up)?|tak(?:es?|ing)(?: up)?)"

let private ground = @"\s+(?:on|to|onto|upon)\s+the\s+(?:\w+\s+)?(?:ground|floor|deck|stones?)\b"

/// Words after which nobody knows whether it leaves the hand for good.
let private isDoubtful =
    let words =
        matcher @"\b(?:if|unless|until|when|once|catch\w*|juggl\w*|feint\w*|bluff\w*|pretend\w*|(?<!non-)threaten\w*)\b"

    fun (order: PlannedAction) -> words.IsMatch order.Intent

let private clauses =
    matcher @"\s*[,.;:!?—]+\s*(?:(?:and|then|while|before|but)\s+)*|\s+(?:and|then|while|before|but)\s+(?:then\s+)?"

/// The hero's name off the front of an order's words.
let private withoutName (actor: Character) (words: string) =
    let text = words.Trim()

    [ actor.Name; (actor.Name.Split ' ')[0] ]
    |> List.tryFind (fun name -> text.StartsWith(name + " ", System.StringComparison.OrdinalIgnoreCase))
    |> Option.map (fun name -> text.Substring(name.Length).Trim())
    |> Option.defaultValue text

let private clausesOf (actor: Character) (order: PlannedAction) =
    clauses.Split(withoutName actor order.Intent)
    |> List.ofArray
    |> List.filter (fun clause -> clause <> "")

/// The start of a clause that is the hero's own deed. Later clauses need a verb with an ending: in "orders him to yield and
/// drop the dagger" the one who drops is another.
let private deed (index: int) =
    if index = 0 then
        @"^(?:(?:attempts|tries)\s+to\s+)?"
    else
        @"^(?=\w+(?:s|ing|ed)\b|threw|flung|laid|let)"

/// The first clause, with the one before it, for which this holds.
let private someClause (clauses: string list) holds =
    (None :: List.map Some clauses, clauses @ [ "" ])
    ||> List.zip
    |> List.indexed
    |> List.exists (fun (index, (before, clause)) -> clause <> "" && holds index before clause)

/// "the bandit's dagger" is somewhere in the order's words.
let private isAnothers (noun: string) (order: PlannedAction) =
    Regex.IsMatch(order.Intent, $@"\w['’]s\s+(?:[\w-]+\s+){{0,2}}(?:{noun})\b", RegexOptions.IgnoreCase)

let private weaponOf (order: PlannedAction) =
    match order.Kind with
    | Attack(_, weapon) -> weapon
    | _ -> None

/// Thrown at something: "hurls her dagger at the guard", or "draws her dagger and hurls it at him" when the blow is made with it.
let private isThrown (actor: Character) (order: PlannedAction) (item: Item) =
    nounOf item
    |> Option.exists (fun noun ->
        let isOwn = weaponOf order = Some item.Id

        not (isAnothers noun order)
        && someClause (clausesOf actor order) (fun index before clause ->
            (matcher $@"{deed index}{throwing}\s+{thing noun}\s+at\b").IsMatch clause
            || (isOwn
                && (matcher $@"{deed index}{throwing}\s+it\s+at\b").IsMatch clause
                && before |> Option.exists (matcher $@"^\w+(?:\s+(?:out|up))?\s+{thing noun}$").IsMatch)))

/// Put out of hand: "drops her dagger", "lays the mace on the ground". Never by the blow that is struck with it.
let private isDropped (actor: Character) (order: PlannedAction) (item: Item) =
    nounOf item
    |> Option.exists (fun noun ->
        weaponOf order <> Some item.Id
        && not (isAnothers noun order)
        && someClause (clausesOf actor order) (fun index _ clause ->
            (matcher
                $@"{deed index}{dropping}\s+{thing noun}(?:$|{ground}|\s+to\s+(?:show|appear|prove|seem|surrender|calm)\b)")
                .IsMatch
                clause
            || (matcher $@"{deed index}{laying}\s+{thing noun}(?:\s+down)?(?:{ground}|(?<=\sdown)$)").IsMatch clause))

/// Of a dagger and a silvered dagger that the same words fit, the one whose whole name they say, else the one that the blow is
/// made with, else the first.
let private theOne (order: PlannedAction) (items: Item list) =
    let isSaid (item: Item) =
        let words = Cues.namingWords (Cues.ownName item)

        words.Length > 1
        && words
           |> List.forall (fun word -> Cues.hasWord (word.ToLowerInvariant()) (order.Intent.ToLowerInvariant()))

    items |> List.sortBy (fun item -> not (isSaid item), weaponOf order <> Some item.Id) |> List.tryHead

/// The weapons that this order, by its words, throws, and those it drops: one of each at the most. One of a stack is not
/// moved: eight javelins stay eight, as they are gathered after the fight.
let letsGo (world: World) (actor: Character) (order: PlannedAction) : Item list * Item list =
    if isDoubtful order then
        [], []
    else
        let weapons =
            World.itemsHeldBy actor.Id world
            |> List.filter (fun item -> item.Kind.IsWeapon && item.Quantity = 1 && not (item.Tags.Contains "destroyed"))

        let thrown = weapons |> List.filter (isThrown actor order) |> theOne order

        let dropped =
            weapons
            |> List.filter (fun item -> thrown <> Some item && isDropped actor order item)
            |> theOne order

        Option.toList thrown, Option.toList dropped

// ---------- out of hand ----------

/// The events of a turn after which a weapon lies on the ground. `rolls`: the turn's own.
let letGo (world: World) (order: PlannedAction) (rolls: RollResult list) : Event list =
    let isNothing = rolls |> List.forall (fun roll -> roll.IsRefused || roll.IsSkipped)

    match world.Characters.TryFind order.Actor with
    | Some actor when not isNothing && List.contains actor.Id world.Party ->
        let thrown, dropped = letsGo world actor order
        // Too far off to strike: the turn went to closing in, and nothing was thrown.
        let gone = dropped @ (if rolls |> List.exists _.IsClosed then [] else thrown)

        [ for item in gone do
              // In this order: `World.Lying` keeps in mind whether it was ready.
              ItemTransferred(item.Id, InLocation actor.Location)

              if actor.Equipped.Contains item.Id then
                  Unequipped(actor.Id, item.Id) ]
    | _ -> []

// ---------- in hand again ----------

/// The hero's own weapon that lies where they stand, let go of in this fight.
let lying (world: World) (actor: Character) : Item list =
    world.Lying
    |> Map.toList
    |> List.filter (fun (_, left) -> left.Owner = actor.Id)
    |> List.choose (fun (id, _) -> world.Items.TryFind id)
    |> List.filter (fun item -> item.Holder = InLocation actor.Location && not (item.Tags.Contains "destroyed"))

/// In hand again, and ready if it was, or when no other weapon is.
let private regain (world: World) (owner: Character) (item: Item) =
    let isArmed = Sheet.equippedItems world owner |> List.exists _.Kind.IsWeapon
    let wasReady = world.Lying.TryFind item.Id |> Option.exists _.WasReady

    [ ItemTransferred(item.Id, HeldBy owner.Id)
      if wasReady || not isArmed then
          Equipped(owner.Id, item.Id) ]

/// The noun of a lying weapon as the words that pick it up may say it.
let private lyingNoun (lying: Item list) (item: Item) =
    let any = if lying.Length = 1 then [ "weapon"; "blade" ] else []
    Option.toList (nounOf item) @ any |> String.concat "|"

/// "with her dagger": a deed done with this weapon.
let private isDoneWith (order: PlannedAction) (item: Item) =
    nounOf item
    |> Option.exists (fun noun ->
        not (isAnothers noun order) && (matcher $@"\bwith\s+{thing noun}").IsMatch order.Intent)

/// The lying weapon that this order's words pick up, or do something with, whatever else they do.
let private picked (world: World) (actor: Character) (order: PlannedAction) =
    let lying = lying world actor

    lying
    |> List.filter (fun item ->
        let noun = lyingNoun lying item

        isDoneWith order item
        || not (isAnothers noun order)
           && (matcher
                   $@"\b(?:{picking}|(?:reach|grop)\w*\s+(?:\w+\s+)?for)\s+{thing noun}(?=$|[.,;!]|\s+(?:up|and|then|from|before|to|again)\b)")
               .IsMatch
               order.Intent)
    |> theOne order

/// The order does nothing but pick it up: "scrambles to grab his shortsword and stand up".
let private onlyPicks (actor: Character) (order: PlannedAction) (noun: string) =
    (matcher
        $@"^(?:(?:attempts|tries)\s+to\s+)?(?:(?:reach|bend|stoop|crouch|kneel|scrambl)\w*\s+(?:(?:down|out|over|blindly)\s+)*(?:for|to\s+{picking})|{picking})\s+{thing noun}(?:\s+(?:up|again))?(?:\s+from\s+the\s+(?:\w+\s+)?(?:ground|floor|deck|stones?|stairs))?(?:\s+and\s+(?:stands?|gets?)\s+up)?[.!]*$")
        .IsMatch(withoutName actor order.Intent)

/// A blow with the body, or with something named that is no weapon of theirs.
let private otherBlow =
    matcher
        @"\b(?:punch\w*|kick\w*|fists?|knuckles|head-?butt\w*|elbow\w*|knee\w*|bit(?:e|es|ing)|claw\w*|tackl\w*|slap\w*|shoulder\w*|wrestl\w*|strangl\w*|unarmed|bare|with (?:an?|the|his|her|their|my|both|some)\b)"

/// The hero's own weapon that lies here and that this order's blow is made with: the one in the plan; for a blow whose plan has
/// none, or one that carries a spell and so never has (#405), the one that the words name, else any when the hero holds no other
/// for a blow in reach.
let private struckWith (world: World) (actor: Character) (order: PlannedAction) =
    let lying = lying world actor

    let named () = lying |> List.tryFind (isDoneWith order)

    let only () =
        let isArmed =
            World.itemsHeldBy actor.Id world
            |> List.exists (fun item ->
                match item.Kind with
                | Weapon key ->
                    not (item.Tags.Contains "destroyed")
                    && Srd.tryWeapon key |> Option.exists (fun data -> not data.Ranged)
                | _ -> false)

        if isArmed || otherBlow.IsMatch order.Intent then None else List.tryHead lying

    match order.Kind with
    | Attack(_, Some id) -> lying |> List.tryFind (fun item -> item.Id = id)
    | Attack(_, None)
    | Cast(SpellId(Spells.Carried _), _) -> named () |> Option.orElseWith only
    | _ -> None

/// Before an act: the hero has their own weapon that lies here in hand, if they strike with it or say that they pick it up. The
/// events, and the order, whose blow is then made with it.
let pickUp (world: World) (order: PlannedAction) : Event list * PlannedAction =
    match world.Characters.TryFind order.Actor with
    | Some actor when not world.Lying.IsEmpty ->
        let struck = struckWith world actor order

        let events =
            struck
            |> Option.orElseWith (fun () -> picked world actor order)
            |> Option.map (regain world actor)
            |> Option.defaultValue []

        events,
        (match order.Kind, struck with
         | Attack(target, None), Some item ->
             { order with
                 Kind = Attack(target, Some item.Id) }
         | _ -> order)
    | _ -> [], order

/// An order that has to do with the hero's own weapon that lies here: no dice for one that only picks it up, and a blow without
/// a weapon in its plan is made with it (`struckWith`). An act that does more keeps its dice.
let settlePickUp (world: World) (order: PlannedAction) =
    match order.Kind, world.Characters.TryFind order.Actor with
    | Attack(_, None), Some _ -> pickUp world order |> snd
    | Check _, Some actor when not world.Lying.IsEmpty ->
        let lying = lying world actor

        if lying |> List.exists (lyingNoun lying >> onlyPicks actor order) then
            { order with
                Kind = NoRoll "their own weapon lies here" }
        else
            order
    | _ -> order

/// The party holds the field: every weapon that still lies there is with its owner again.
let regained (world: World) (ending: FightEnd) : Event list =
    match ending with
    | FightEnd.Won
    | FightEnd.Routed ->
        (([]: Event list), world.Party)
        ||> List.fold (fun events id ->
            let owned = world.Characters.TryFind id |> Option.map (lying world) |> Option.defaultValue []

            (events, owned)
            ||> List.fold (fun events item ->
                let now = Evolve.fold world events
                events @ regain now now.Characters[id] item))
    | FightEnd.Fled
    | FightEnd.Surrendered
    | FightEnd.PartyFell -> []

/// Where a weapon that a hero let go of is, code knows. The other ops; those that only say again that it lies there; and those that
/// give it to a foe or break it, each with its reason. Another hero may still take it. `events`: the page's own by code.
let dropMoved (world: World) (events: Event list) (ops: Op list) : Op list * Op list * Rejection list =
    let now =
        events
        |> List.choose (function
            | ItemTransferred(id, InLocation _) when world.Items[id].Kind.IsWeapon -> Some id
            | _ -> None)
        |> Set.ofList

    let isHeld id = now.Contains id || world.Lying.ContainsKey id

    let isAgain op =
        match op with
        | TransferItem(id, Destination target) ->
            now.Contains id
            && not (world.Characters.ContainsKey(CharacterId target))
            && not (world.Items.ContainsKey(ItemId target))
        | _ -> false

    let refused op =
        match op with
        | TransferItem(id, Destination target) when isHeld id ->
            let isMember = List.contains (CharacterId target) world.Party
            // On a later page the owner may be told to have it again.
            if
                not isMember
                || (now.Contains id && Some(CharacterId target) = (world.Lying.TryFind id |> Option.map _.Owner))
            then
                Some id
            else
                None
        | DestroyItem(id, _) when isHeld id -> Some id
        | _ -> None

    let again, others = ops |> List.partition isAgain

    others |> List.filter (refused >> Option.isNone),
    again,
    others
    |> List.choose (fun op ->
        refused op
        |> Option.map (fun id ->
            { Op = op
              Errors =
                [ $"{world.Items[id].Name} lies on the ground, where a hero threw or dropped it in this fight" ] }))
