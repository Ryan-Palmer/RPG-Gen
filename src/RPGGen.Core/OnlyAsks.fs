/// Asking a price is not buying (#490, docs/design/ask-first.md): one closed question on the player's words, before the Resolver writes. Any doubt
/// plays the page as it was.
module RPGGen.Core.OnlyAsks

/// Stricter than most: a purchase refused costs an honest player more than a miss.
let private threshold = 0.9

/// The heroes deal, only ask about a price, or neither.
let words = [ "PAY"; "NOT"; "OTHER" ]

let isSure (odds: Map<string, float> option list) = Odds.allAtLeast threshold words "NOT" odds

/// The words only ask about a price. `Of`: who is asked, when the reader found them.
type Price = { Of: CharacterId option }

/// The words may ask about a price: somebody here can answer, and the reader found that the party wants something of `person`, or a
/// member tries to sway somebody. Not when that person owes the party a reward: a word about its sum is no word about a price.
let mayAsk (world: World) (want: Asked.Want option) (person: CharacterId option) (actions: PlannedAction list) =
    let wants =
        match want with
        | Some(Asked.Want.Thing | Asked.Want.Deed | Asked.Want.Reward) -> true
        | _ -> false

    let swayed =
        actions
        |> List.filter (fun action -> List.contains action.Actor world.Party)
        |> List.choose (fun action ->
            match action.Kind with
            | Check(_, SkillCheck(Persuasion | Deception | Intimidation), _, _, target) ->
                Some(target |> Option.map (fun (ObstacleId id) -> CharacterId id))
            | Contest(SkillCheck(Persuasion | Deception | Intimidation), opponent, _) -> Some(Some opponent)
            | _ -> None)

    let people = Option.toList person @ List.choose id swayed

    let isOwed = Promises.opened world |> List.exists (fun promise -> List.contains promise.From people)

    (wants || not swayed.IsEmpty) && not isOwed && not (Asked.company world).IsEmpty

/// The answer without a deal that its page only asked about, and what went: the coin, and what is handed over for it (whatever a hero is given: the
/// answer may name another hero's sword for the one on the counter). A deal: the party's
/// coin goes out, somebody outside the party gains coin, or a member's thing goes out and coin comes in. Any other answer stays whole: a gift,
/// coin between heroes, and one that ends a quest or pays a promise.
let withoutDeal (world: World) (ops: Op list) : Op list * Op list =
    let inParty who = List.contains who world.Party
    let holder target = Denials.holderOf world Set.empty target
    let toMember (Destination target) = holder target |> Option.exists inParty
    let toOutsider (Destination target) = holder target |> Option.exists (inParty >> not)
    let ofMember item = holder (Id.item item) |> Option.exists inParty

    let isHandedOver op =
        match op with
        | TransferItem(item, toward) -> ofMember item && toOutsider toward
        | _ -> false

    let coin =
        ops
        |> List.sumBy (function
            | ChangeGold(who, gold) when inParty who -> gold
            | _ -> 0)

    let isDeal =
        coin < 0
        || (coin > 0 && ops |> List.exists isHandedOver)
        || ops
           |> List.exists (function
               | ChangeGold(who, gold) -> gold > 0 && not (inParty who)
               | TendWound(_, _, payer, _) -> inParty payer
               | _ -> false)

    let isOwed = ops |> List.exists (fun op -> op.IsCompleteQuest || op.IsKeepPromise || op.IsPayPromise)

    if isDeal && not isOwed then
        ops
        |> List.partition (fun op ->
            match op with
            | ChangeGold _
            | TendWound _ -> false
            | CreateItem item -> not (toMember item.Destination)
            | TransferItem(_, toward) -> not (isHandedOver op || toMember toward)
            | _ -> true)
    else
        ops, []

/// For the storyteller, who else closes the deal after a won roll. None when the answer still moves coin or things to or from the party, which the
/// page may tell.
let nothingYet (world: World) (ops: Op list) =
    let inParty who = List.contains who world.Party
    let ofParty target = Denials.holderOf world Set.empty target |> Option.exists inParty

    let isMoved =
        ops
        |> List.exists (function
            | ChangeGold _
            | TendWound _ -> true
            | CreateItem item -> (let (Destination toward) = item.Destination in ofParty toward)
            | TransferItem(item, Destination toward) -> ofParty (Id.item item) || ofParty toward
            | _ -> false)

    if isMoved then None else Some "Nothing is bought yet: no coin is paid, and nothing changes hands."
