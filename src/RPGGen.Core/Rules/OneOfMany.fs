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

/// The answer's events with only that many of each pile gone. What goes keeps the pile's id, for the answer's later ops mean it ("and she
/// readies it"); what stays is a new thing beside where the pile was, in the same hand. A pile that goes to somebody and then to another
/// is shared out: the second has it from what stayed. `start`: the world before the events. An op that the rules refused has no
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

    let step (world: World, left: Part list, stayed: Map<ItemId, ItemId>, divided) event =
        let part, left =
            match left |> List.tryFindIndex (fun part -> isOf part event) with
            | Some index -> Some left[index].Pieces, List.removeAt index left
            | None -> None, left

        let taken, stayed =
            match event with
            // Whoever has it puts it in their own pack: the same piece.
            | ItemTransferred(id, toward) when
                stayed.ContainsKey id
                && keeperAt world toward = World.keeperOf world world.Items[id]
                && (keeperAt world toward).IsSome
                ->
                [ event ], stayed
            | ItemTransferred(id, toward) when stayed.ContainsKey id && world.Items[id].Holder <> toward ->
                let rest = stayed[id]
                let before, again = part |> Option.map (cut world rest) |> Option.defaultValue ([], None)

                before
                @ [ for who in holdersOf world rest do
                        Unequipped(who, rest)
                    ItemTransferred(rest, toward) ],
                (match again with
                 | Some again -> stayed.Add(id, again)
                 | None -> stayed.Remove id)
            | ItemTransferred(id, _)
            | ItemDestroyed(id, _) when part.IsSome ->
                let before, rest = cut world id part.Value
                before @ [ event ], rest |> Option.fold (fun stayed rest -> stayed.Add(id, rest)) stayed
            | _ -> [ event ], stayed

        (Evolve.fold world taken, left, stayed, divided @ taken)

    if parts.IsEmpty then
        events
    else
        let _, _, _, divided = events |> List.fold step (start, parts, Map.empty, [])
        divided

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
