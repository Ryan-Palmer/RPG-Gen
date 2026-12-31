/// A part of a pile (#582, docs/design/one-of-many.md): "I give Mira one of my daggers". `TransferItem` and `DestroyItem` have no number,
/// so either takes the whole pile. How many the page means is asked (Engine `ManyStep`), and the pile is divided here, in the
/// answer's events, once the rules have judged it.
module RPGGen.Core.OneOfMany

open System.Text.RegularExpressions
open FsToolkit.ErrorHandling

/// How many of the pile go.
[<RequireQualifiedAccess>]
type Count =
    | Some of int
    | All
    /// A part of it, and nobody says how many.
    | NotSaid

/// What one op of the answer takes of a pile.
type Part = { Op: Op; Pieces: int }

let private numbers = Regex($@"(?<![\w-]){Text.number}(?![\w-])", RegexOptions.IgnoreCase)
let private others = Regex(@"\b(the rest|the others?|remaining)\b", RegexOptions.IgnoreCase)
let private pair = Regex(@"\b(couple|pair|both)\b", RegexOptions.IgnoreCase)

/// The answers the question lists: one, each other number that the words name below the pile's, the whole, a part with no
/// number.
let counts (item: Item) (words: string) : Count list =
    let named =
        [ for found in numbers.Matches words do
              yield! Text.numberOf found.Value |> Option.toList
          if pair.IsMatch words then
              2 ]

    [ for number in 1 :: named |> List.distinct |> List.sort do
          if number >= 1 && number < item.Quantity then
              Count.Some number
      Count.All
      Count.NotSaid ]

/// The hero's pile that the op takes whole. Not one that stays with them ("I draw one of my daggers"), not one with something
/// in it, nor armour, whose Armour Class was settled for the whole.
let asked (world: World) (op: Op) : Item option =
    match op with
    | TransferItem(id, _)
    | DestroyItem(id, _) ->
        world.Items.TryFind id
        |> Option.filter (fun item ->
            item.Quantity > 1
            && not item.Kind.IsArmor
            && (match item.Holder with
                | HeldBy who -> List.contains who world.Party
                | _ -> false)
            && (match op, item.Holder with
                | TransferItem(_, Destination toward), HeldBy who -> toward <> Id.character who
                | _ -> true)
            && world.Items.Values |> Seq.forall (fun other -> other.Holder <> InContainer id))
    | _ -> None

/// The share of the odds an answer needs, in each order it is listed in.
let private least = 0.9

/// How many the question found to go; None: the whole pile goes, as the op says. Each order: the answers as listed, lettered from A,
/// and the odds of the letters.
let pieces (orders: (Count list * Map<string, float> option) list) : int option =
    orders
    |> List.traverseOptionM (fun (listed, odds) ->
        let letters = Creatures.letters listed.Length

        Odds.verdict least letters [ odds ]
        |> Option.map (fun letter -> listed[List.findIndex ((=) letter) letters]))
    |> Option.map List.distinct
    |> Option.bind (function
        | [ Count.Some number ] -> Some number
        | _ -> None)

/// The world as a price is counted in: of each pile that the parts hand over, only the pieces that go.
let pricedIn (parts: Part list) (world: World) : World =
    let goes (items: Map<ItemId, Item>) part =
        match part.Op with
        | TransferItem(id, _) when items.ContainsKey id ->
            items.Add(
                id,
                { items[id] with
                    Quantity = part.Pieces }
            )
        | _ -> items

    { world with
        Items = parts |> List.fold goes world.Items }

/// The companions who brought the thing.
let private ownersOf (world: World) id =
    world.Characters.Values
    |> Seq.filter (_.Brought >> Option.exists (Set.contains id))
    |> Seq.map _.Id
    |> Seq.toList

/// The event is what the op did.
let private isOf (part: Part) event =
    match part.Op, event with
    | TransferItem(id, Destination toward), ItemTransferred(moved, holder) ->
        id = moved
        && (match holder with
            | HeldBy who -> Id.character who = toward
            | InContainer box -> Id.item box = toward
            | InLocation _ -> true)
    | DestroyItem(id, _), ItemDestroyed(gone, _) -> id = gone
    | _ -> false

/// A pile that was divided on this page: its parts, what stays (None: nothing is left) and the part that moved last.
type private Divided =
    { Giver: CharacterId option
      Parts: ItemId list
      Rest: ItemId option
      Last: ItemId }

