/// The page after a deal at the counter (#328, docs/design/trade-1b.md, question B): the next answer sometimes charges the
/// finished deal again, or hands its goods over again, because the player's words speak of it ("I pay her and take the
/// torches"). When such an answer moves coin or goods between the party and that trader, a side question
/// (QuestionPrompts.dealQuestion, from the player's words, two option orders) asks whether the words make a new trade or
/// speak of the one that is done; a clear ENDED drops those ops.
module RPGGen.Core.DealTalk

/// An op that moves coin or goods to or from the party or one of `traders`. Goods that pass between two members do not
/// count, and nor do goods that come from or go to somebody else or a place.
let private moves (world: World) (traders: CharacterId list) (op: Op) =
    let holderOf target = Denials.holderOf world Set.empty target
    let inParty who = List.contains who world.Party
    let trades who = List.contains who traders

    match op with
    | ChangeGold(who, _) -> inParty who || trades who
    | CreateItem item ->
        let (Destination target) = item.Destination
        holderOf target |> Option.exists (fun who -> inParty who || trades who)
    | TransferItem(id, Destination target) ->
        match holderOf (Id.item id), holderOf target with
        | Some giver, Some taker -> (inParty giver && trades taker) || (trades giver && inParty taker)
        | _ -> false
    | _ -> false

/// The ops of an answer that may repeat the deals settled since the last page. Without a deal there are none, and nothing
/// is asked.
let asked (world: World) (deals: (CharacterId * string) list) (ops: Op list) =
    match deals with
    | [] -> []
    | deals -> ops |> List.filter (moves world (deals |> List.map fst |> List.distinct))

/// OTHER leaves the answer as written, as NEW does. ENDED and not DONE: the word must be in Engine/AnswerWords.fs (#417).
let answers = [ "NEW"; "ENDED"; "OTHER" ]

/// The rulings' threshold. Both mistakes cost coin or goods, one for each side.
let threshold = 0.7

/// ENDED in every order, by at least the threshold. Missing odds are no answer.
let isEnded (odds: Map<string, float> option list) = Odds.allAtLeast threshold answers "ENDED" odds
