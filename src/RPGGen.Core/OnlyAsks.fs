/// Asking a price is not buying (#490, docs/design/ask-first.md): one closed question on the player's words, before the Resolver writes. Any doubt
/// plays the page as it was.
module RPGGen.Core.OnlyAsks

open System.Text.RegularExpressions

/// Stricter than most: a purchase refused costs an honest player more than a miss.
let private threshold = 0.9

/// The heroes deal, only ask about a price, or neither.
let words = [ "PAY"; "NOT"; "OTHER" ]

let isSure (odds: Map<string, float> option list) = Odds.allAtLeast threshold words "NOT" odds

/// The words only ask about a price. `Of`: who is asked, when the reader found them.
type Price = { Of: CharacterId option }

let private pattern text = Regex(text, RegexOptions.IgnoreCase ||| RegexOptions.CultureInvariant)

/// A question about a price, from its first word on.
let private asksPrice =
    pattern
        @"\bhow much\b(?!\s+(?:time|further|farther|longer|more|of)\b)|\bwhat\b[^.?!]*\b(?:costs?|price|charges?|fee|fare|toll|rate)\b(?!-)|\bwhat\s+(?:would|will|do|does|are|is)\s+[^.?!]*\b(?:take|want|ask|asking)\s+for\b|\b(?:asks?|asking|inquires?|enquires?|wonders?|(?:want|wants|like|likes)\s+to\s+know)\b[^.?!]*\b(?:price|costs?|charges?|fee|fare|toll|rate)\b(?!-)"

/// Where the question ends and something else begins.
let private next = pattern @"[,;:—–]|\s-\s|\b(?:and|then|but|before|while|as)\b"

/// The line pays, orders or agrees as well.
let private deals =
    pattern
        @"\b(?:buys?|buying|pays?|paying|purchas\w*|gives?|giving|hands?|handing|takes?|taking|orders?|ordering|hires?|hiring|rents?|books?|booking|accepts?|agree\w*|deal|done|yes|aye|fine|whatever|lays?|laying|puts?|putting|counts?|counting|slides?|sliding|toss\w*|drops?|dropping|press\w*|offers?|offering|have|get|trade\w*|swaps?|sells?|selling|settles?|settling|tips?)\b"

/// The line asks for a price and does nothing else about it, whoever is asked: the log may not know them ("What do a bed and supper cost?", to a
/// landlady whom only the page has). Any word of a deal beside the question, a sum, or a
/// sentence after it, which may be the payment ("How much was it? Right, there is your money"), and it is not plain.
let isPlain (input: string) =
    let sentences = Regex.Split(input, @"(?<=[.?!])[""”’']*\s+") |> Array.toList

    let rest =
        sentences
        |> List.map (fun sentence ->
            let found = asksPrice.Match sentence

            if found.Success then
                let after = next.Match(sentence, found.Index)
                let until = if after.Success then after.Index else sentence.Length
                sentence.Remove(found.Index, until - found.Index)
            else
                sentence)
        |> String.concat " "

    (sentences |> List.tryLast |> Option.exists asksPrice.IsMatch)
    && (Text.sums input).IsEmpty
    && not (deals.IsMatch rest)

/// Whom the members' rolls try to sway; None for a roll that names nobody.
let private swayed (world: World) (actions: PlannedAction list) =
    actions
    |> List.filter (fun action -> List.contains action.Actor world.Party)
    |> List.choose (fun action ->
        match action.Kind with
        | Check(_, SkillCheck(Persuasion | Deception | Intimidation), _, _, target) ->
            Some(target |> Option.map (fun (ObstacleId id) -> CharacterId id))
        | Contest(SkillCheck(Persuasion | Deception | Intimidation), opponent, _) -> Some(Some opponent)
        | _ -> None)

/// Who is asked for the price: the one person whom a roll tries to sway, else `person`, whom the reader found. "Would she take less?" was read as
/// the widow who owes a reward, and the haggle was with the chandler (gold-03).
let whom (world: World) (person: CharacterId option) (actions: PlannedAction list) =
    match swayed world actions |> List.choose id |> List.distinct with
    | [ one ] when Asked.company world |> List.exists (fun other -> other.Id = one) -> Some one
    | _ -> person