/// The answer's events with only that many of each pile gone. What goes first keeps the pile's id; what stays is a new thing where the
/// pile was, in the same hand. The rules judged the later ops as if the whole pile had moved, so each is followed here by who has what: a
/// person who has a part means that part ("and she readies it", "and puts it in her pack"), one handed back is the part that moved last,
/// and somebody new has theirs from what stayed. `start`: the world before the events. An op that the rules refused has no
/// event, so its part is left out.
let divide (start: World) (parts: Part list) (events: Event list) : Event list =
    // Nor an id that a later event of the answer makes.
    let made =
        events
        |> List.choose (function
            | ItemCreated item -> Some(Id.item item.Id)
            | CharacterCreated person -> Some(Id.character person.Id)
            | LocationCreated place -> Some(Id.location place.Id)
            | _ -> None)
        |> Set.ofList

    let keeperAt (world: World) toward =
        match toward with
        | HeldBy who -> Some who
        | InContainer box -> world.Items.TryFind box |> Option.bind (World.keeperOf world)
        | InLocation _ -> None

    let holdersOf (world: World) id =
        world.Characters.Values |> Seq.filter _.Equipped.Contains(id) |> Seq.map _.Id |> Seq.toList

    /// So many of the pile `id` for the event that takes it: the events before it, and what stays.
    let cut (world: World) id pieces =
        let pile = world.Items[id]

        if pieces >= pile.Quantity then
            [], None
        else
            let rest =
                { pile with
                    Id =
                        ItemId(
                            Slug.unique (fun id -> made.Contains id || World.idTaken world id) (Slug.ofName pile.Name)
                        )
                    Quantity = pile.Quantity - pieces }

            let ready =
                (holdersOf start id @ holdersOf world id)
                |> List.distinct
                |> List.filter (fun who -> pile.Holder = HeldBy who)

            [ QuantitySet(id, pieces)
              ItemCreated rest
              for who in ready do
                  Equipped(who, rest.Id)
              for owner in ownersOf world id do
                  BroughtToo(owner, rest.Id) ],
            Some rest.Id

    /// The part that a transfer of a divided pile means, None when it comes from what stayed.
    let meant (world: World) (divided: Divided) toward =
        let keeper = keeperAt world toward

        if keeper.IsSome && keeper = divided.Giver then
            // "And the rest in my own pack"; into the hand, it is handed back.
            if toward.IsInContainer && divided.Rest.IsSome then None else Some divided.Last
        else
            keeper
            |> Option.bind (fun who ->
                divided.Parts |> List.tryFind (fun id -> World.keeperOf world world.Items[id] = Some who))

    /// What a later op uses up is what stayed, when it says so or the giver is the one who uses it: "I give Bram a potion and drink one
    /// myself". Else it is the part that moved last: "and she drinks it".
    let isHealed who =
        events
        |> List.exists (function
            | Healed(patient, _, _) -> patient = who
            | _ -> false)

    let isNamed (world: World) (reason: string) who =
        Cues.namesSomeone world.Characters[who].Name (Id.character who) reason

    let isUser (world: World) (reason: string) who = isHealed who || isNamed world reason who

    let isFromRest (world: World) (divided: Divided) (reason: string) =
        let isUser = isUser world reason
        let keeper = World.keeperOf world world.Items[divided.Last]

        divided.Rest.IsSome
        && (others.IsMatch reason
            || (divided.Giver |> Option.exists isUser && not (keeper |> Option.exists isUser)))

    /// How many of them are used up when no number was clear: of healing potions one for one who is healed, else all.
    let used (world: World) id (reason: string) part =
        let isDrunk =
            (Potions.healing world.Items[id]).IsSome
            && not (others.IsMatch reason)
            && World.keeperOf world world.Items[id] |> Option.exists isHealed

        part |> Option.orElse (if isDrunk then Some 1 else None)

    let use' (world: World) id reason =
        [ for who in holdersOf world id do
              Unequipped(who, id)
          ItemDestroyed(id, reason) ]

    let move (world: World) id toward =
        [ for who in holdersOf world id do
              if keeperAt world toward <> Some who then
                  Unequipped(who, id)
          ItemTransferred(id, toward) ]

    let step (world: World, left: Part list, piles: Map<ItemId, Divided>, told) event =
        let part, left =
            match left |> List.tryFindIndex (fun part -> isOf part event) with
            | Some index -> Some left[index].Pieces, List.removeAt index left
            | None -> None, left

        let taken, piles =
            match event with
            | ItemTransferred(id, toward) when piles.ContainsKey id ->
                let divided = piles[id]

                match meant world divided toward, divided.Rest with
                | Some given, _ ->
                    // "I give Bram three torches and he puts one in his pack."
                    let before, stays = part |> Option.map (cut world given) |> Option.defaultValue ([], None)

                    before @ move world given toward,
                    piles.Add(
                        id,
                        { divided with
                            Parts = divided.Parts @ Option.toList stays
                            Last = given }
                    )
                | None, Some rest ->
                    let before, again = part |> Option.map (cut world rest) |> Option.defaultValue ([], None)

                    before @ move world rest toward,
                    piles.Add(
                        id,
                        { divided with
                            Parts = rest :: divided.Parts
                            Rest = again
                            Last = rest }
                    )
                | None, None -> move world divided.Last toward, piles
            // It follows a move that went another way here.
            | Unequipped(_, id) when piles.ContainsKey id -> [], piles
            | Equipped(who, id) when piles.ContainsKey id ->
                piles[id].Parts
                |> List.tryFind (fun part -> world.Items[part].Holder = HeldBy who)
                |> Option.map (fun part -> Equipped(who, part))
                |> Option.toList,
                piles
            | ItemDestroyed(id, reason) when piles.ContainsKey id ->
                let divided = piles[id]

                match divided.Rest with
                | Some rest when isFromRest world divided reason ->
                    let before, again =
                        used world rest reason part |> Option.map (cut world rest) |> Option.defaultValue ([], None)

                    before @ use' world rest reason, piles.Add(id, { divided with Rest = again })
                | _ ->
                    // The part of the one whom the reason names, else of one who is healed, else the last that moved.
                    let theirs =
                        let ofOne isOne =
                            divided.Parts
                            |> List.tryFind (fun id ->
                                not (world.Items[id].Tags.Contains "destroyed")
                                && World.keeperOf world world.Items[id] |> Option.exists isOne)

                        ofOne (isNamed world reason)
                        |> Option.orElseWith (fun () -> ofOne isHealed)
                        |> Option.defaultValue divided.Last

                    // "And he eats one": the others of his part stay his.
                    let before, stays =
                        used world theirs reason part |> Option.map (cut world theirs) |> Option.defaultValue ([], None)

                    before @ use' world theirs reason,
                    piles.Add(
                        id,
                        { divided with
                            Parts = divided.Parts @ Option.toList stays
                            Last = stays |> Option.defaultValue divided.Last }
                    )
            | ItemTransferred(id, _)
            | ItemDestroyed(id, _) when part.IsSome ->
                let before, rest = cut world id part.Value

                before @ [ event ],
                match rest with
                | None -> piles
                | Some _ ->
                    piles.Add(
                        id,
                        { Giver = World.keeperOf world world.Items[id]
                          Parts = [ id ]
                          Rest = rest
                          Last = id }
                    )
            | _ -> [ event ], piles

        (Evolve.fold world taken, left, piles, told @ taken)

    if parts.IsEmpty then
        events
    else
        // In a fight a weapon is laid down before it leaves the hand, so that the log knows whether it was ready (#535).
        let world, _, piles, divided = events |> List.fold step (start, parts, Map.empty, [])

        divided
        @ [ for id in piles.Keys do
                for who in holdersOf world id do
                    if world.Items[id].Holder <> HeldBy who then
                        Unequipped(who, id) ]

