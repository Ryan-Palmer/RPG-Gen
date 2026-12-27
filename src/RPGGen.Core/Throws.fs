/// A weapon that a hero throws or drops in a fight (#535, docs/design/thrown-weapons.md). The Resolver rarely asks an op for
/// it, so code moves it: to the ground where they fight, never to the foe. The hero has it again with the next blow made
/// with it, for picking up a weapon is part of the attack (SRD 5.2.1), or when the party holds the field.
module RPGGen.Core.Throws

open System.Text.RegularExpressions

let private matcher (pattern: string) = Regex(pattern, RegexOptions.IgnoreCase ||| RegexOptions.CultureInvariant)

/// What a verb governs: the words up to the next preposition or clause. "her dagger" in "hurls her dagger at the guard".
let private phrase =
    @"(?<thing>(?:(?!(?:at|to|into|in|inside|onto|on|upon|from|toward|towards|against|with|and|for|over|across|through|past|beside|behind|between|before|as|while|then|so|but|because|by|under|near)\b)[\w'’-]+\s*)+)"

let private throwing =
    @"(?:throw(?:s|ing)?|threw|hurl(?:s|ed|ing)?|fling(?:s|ing)?|flung|toss(?:es|ed|ing)?|lob(?:s|bed|bing)?|chuck(?:s|ed|ing)?|launch(?:es|ed|ing)?)(?: (?:down|away|aside))?"

let private dropping =
    @"(?:drop(?:s|ped|ping)?|discard(?:s|ed|ing)?|abandon(?:s|ed|ing)?|let(?:s|ting)? go of|(?:lay(?:s|ing)?|laid|put(?:s|ting)?|set(?:s|ting)?|plac(?:es?|ed|ing)|cast(?:s|ing)?) (?:down|aside))"

/// "lays her sword down", "puts his mace on the ground".
let private laying = @"(?:lay(?:s|ing)?|laid|put(?:s|ting)?|set(?:s|ting)?|plac(?:es?|ed|ing))"

let private picking =
    @"(?:pick(?:s|ed|ing)?(?: up)?|retriev(?:es?|ed|ing)|recover(?:s|ed|ing)?|grab(?:s|bed|bing)?|snatch(?:es|ed|ing)?(?: up)?|scoop(?:s|ed|ing)?(?: up)?|tak(?:es?|ing)(?: up)?|fetch(?:es|ed|ing)?|(?:reach|search|feel|grop)(?:es|e|s|ed|ing)? (?:\w+ ){0,2}for)"

let private clauses =
    matcher @"\s*[,.;:!?—]+\s*(?:(?:and|then|while|before|but)\s+)*|\s+(?:and|then|while|before|but)\s+(?:then\s+)?"

/// The start of a clause that is the hero's own deed. Later clauses need a verb with an ending: in "orders him to yield and
/// drop his dagger" the one who drops is another.
let private headed (isFirst: bool) (verbs: string) =
    let form = if isFirst then "" else @"(?=\w+(?:s|ing|ed)\b|threw|flung|laid|let)"

    matcher
        $@"^(?:(?:he|she|they)\s+)?(?:\w+ly\s+)?(?:(?:attempts|tries|moves|chooses|decides)\s+to\s+(?:\w+ly\s+)?|{form}){verbs}\s+{phrase}"

let private heads verbs =
    let first, later = headed true verbs, headed false verbs
    fun index (clause: string) -> (if index = 0 then first else later).Match clause

let private throwHead = heads throwing
let private dropHead = heads dropping

let private layHead =
    let head = heads laying

    fun index (clause: string) ->
        let found = head index clause

        if
            found.Success
            && Regex.IsMatch(
                clause,
                @"\b(?:down|aside|(?:on|upon|to) the (?:\w+ )?(?:ground|floor|earth|deck|stones?))\b"
            )
        then
            Some found
        else
            None

let private toThrow = matcher $@"\bto {throwing}\s+{phrase}"
let private pickHead = heads picking
let private toPick = matcher $@"\bto (?:\w+ly )?{picking}\s+{phrase}"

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
    |> List.indexed

/// How it is done, after the thing: "her dagger hard".
let private manner =
    matcher @"(?:\s+(?:hard|straight|right|overhand|low|high|down|away|aside|up|back|\w+ly))+$"

/// Words for any weapon.
let private anyWeapon = matcher @"^(?:weapon|blade)s?$"

/// Another's, or the hero's own body: "the guard's dagger", "its blade", "himself".
let private notOwn = matcher @"\bits\b|\w['’]s\b|\w+sel(?:f|ves)\b"

/// The weapon of these that a verb's words name. The last word says what the thing is: "her sword arm" is no sword.
/// `used`: the weapon that the order names in its plan, for "it", and the first choice among several.
let private named (used: ItemId option) (weapons: Item list) (thing: string) =
    let said = manner.Replace(thing.Trim(), "")
    let last = said.Split ' ' |> Array.last
    let first = weapons |> List.sortBy (fun item -> used <> Some item.Id)

    if notOwn.IsMatch said then
        None
    elif anyWeapon.IsMatch last || said = "it" then
        match weapons with
        | [ only ] -> Some only
        | _ -> weapons |> List.tryFind (fun item -> used = Some item.Id)
    else
        // Of a dagger and a silvered dagger, the one whose words are all said.
        let fits = first |> List.filter (Cues.namesThing last)

        fits
        |> List.tryFind (fun item ->
            let names = Cues.namingWords (Cues.ownName item)

            names.Length > 1
            && names |> List.forall (fun word -> Cues.hasWord (word.ToLowerInvariant()) (said.ToLowerInvariant())))
        |> Option.orElse (List.tryHead fits)

let private weaponOf (order: PlannedAction) =
    match order.Kind with
    | Attack(_, weapon) -> weapon
    | _ -> None

