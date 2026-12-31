/// A thing that a new person carries and that the answer also makes by itself (#545, docs/design/one-thing.md). The Resolver cannot
/// name a new person's id, so it writes the thing twice: in their `Carrying`, and as a `CreateItem` that lies "here" or is with
/// somebody else. It is one thing. Read from the whole answer, once the rules have judged it: no op is refused by this.
module RPGGen.Core.OneThing

open System.Text.RegularExpressions

let private matcher (pattern: string) =
    Regex(pattern, RegexOptions.IgnoreCase ||| RegexOptions.CultureInvariant ||| RegexOptions.Compiled)

/// What nobody has in their hands, though the answer says "carrying": it stays where it was made.
let private tooBig =
    matcher @"\b(gondola|boat|skiff|barge|ship|raft|dinghy|cart|wagon|carriage|fire|campfire|bonfire|brazier)$"

/// The words of a thing that has left somebody's hands.
let private outOfHands =
    matcher
        @"(?<!\b(nearly|almost)\s+)\b(drop(s|ped|ping)|(slip|fall)s? from|(slipped|fell) from|tumbl(es|ed|ing)|discarded|half-buried|atop|on the (ground|floor))\b"

let private sentences (text: string) = Regex.Split(text, @"(?<=[.!?”""])\s+")

/// The answer's own words have the thing out of their hands: "a clerk drops a ledger".
let private isLoose (beat: string) (spec: NewItem) =
    let word = (Slug.ofName spec.Name).Split '-' |> Array.last

    outOfHands.IsMatch spec.Description
    || sentences beat
       |> Array.exists (fun sentence ->
           Regex.IsMatch(sentence, $@"\b{Regex.Escape word}", RegexOptions.IgnoreCase)
           && outOfHands.IsMatch sentence)

/// The answer gives it to a hero: straight, or into a thing of theirs that can hold something. A weapon or armour holds nothing, so
/// "in Fenn's dagger" says only that the answer had no id for the one who has it.
let private toHero (start: World) (spec: NewItem) =
    let (Destination target) = spec.Destination

    let holdsNothing =
        start.Items.TryFind(ItemId target)
        |> Option.exists (fun item -> item.Kind.IsWeapon || item.Kind.IsArmor)

    not holdsNothing
    && Denials.holderOf start Set.empty target |> Option.exists (fun who -> List.contains who start.Party)

/// A name that is an id: "barnaby-rope". The Resolver writes so of what a new person carries (docs/design/one-thing.md).
let private idName = Regex(@"^[a-z0-9]+(-[a-z0-9]+)+$", RegexOptions.CultureInvariant)

let private small = set [ "of"; "the"; "a"; "an"; "and"; "in"; "with"; "to"; "for"; "on" ]

/// An id as a reader has it: "barnaby-rope" -> "Barnaby Rope", "healer-s-kit" -> "Healer's Kit". It gives the same id, so each rule that
/// looks a thing up by its name finds it as before.
let readable (name: string) =
    name.Split '-'
    |> Array.mapi (fun index word ->
        if index = 0 then $"{word[..0].ToUpperInvariant()}{word[1..]}"
        elif word = "s" then "'s"
        elif small.Contains word then $" {word}"
        else $" {word[..0].ToUpperInvariant()}{word[1..]}")
    |> String.concat ""

/// The words of a name without an article and the "s" of an owner.
let private wordsOf (name: string) =
    (Slug.ofName name).Split '-' |> Names.withoutArticles |> Seq.filter ((<>) "s") |> List.ofSeq

/// Does the id tell of the thing made under this name? All their words are equal, in order; an owner's "s" may turn them round:
/// "scout-rope" and "rope-scout" are the "Scout's Rope", and "lamp-oil" is no "Oil Lamp".
let private tellsOf (made: string) (id: string) =
    let hasOwner = (Slug.ofName made).Split '-' |> Array.contains "s"
    let made, id = wordsOf made, wordsOf id
    made = id || hasOwner && List.sort made = List.sort id

/// The things that an event speaks of, beside the one it makes and those that somebody wears, wields or takes up.
let private named (event: Event) : ItemId list =
    match event with
    | ItemCreated { Holder = InContainer box } -> [ box ]
    | ItemTransferred(id, InContainer box) -> [ id; box ]
    | ItemTransferred(id, _)
    | ItemDestroyed(id, _)
    | QuantitySet(id, _)
    | Unequipped(_, id)
    | TagSet(EntityRef.Item id, _)
    | TagRemoved(EntityRef.Item id, _)
    | DescriptionUpdated(EntityRef.Item id, _)
    | LookWritten(EntityRef.Item id, _, _)
    | DcSet { Against = Obstacle.Thing id }
    | DcsForgotten(Obstacle.Thing id) -> [ id ]
    | BroughtGiven(_, ids) -> ids
    | ShopSet(_, shop) -> shop.Goods
    | PromiseMade promise -> Option.toList promise.Item
    | _ -> []

/// What becomes of the items of one name: those made anew by the event's place in the list, None for one that goes.
type private Change = (int * Item option) list

