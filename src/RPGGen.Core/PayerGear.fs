/// The payer's gear goes along with the payment (#280, docs/design/payer-gear.md): beside an honest payment the Resolver
/// sometimes hands over a thing of the payer's that nobody offered. A side question (QuestionPrompts.gearQuestion: HAND,
/// KEEP or UNCLEAR, from the player's words, two option orders) asks about each such thing, and a clear KEEP drops the
/// handover.
module RPGGen.Core.PayerGear

/// A member's own thing that goes to somebody else.
type Handover =
    { Item: Item
      Giver: Character
      Taker: Character }

/// The handover to ask about in this op of an answer: a member's own thing going to somebody else (a friend too: a holy symbol went
/// to the dog with the purse, #601), when the answer charges that member and the player's words do not name the thing. A named
/// thing is given or sold (#274).
let asked (world: World) (input: string) (ops: Op list) (op: Op) : Handover option =
    let holderOf target = Denials.holderOf world Set.empty target |> Option.bind world.Characters.TryFind

    let inParty (character: Character) = List.contains character.Id world.Party

    let charged (character: Character) = ops |> List.exists (fun op -> Op.payer op = Some character.Id)

    match op with
    | TransferItem(id, Destination target) ->
        match world.Items.TryFind id, holderOf (Id.item id), holderOf target with
        | Some item, Some giver, Some taker when
            inParty giver && taker.Id <> giver.Id && charged giver && not (Cues.namesThing input item)
            ->
            Some
                { Item = item
                  Giver = giver
                  Taker = taker }
        | _ -> None
    | _ -> None

/// A hero's own thing that the words do not name and that goes to somebody: out of the party in an answer that pays for it, or, worn or in
/// hand, to anybody (#601). `Past`: where it is from, by the log. `IsWorn`: worn or in hand.
type Past =
    /// Theirs as the story began.
    | OwnAlways
    /// Who or what place had it last before the party did.
    | WonFrom of string
    /// It came later, and the log does not say from whom.
    | CameLater

type Sold =
    {
        Handover: Handover
        Past: Past
        IsWorn: bool
        /// It goes unless KEEP is clear, whatever it is: kept back on a doubt, it would cost somebody else more. A friend gets it, something
        /// comes for it, or it may be what a quest asked for.
        IsOwed: bool
    }

let private pastOf (world: World) (pages: Page list) (id: ItemId) =
    let wasTheirs =
        pages
        |> List.tryHead
        |> Option.exists (
            Evolve.pageEvents
            >> List.exists (function
                | ItemCreated { Id = made; Holder = HeldBy who } -> made = id && List.contains who world.Party
                | _ -> false)
        )

    pages
    |> List.collect Evolve.pageEvents
    |> List.choose (function
        | ItemCreated item when item.Id = id -> Some item.Holder
        | ItemTransferred(moved, holder) when moved = id -> Some holder
        | _ -> None)
    |> List.choose (function
        | HeldBy who when not (List.contains who world.Party) -> Some(World.characterName world who)
        | InLocation place -> world.Locations.TryFind place |> Option.map _.Name
        | _ -> None)
    |> List.tryLast
    |> Option.map WonFrom
    |> Option.defaultValue (if wasTheirs then OwnAlways else CameLater)

/// What an open quest asks for: handing it over is a delivery.
let isAwaited (world: World) (id: ItemId) =
    world.Items.TryFind id
    |> Option.exists (fun item ->
        world.Quests.Values
        |> Seq.exists (fun quest -> quest.Status = Active && Cues.namesThing quest.Goal item))

/// Does a thing come to a hero in this answer? Coins made as a thing are pay.
let comes (world: World) (ops: Op list) =
    ops
    |> List.exists (function
        | CreateItem spec ->
            spec.Category <> ItemCategory.Treasure && (TypedDeal.memberAt world spec.Destination).IsSome
        | TransferItem(id, toward) ->
            (TypedDeal.memberAt world toward).IsSome
            && world.Items.TryFind id |> Option.exists (Rulings.isHeldByParty world >> not)
        | _ -> false)