/// The answer's events, and each thing that they put in a hero's hands back in the pile like it there, so that a lent piece does
/// not lie beside the rest for good: a merchant buys arrows by the twenty. Not two single things (two daggers for two hands), one that is
/// ready to use, that somebody else brought, that is promised, or that has something in it.
let join (start: World) (events: Event list) : Event list =
    let isFree (world: World) (piece: Item) =
        not (world.Characters.Values |> Seq.exists _.Equipped.Contains(piece.Id))
        && world.Promises |> List.forall (fun promise -> promise.Item <> Some piece.Id)
        && world.Items.Values |> Seq.forall (fun other -> other.Holder <> InContainer piece.Id)

    let isLike (pile: Item) (piece: Item) =
        let likeness (item: Item) = item.Name, item.Kind, item.Description, item.Holder, item.Tags
        likeness pile = likeness piece

    let pileOf (world: World) (piece: Item) =
        world.Items.Values
        |> Seq.tryFind (fun pile ->
            pile.Id <> piece.Id
            && isLike pile piece
            && pile.Quantity + piece.Quantity > 2
            && not piece.Kind.IsArmor
            && ownersOf world pile.Id = ownersOf world piece.Id)

    let step world id =
        let isHeros (piece: Item) =
            match piece.Holder with
            | HeldBy who -> List.contains who world.Party && not (piece.Tags.Contains "destroyed")
            | _ -> false

        let back =
            world.Items.TryFind id
            |> Option.filter (fun piece -> isHeros piece && isFree world piece)
            |> Option.bind (fun piece -> pileOf world piece |> Option.map (fun pile -> piece, pile))
            |> Option.map (fun (piece, pile) ->
                [ QuantitySet(pile.Id, pile.Quantity + piece.Quantity); ItemDestroyed(piece.Id, Lookup.joined) ])
            |> Option.defaultValue []

        back, Evolve.fold world back

    let moved =
        events
        |> List.choose (function
            | ItemTransferred(id, HeldBy _) -> Some id
            | _ -> None)
        |> List.distinct

    events @ (moved |> List.mapFold step (Evolve.fold start events) |> fst |> List.concat)