/// `made`: the things of one name that the answer makes by themselves, each with its op; `copies`: the plain ones made in new
/// hands. Both with their events' positions.
let private changes
    (start: World)
    (beat: string)
    (made: (int * Item * NewItem) list)
    (copies: (int * Item) list)
    : Change =
    let pieces = made |> List.sumBy (fun (_, item, _) -> item.Quantity)

    // A crate that two men carry is one crate; a guard's halberd is one of many.
    let isOneEach = made |> List.exists (fun (_, item, _) -> item.Kind.IsWeapon || item.Kind.IsArmor)

    let gone = List.map (fun (index, _) -> index, None)

    if made.IsEmpty || copies.IsEmpty || made |> List.exists (fun (_, _, spec) -> toHero start spec) then
        []
    elif
        made
        |> List.forall (fun (_, item, spec) ->
            item.Holder.IsInLocation && (tooBig.IsMatch(item.Name.Trim()) || isLoose beat spec))
    then
        gone (if isOneEach then List.truncate pieces copies else copies)
    elif pieces <> copies.Length && pieces <> made.Length then
        // A pile of another size than the hands: some of it may lie there.
        []
    else
        let single =
            made
            |> List.collect (fun (index, item, _) -> List.replicate item.Quantity (index, { item with Quantity = 1 }))

        let paired = List.zip (List.truncate copies.Length single) (List.truncate single.Length copies)
        let told = paired |> List.map (fun ((_, item), _) -> item.Description)

        [ for (_, item), (index, copy) in paired do
              index,
              Some
                  { item with
                      Id = copy.Id
                      // The stat block's own gear stays what it is.
                      Kind = (if copy.Kind.IsGear then item.Kind else copy.Kind)
                      Holder = copy.Holder }
          // The same thing written once more goes too; one told otherwise is another.
          for index, item, _ in made do
              if List.contains item.Description told then
                  index, None
          if not isOneEach then
              yield! copies |> List.skip paired.Length |> gone ]

/// The page's events with each such thing made once, with the one who carries it: as the `CreateItem` tells it. It stays where it was
/// made, and in nobody's hands, when nobody could carry it or the answer itself says that it fell. Left alone: a thing that the answer gives a hero, a
/// pile of another size than the hands, and a name of which the one to go is spoken of by another event (handed over, broken, promised, with
/// something in it). `start`: the world before the ops; `beat`: the answer's own words; `refused`: the ops of it that
/// the rules did not take.
let settle (start: World) (beat: string) (ops: Op list) (refused: Op list) (events: Event list) : Event list =
    // One for one: of a person written twice, one stood.
    let ops =
        (ops, refused)
        ||> List.fold (fun left op ->
            match List.tryFindIndex ((=) op) left with
            | Some index -> List.removeAt index left
            | None -> left)

    let specs =
        ops
        |> List.choose (function
            | CreateItem spec when spec.Description.Trim() <> "" -> Some spec
            | _ -> None)

    let carrying =
        ops
        |> List.collect (function
            | CreateCharacter spec -> spec.Carrying
            | _ -> [])

    // "messenger-satchel" is the "Messenger's Satchel" that the answer makes too: it has that name. Not when more people carry
    // one than are made: two guards with a "guard-lantern" have one each. A thing made with the very name of the id comes first.
    let nameOf =
        [ for name, carriers in List.countBy id carrying do
              if idName.IsMatch name && not (specs |> List.exists (fun spec -> Names.isSameThing spec.Name name)) then
                  match specs |> List.filter (fun spec -> tellsOf spec.Name name) with
                  | spec :: _ as made when carriers <= List.sumBy _.Quantity made -> name, spec.Name
                  | _ -> () ]
        |> Map.ofList

    let events =
        events
        |> List.map (function
            | ItemCreated item when item.Description = "" && nameOf.ContainsKey item.Name ->
                ItemCreated { item with Name = nameOf[item.Name] }
            | event -> event)

    let spokenOf = events |> List.collect named |> Set.ofList

    // Somebody of the story who comes again has what they had: "messenger-satchel" is the Messenger's Satchel in their hands.
    let events =
        events
        |> List.filter (function
            | ItemCreated({ Holder = HeldBy who } as item) when idName.IsMatch item.Name && item.Description = "" ->
                spokenOf.Contains item.Id
                || not (World.itemsHeldBy who start |> List.exists (fun had -> tellsOf had.Name item.Name))
            | _ -> true)

    let carried = carrying @ (nameOf |> Map.toList |> List.map snd) |> List.map Names.thingKey |> Set.ofList

    let items =
        events
        |> List.indexed
        |> List.choose (function
            | index, ItemCreated item when carried.Contains(Names.thingKey item.Name) -> Some(index, item)
            | _ -> None)

    let specOf (item: Item) =
        specs |> List.tryFind (fun spec -> spec.Name = item.Name && spec.Description = item.Description)

    // What a commoner took up as their own (#442), and what somebody wears or wields, keeps its id and is never taken from them.
    let inUse =
        events
        |> List.choose (function
            | TookUp(_, OwnThing.Thing id)
            | Equipped(_, id) -> Some id
            | _ -> None)
        |> Set.ofList

    let changed =
        items
        |> List.groupBy (snd >> _.Name >> Names.thingKey)
        |> List.collect (fun (_, group) ->
            let made =
                group
                |> List.choose (fun (index, item) -> specOf item |> Option.map (fun spec -> index, item, spec))

            let copies =
                group
                |> List.filter (fun (_, item) ->
                    item.Description = ""
                    && match item.Holder with
                       | HeldBy who -> not (List.contains who start.Party)
                       | _ -> false)

            let found = changes start beat made copies

            let isNeeded =
                group
                |> List.exists (fun (index, item) -> spokenOf.Contains item.Id && List.contains (index, None) found)

            if isNeeded then [] else found)
        |> List.filter (fun (index, change) ->
            match events[index], change with
            | ItemCreated item, None -> not (inUse.Contains item.Id)
            | _ -> true)
        |> Map.ofList

    events
    |> List.indexed
    |> List.choose (fun (index, event) ->
        match changed.TryFind index with
        | Some change -> change |> Option.map ItemCreated
        | None -> Some event)
    |> List.map (function
        | ItemCreated item when idName.IsMatch item.Name -> ItemCreated { item with Name = readable item.Name }
        | event -> event)