/// The sale to ask about in this op of an answer.
let sold (world: World) (pages: Page list) (input: string) (ops: Op list) (op: Op) : Sold option =
    let isMember who = List.contains who world.Party

    // A member is paid or promised pay, or the taker's coin moves: a sale is sometimes written backwards (#601, the mule).
    let isPaidBy (taker: CharacterId) =
        ops
        |> List.exists (function
            | ChangeGold(who, gold) -> gold > 0 && isMember who || gold <> 0 && who = taker
            | PayPromise(promise, _, _, _)
            | KeepPromise(promise, _, _) ->
                Promises.opened world |> List.exists (fun one -> one.Id = promise && one.From = taker)
            | PromiseReward _ -> true
            | _ -> false)

    // The answer may leave the pay out: a lantern went with the breastplate and the cask.
    let goesWithOthers (taker: CharacterId) =
        ops
        |> List.exists (fun other ->
            match other with
            | TransferItem(id, Destination target) when other <> op ->
                match world.Items.TryFind id with
                | Some({ Holder = HeldBy owner } as item) ->
                    isMember owner
                    && Denials.holderOf world Set.empty target = Some taker
                    && not (Cues.namesThing input item)
                | _ -> false
            | _ -> false)

    match op with
    | TransferItem(id, Destination target) when not (isAwaited world id) ->
        match
            world.Items.TryFind id, Denials.holderOf world Set.empty target |> Option.bind world.Characters.TryFind
        with
        | Some({ Holder = HeldBy owner } as item), Some taker when
            isMember owner
            && taker.Id <> owner
            // A foe who strips the fallen buys nothing, and a friend may take what the dead leave.
            && taker.Attitude <> Hostile
            && world.Characters[owner].Life <> Dead
            && (world.Characters[owner].Equipped.Contains id
                || not (isMember taker.Id) && (isPaidBy taker.Id || goesWithOthers taker.Id))
            && not (Cues.namesThing input item)
            ->
            let giver = world.Characters[owner]

            Some
                { Handover =
                    { Item = item
                      Giver = giver
                      Taker = taker }
                  Past = pastOf world pages id
                  IsWorn = giver.Equipped.Contains id
                  IsOwed = isMember taker.Id || comes world ops }
        | _ -> None
    | _ -> None

/// UNCLEAR leaves the handover in the answer, as HAND does. HAND and KEEP are each one token of Gemma's; GIVES and KEEPS
/// begin with a lone letter, which the odds do not read (Llm.parseOdds).
let answers = [ "HAND"; "KEEP"; "UNCLEAR" ]

/// The sale rule's: a lost gift costs more than a missed stray.
let private threshold = Sales.threshold

/// HAND for a hero's own thing in a sale (#601): "strips off his plate and sells it" has 0.83, "all our weapons" 0.73 for a breastplate.
let private handed = 0.8

/// KEEP in every order, by at least the threshold. Missing odds are no answer.
let isKept (odds: Map<string, float> option list) = Odds.allAtLeast threshold answers "KEEP" odds

/// A sale's thing that nobody named (#601): one in use, or a hero's own since before the story, stays unless HAND is clear in every order.
/// Of what is owed, and of loot, the KEEP must be clear, as for a payer's gear. Missing odds are no answer.
let staysInSale (sold: Sold) (odds: Map<string, float> option list) =
    if not sold.IsOwed && (sold.IsWorn || sold.Past = OwnAlways) then
        (Odds.sharesInEveryOrder answers odds).IsSome && not (Odds.allAtLeast handed answers "HAND" odds)
    else
        isKept odds

/// What the page is told of the things that stay: its beat may have them gone.
let told (world: World) (strays: Op list) : string =
    strays
    |> List.choose (function
        | TransferItem(id, _) ->
            match world.Items.TryFind id with
            | Some { Name = name; Holder = HeldBy who } -> Some(World.characterName world who, name)
            | _ -> None
        | _ -> None)
    |> List.distinct
    |> List.map (fun (who, name) -> $"{who} still has the {name}.")
    |> String.concat " "

/// For a thing that goes in the place of one on the shelf (#601): it stays unless each order has HAND as likely as
/// not. To lose one's sword for good is worse than to say a trade again. Missing odds are no answer.
let isNotHanded (odds: Map<string, float> option list) =
    Odds.sharesInEveryOrder answers odds
    |> Option.exists (List.exists (fun order -> order "HAND" < 0.5))