let private thing (found: Match) = if found.Success then Some found.Groups["thing"].Value else None

/// A hero's whole weapons. One of a stack is not moved: eight javelins stay eight, as they are gathered after the fight.
let private inHand (world: World) (actor: Character) =
    World.itemsHeldBy actor.Id world
    |> List.filter (fun item -> item.Kind.IsWeapon && item.Quantity = 1 && not (item.Tags.Contains "destroyed"))

/// The weapons that this order, by its words, throws, and those it drops.
let letsGo (world: World) (actor: Character) (order: PlannedAction) : Item list * Item list =
    let weapons = inHand world actor
    let used = weaponOf order
    let clauses = clausesOf actor order
    let find = List.choose (named used weapons) >> List.distinct

    let thrown =
        (clauses |> List.choose (fun (index, clause) -> throwHead index clause |> thing))
        // "Draws her dagger to throw it at the guard": a blow is the hero's own.
        @ (if order.Kind.IsAttack then toThrow.Matches order.Intent |> Seq.choose thing |> List.ofSeq else [])
        |> find

    let dropped =
        clauses
        |> List.collect (fun (index, clause) ->
            // "Drops her dagger into her bag" puts it away.
            let isPutAway = Regex.IsMatch(clause, @"\b(?:into|in|inside)\b", RegexOptions.IgnoreCase)

            [ if not isPutAway then
                  yield! dropHead index clause |> thing |> Option.toList
              yield! layHead index clause |> Option.bind thing |> Option.toList ])
        |> find
        // It is not dropped by the blow that is struck with it.
        |> List.filter (fun item -> used <> Some item.Id && not (List.contains item thrown))

    thrown, dropped

/// The events of a turn after which a weapon lies on the ground. `rolls`: the turn's own.
let letGo (world: World) (order: PlannedAction) (rolls: RollResult list) : Event list =
    let isNothing = rolls |> List.forall (fun roll -> roll.IsRefused || roll.IsSkipped)

    match world.Characters.TryFind order.Actor with
    | Some actor when not isNothing && List.contains actor.Id world.Party ->
        let thrown, dropped = letsGo world actor order
        // Too far off to strike: the turn went to closing in, and nothing was thrown.
        let gone = dropped @ (if rolls |> List.exists _.IsClosed then [] else thrown)

        [ for item in gone do
              if actor.Equipped.Contains item.Id then
                  Unequipped(actor.Id, item.Id)

              ItemTransferred(item.Id, InLocation actor.Location) ]
    | _ -> []

/// The hero's own weapon that lies where they stand, let go of in this fight.
let lying (world: World) (actor: Character) : Item list =
    world.Lying
    |> Map.toList
    |> List.filter (fun (_, owner) -> owner = actor.Id)
    |> List.choose (fun (id, _) -> world.Items.TryFind id)
    |> List.filter (fun item -> item.Holder = InLocation actor.Location && not (item.Tags.Contains "destroyed"))

/// In hand again, and ready when no other weapon is.
let private regain (world: World) (owner: Character) (item: Item) =
    let isArmed = Sheet.equippedItems world owner |> List.exists _.Kind.IsWeapon

    [ ItemTransferred(item.Id, HeldBy owner.Id)
      if not isArmed then
          Equipped(owner.Id, item.Id) ]

/// The lying weapon that this order's words pick up.
let private picked (world: World) (actor: Character) (order: PlannedAction) =
    match lying world actor with
    | [] -> None
    | weapons ->
        (clausesOf actor order |> List.choose (fun (index, clause) -> pickHead index clause |> thing))
        @ (toPick.Matches order.Intent |> Seq.choose thing |> List.ofSeq)
        |> List.tryPick (named None weapons)

/// Before an act: the hero takes up their own weapon that lies here, if they strike with it or say that they pick it up.
let pickUp (world: World) (order: PlannedAction) : Event list =
    match world.Characters.TryFind order.Actor with
    | Some actor ->
        let struck = lying world actor |> List.tryFind (fun item -> weaponOf order = Some item.Id)

        // A roll that decides something else has not failed yet: only an act that needs none is sure of it.
        let said = if order.Kind.IsNoRoll || order.Kind.IsAttack then picked world actor order else None

        struck |> Option.orElse said |> Option.map (regain world actor) |> Option.defaultValue []
    | None -> []

/// A blow with the body, or with something named that is no weapon of theirs.
let private otherBlow =
    matcher
        @"\b(?:punch\w*|kick\w*|fists?|knuckles|head-?butt\w*|elbow\w*|knee\w*|bit(?:e|es|ing)|claw\w*|tackl\w*|slap\w*|shoulder\w*|wrestl\w*|strangl\w*|unarmed|bare|with (?:an?|the|his|her|their|my|both|some)\b)"

/// An order that has to do with the hero's own weapon that lies here: no dice for picking it up, and a blow that names nothing
/// to strike with, by a hero with no other weapon, is made with it.
let settlePickUp (world: World) (order: PlannedAction) =
    match order.Kind, world.Characters.TryFind order.Actor with
    | Attack(target, None), Some actor when not (otherBlow.IsMatch order.Intent) ->
        let isArmed =
            World.itemsHeldBy actor.Id world
            |> List.exists (fun item -> item.Kind.IsWeapon && not (item.Tags.Contains "destroyed"))

        match lying world actor with
        | item :: _ when not isArmed ->
            { order with
                Kind = Attack(target, Some item.Id) }
        | _ -> order
    | Check _, Some actor when (picked world actor order).IsSome ->
        { order with
            Kind = NoRoll "their own weapon lies here" }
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
            if not isMember || (now.Contains id && Some(CharacterId target) = world.Lying.TryFind id) then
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
