/// A thing the player picks up or puts down while the answer has no op for it (#455, #450,
/// docs/design/picked-up-put-down.md): "I pick up the ledger to read it", "I drop my shield". A closed question
/// (PlacedPrompts, two option orders) asks where the thing is when the page is over. Which things are asked about, and
/// what the odds make of them, are here.
module RPGGen.Core.Placed

open System.Text.RegularExpressions
open FsToolkit.ErrorHandling

/// Where the thing is: an answer of the question.
type Spot =
    | With of CharacterId
    /// No hero holds it: it lies in the place, or sank or fell out of reach there.
    | Lies
    /// Somebody else has it, it is used up, or the text does not say. Changes nothing.
    | Unsaid

/// The most things asked about after one answer.
let mostAsked = 3

/// Words of letting go. Its own list: `LetGo`'s asks another thing (may this op stand?) and is frozen (#284).
let private lettingGo =
    Regex(
        @"\b(?:put\w*|set(?:s|ting)?|lay\w*|leav\w*|drop\w*|plac\w*|hid(?:e|es|ing)|bur(?:y|ies|ying)|prop\w*|lean\w*|stash\w*"
        + @"|discard\w*|abandon\w*|let(?:s|ting)? go|releas\w*|toss\w*|throw\w*|hurl\w*|fling\w*|hang\w*|wedg\w*|plant\w*"
        + @"|stick\w*|dump\w*|chuck\w*|slid\w*|stand\w*)\b",
        RegexOptions.IgnoreCase ||| RegexOptions.CultureInvariant
    )

/// Is the thing named beside a word of letting go, in one part of a sentence?
let private letGoOf (texts: string list) (item: Item) =
    texts
    |> List.exists (fun text ->
        Regex.Split(text, @"[.;!?]|, while\b|\bwhile\b")
        |> Array.exists (fun part -> lettingGo.IsMatch part && Cues.namesThing part item))

let private live (item: Item) = not (item.Tags.Contains "destroyed" || item.Tags.Contains "hidden")

/// The answer moves or ends this thing, or another of a like name that may be meant. One it only makes settles nothing: it is
/// often a copy of the thing itself (`withoutCopy`).
let private settled (world: World) (ops: Op list) (item: Item) =
    ops
    |> List.exists (fun op ->
        match op with
        | TransferItem(moved, _)
        | DestroyItem(moved, _) ->
            moved = item.Id
            || world.Items.TryFind moved |> Option.exists (fun other -> Cues.namesThing (Cues.ownName other) item)
        | _ -> false)

/// The things to ask about: one lying where the party stands that the player's words name, and a member's own beside a
/// word of letting go. None whose act the page refused, and none the answer speaks of.
let asked (world: World) (actions: PlannedAction list) (input: string) (ops: Op list) : Item list =
    let refused, acts = actions |> List.partition _.Kind.IsImpossible
    let texts = input :: (acts |> List.map _.Intent)

    let lying =
        world.Items.Values
        |> Seq.filter (fun item -> item.Holder = InLocation world.PartyLocation && Cues.namesThing input item)
        |> List.ofSeq

    let held =
        Handed.members world
        |> List.collect (fun hero -> World.itemsHeldBy hero.Id world |> List.ofSeq)
        |> List.filter (letGoOf texts)

    lying @ held
    |> List.filter (fun item ->
        live item
        && not (settled world ops item)
        && not (refused |> List.exists (fun action -> Cues.namesThing action.Intent item)))
    |> List.truncate mostAsked

/// The question's answers.
let spots (world: World) : Spot list = (Handed.members world |> List.map (_.Id >> With)) @ [ Lies; Unsaid ]

/// The least share of the odds that moves a thing, in every order.
let private least = 0.9

let private now (item: Item) =
    match item.Holder with
    | HeldBy who -> With who
    | _ -> Lies

/// Where the thing goes; None: it stays. Each order: the answers as listed, lettered from A, and the odds of the letters.
let moved (item: Item) (orders: (Spot list * Map<string, float> option) list) : Spot option =
    orders
    |> List.traverseOptionM (fun (listed, odds) ->
        let letters = Creatures.letters listed.Length

        Odds.verdict least letters [ odds ]
        |> Option.map (fun letter -> listed[List.findIndex ((=) letter) letters]))
    |> Option.map List.distinct
    |> Option.bind (function
        | [ spot ] when spot <> Unsaid && spot <> now item -> Some spot
        | _ -> None)

/// The ops for a move. A shield taken up is worn again when the hero has none on: `TransferItem` only takes it off.
let ops (world: World) (item: Item) (spot: Spot) : Op list =
    match spot with
    | Unsaid -> []
    // By its id: the answer may move the party on.
    | Lies -> [ TransferItem(item.Id, Destination(Id.location world.PartyLocation)) ]
    | With who ->
        let wearsNone =
            world.Characters.TryFind who
            |> Option.exists (fun hero ->
                Sheet.equippedItems world hero
                |> List.forall (function
                    | Sheet.ShieldItem _ -> false
                    | _ -> true))

        [ TransferItem(item.Id, Destination(Id.character who))
          match item with
          | Sheet.ShieldItem _ when wearsNone -> Equip(who, item.Id)
          | _ -> () ]

/// The answer without the copy of a hero's thing that now lies there: "Pip's Longbow", made under the rubble where he hid his
/// longbow. What the answer notes of the copy goes with it. A copy of a thing taken up is `FoundTwice`'s.
let withoutCopy (world: World) (item: Item) (spot: Spot) (ops: Op list) : Op list =
    let copy =
        ops
        |> List.tryPick (fun op ->
            match op with
            | CreateItem spec when
                spot = Lies
                && spec.Quantity = item.Quantity
                && FoundTwice.alike (Cues.ownName item) spec.Name
                && (Denials.atTheirFeet world spec.Destination || spec.Destination = Destination(Id.item item.Id))
                ->
                Some(op, Item(ItemId(Slug.ofName spec.Name)))
            | _ -> None)

    match copy with
    | None -> ops
    | Some(made, target) ->
        ops
        |> List.filter (fun op ->
            match op with
            | SetTag(noted, _)
            | UpdateDescription(noted, _) -> noted <> target || target = Item item.Id
            | _ -> op <> made)