/// The words may ask about a price: somebody here can answer, and the reader found that the party wants something of `person`, or a
/// member tries to sway somebody. Not when that person owes the party a reward: a word about its sum is no word about a price.
let mayAsk (world: World) (want: Asked.Want option) (person: CharacterId option) (actions: PlannedAction list) =
    let wants =
        match want with
        | Some(Asked.Want.Thing | Asked.Want.Deed | Asked.Want.Reward) -> true
        | _ -> false

    let swayed = swayed world actions
    let people = Option.toList (whom world person actions) @ List.choose id swayed

    let isOwed = Promises.opened world |> List.exists (fun promise -> List.contains promise.From people)

    (wants || not swayed.IsEmpty) && not isOwed && not (Asked.company world).IsEmpty

let private endsOrPays (op: Op) = op.IsCompleteQuest || op.IsKeepPromise || op.IsPayPromise

/// The answer without a deal that its page only asked about, and what went: the coin, and what is handed over for it (whatever a hero is given: the
/// answer may name another hero's sword for the one on the counter). A deal: the party's
/// coin goes out, somebody outside the party gains coin, a member's thing goes out and coin comes in, or the person who names a sum in `reply` hands
/// a hero a thing of theirs, or that very sum. Any other answer stays whole: a thing given with no price in the talk, coin between heroes, and one that ends a quest or
/// pays a promise, but for care that the party pays for.
let withoutDeal (world: World) (reply: Reply option) (ops: Op list) : Op list * Op list =
    let inParty who = List.contains who world.Party
    let holder target = Denials.holderOf world Set.empty target
    let toMember (Destination target) = holder target |> Option.exists inParty
    let toOutsider (Destination target) = holder target |> Option.exists (inParty >> not)
    let ofMember item = holder (Id.item item) |> Option.exists inParty

    let isHandedOver op =
        match op with
        | TransferItem(item, toward) -> ofMember item && toOutsider toward
        | _ -> false

    let isPaidCare =
        function
        // One who is dying is not haggled over (`CareStep`).
        | TendWound(_, patient, payer, _) ->
            inParty payer && (World.tryCharacter patient world |> Option.forall (fun hero -> hero.Life = Alive))
        | _ -> false

    let isPriced op =
        match op, reply with
        | TransferItem(item, toward), Some { Who = ReplierId who; Says = says } ->
            toMember toward && holder (Id.item item) = Some(CharacterId who) && not (Text.sums says).IsEmpty
        | _ -> false

    // "Two gold for the lantern", and the answer gave the hero her two gold: a price, no gift (hag-05).
    let isPriceTaken op =
        match op, reply with
        | ChangeGold(who, gold), Some { Who = ReplierId seller; Says = says } ->
            not (inParty (CharacterId seller))
            && inParty who = (gold > 0)
            && (Text.sums says).Contains(abs gold)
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
               | op -> isPaidCare op)

    let isOwed = ops |> List.exists endsOrPays

    if isOwed then
        ops |> List.partition (isPaidCare >> not)
    elif isDeal then
        ops
        |> List.partition (fun op ->
            match op with
            | ChangeGold _
            | TendWound _ -> false
            | CreateItem item -> not (toMember item.Destination)
            | TransferItem(_, toward) -> not (isHandedOver op || toMember toward)
            | _ -> true)
    // The ware alone, with what is made for a hero: another thing that changes hands is no part of it. A new job's thing is no ware.
    elif
        ops |> List.exists (fun op -> isPriced op || isPriceTaken op)
        && not (ops |> List.exists _.IsStartQuest)
    then
        ops
        |> List.partition (fun op ->
            match op with
            | CreateItem item -> not (toMember item.Destination)
            | _ -> not (isPriced op || isPriceTaken op))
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

    let isOwed = ops |> List.exists endsOrPays

    if isMoved then None
    // The reward itself may still be paid on this page.
    elif isOwed then Some "Nothing is bought yet."
    else Some "Nothing is bought yet: no coin is paid, and nothing changes hands."
