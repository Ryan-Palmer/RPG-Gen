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

/// The hero's pile that the op takes whole. Not one with something in it, nor armour, whose Armour Class was settled for the whole.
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

/// The answer's events with only that many of each pile gone. The rest stays where the pile was, and in the hand that held it.
/// `start`: the world before them. An op that the rules refused has no event, so its part is left out.
let divide (start: World) (parts: Part list) (events: Event list) : Event list =
    let step (world: World, left: Part list, divided) event =
        let found =
            left
            |> List.tryFindIndex (fun part -> isOf part event)
            |> Option.map (fun index -> left[index], List.removeAt index left)

        let events, left =
            match found, event with
            | Some(part, left), (ItemTransferred(id, _) | ItemDestroyed(id, _)) when
                part.Pieces < world.Items[id].Quantity
                ->
                let pile = world.Items[id]

                [ QuantitySet(id, pile.Quantity - part.Pieces)
                  match event with
                  | ItemTransferred(_, toward) ->
                      ItemCreated
                          { pile with
                              Id = ItemId(Slug.unique (World.idTaken world) (Slug.ofName pile.Name))
                              Holder = toward
                              Quantity = part.Pieces }
                  | _ -> () ],
                left
            | Some(_, left), _ -> [ event ], left
            | None, _ -> [ event ], left

        (Evolve.fold world events, left, divided @ events)

    if parts.IsEmpty then
        events
    else
        let after, _, divided = events |> List.fold step (start, parts, [])

        // Decide took the whole pile out of the hand.
        let isStillHeld who id =
            start.Items.TryFind id
            |> Option.exists (fun pile -> pile.Holder = HeldBy who && after.Items[id].Holder = pile.Holder)
            && divided
               |> List.exists (function
                   | QuantitySet(item, _) -> item = id
                   | _ -> false)

        divided
        |> List.filter (function
            | Unequipped(who, id) -> not (isStillHeld who id)
            | _ -> true)
