/// A thing lying at the party's feet that the plan has a hero lift while the answer has no op for it (#450, #455,
/// docs/design/picked-up-put-down.md): "I pick up the ledger to read it". A closed question (PickedUpPrompts, two option orders)
/// asks where the thing is when the page is over. Which things are asked about, and what the odds make of them, are here.
module RPGGen.Core.PickedUp

open FsToolkit.ErrorHandling

/// Where the thing is: an answer of the question.
type Spot =
    | With of CharacterId
    /// No hero has it.
    | Lies
    /// Whose it is has it, or took it back. It stays where it is, as with the next.
    | Another
    /// The text does not say.
    | Unsaid

/// The most things asked about after one answer.
let mostAsked = 3

/// The answer deals with this thing, or with one of a like name that may be meant: it moves or ends it, or gives a member
/// one that it makes (a double is `FoundTwice`'s).
let private settled (world: World) (ops: Op list) (item: Item) =
    let isAlike name = Cues.namesThing name item

    ops
    |> List.exists (fun op ->
        match op with
        | TransferItem(moved, _)
        | DestroyItem(moved, _) ->
            moved = item.Id || world.Items.TryFind moved |> Option.exists (Cues.ownName >> isAlike)
        | CreateItem spec ->
            let (Destination target) = spec.Destination
            List.contains (CharacterId target) world.Party && isAlike spec.Name
        | _ -> false)

/// Another thing of the same kind lies here or is with a hero: "the parchment" may be that one.
let private isOneOfSeveral (world: World) (item: Item) =
    let kind thing = Cues.ownName thing |> Cues.namingWords |> List.tryLast |> Option.map _.ToLowerInvariant()

    world.Items.Values
    |> Seq.exists (fun other ->
        other.Id <> item.Id
        && kind other = kind item
        && not (other.Tags.Contains "destroyed")
        && (match other.Holder with
            | HeldBy who -> List.contains who world.Party
            | holder -> holder = item.Holder))

/// The hero has the thing.
let take (who: CharacterId) (item: Item) = TransferItem(item.Id, Destination(Id.character who))

/// The things to ask about: those lying where the party stands that the player's words name. None whose act the page
/// refused, none the answer deals with, no pile and none of several alike (another may be meant), no thrown weapon that comes back by itself, and none the
/// rules keep there (`isAllowed`). None at all when coin changes hands: a take would be read as a part of that deal, and
/// the coin may be the thing itself.
let asked (isAllowed: Op -> bool) (world: World) (actions: PlannedAction list) (input: string) (ops: Op list) =
    let refused = actions |> List.filter _.Kind.IsImpossible
    let isDeal = ops |> List.exists (fun op -> op.IsChangeGold || op.IsPayPromise)

    world.Items.Values
    |> Seq.filter (fun item ->
        not isDeal
        && item.Holder = InLocation world.PartyLocation
        && item.Quantity = 1
        && not (isOneOfSeveral world item)
        && not (world.Lying.TryFind item.Id |> Option.exists _.IsThrown)
        && not (item.Tags.Contains "destroyed" || item.Tags.Contains "hidden")
        && Cues.namesThing input item
        && not (refused |> List.exists (fun action -> Cues.namesThing action.Intent item))
        && not (settled world ops item)
        && world.Party |> List.tryHead |> Option.exists (fun who -> isAllowed (take who item)))
    |> Seq.truncate mostAsked
    |> List.ofSeq

/// The question's answers: each hero who is here, then nobody.
let spots (world: World) : Spot list =
    (Handed.members world
     |> List.filter (fun hero -> hero.Location = world.PartyLocation)
     |> List.map (_.Id >> With))
    @ [ Lies; Another; Unsaid ]

/// The least share of the odds that gives a hero the thing, in every order.
let private least = 0.9

/// The hero who has the thing now; None: it stays. Each order: the answers as listed, lettered from A, and the odds of the
/// letters.
let taker (orders: (Spot list * Map<string, float> option) list) : CharacterId option =
    orders
    |> List.traverseOptionM (fun (listed, odds) ->
        let letters = Creatures.letters listed.Length

        Odds.verdict least letters [ odds ]
        |> Option.map (fun letter -> listed[List.findIndex ((=) letter) letters]))
    |> Option.map List.distinct
    |> Option.bind (function
        | [ With who ] -> Some who
        | _ -> None)
