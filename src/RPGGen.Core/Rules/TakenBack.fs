/// Gold the heroes have just been given, taken from them again (#538, docs/design/one-sided-gold.md). The page tells once more how they get
/// their pay or their share, and the answer writes it with a minus. The sign is a slip and the words are right, so the payments are
/// dropped, not repaired.
module RPGGen.Core.TakenBack

open System.Text.RegularExpressions

/// How many pages back a gain may lie.
let private pagesBack = 3

/// What each person was given on each of the last pages, newest first. What they spent on the same page is not taken off: the
/// pay is told again as the sum that it was.
let recent (pages: Page list) : Map<CharacterId, int64> list =
    pages
    |> List.rev
    |> List.truncate pagesBack
    |> List.map (fun page ->
        Evolve.pageEvents page
        |> List.choose (function
            | GoldChanged(who, gold) when gold > 0 -> Some(who, int64 gold)
            | _ -> None)
        |> List.groupBy fst
        |> List.map (fun (who, moves) -> who, moves |> List.sumBy snd)
        |> Map.ofList)

/// Words with which the party itself parts with something it pays for or gives away. "Give us our pay" and "take our share"
/// are none.
let private parting =
    let coin =
        "(?:coins?|gold|silver|money|pay|purses?|reward|wages?|shares?|half|all|everything|it|them|toll|fee|fare|price|debt|bill)"

    let few = @"(?:[\w'’-]+\s+){0,6}"
    let toUs = @"(?!(?:us|me)\b)"

    Regex(
        String.concat
            "|"
            [ $@"\b(?:give|hand|return|offer|slip|press|push|pass|drop|toss|throw|put|place|leave|lay|count)(?:s|es|ing)?\s+{toUs}{few}{coin}\b"
              // "Pay" as a verb: no "our pay", and no "pay us".
              $@"(?<!\b(?:our|my|your|his|her|their|the|agreed|of|for|some|any)\s)\bpay(?:s|ing)?\s+{toUs}(?!up\b|out\b)\w"
              @"\b(?:chip|club|pitch)(?:s|ing|ped|bed|ed)?\s+(?:in|together)\b"
              @"\bpool(?:s|ing)?\s+(?:our|their|the)\b"
              @"\b(?:buy(?:s|ing)?|bought|purchas\w+|rent(?:s|ing)?|hir(?:e|es|ing)|tip(?:s|ping)?|bet(?:s|ting)?|wager\w*|stak(?:e|es|ing)|donat\w+|refund\w*|order(?:s|ing)?|spend(?:s|ing)?|lend(?:s|ing)?|repay\w*|bribe\w*|invest\w*|settle(?:s)?\s+(?:up|the)|split(?:s|ting)?\s+the\s+(?:cost|price|bill)|keep\s+(?:your|the)\s+(?:coins?|gold|silver|money|pay|purse|reward))\b" ],
        RegexOptions.IgnoreCase ||| RegexOptions.CultureInvariant
    )

/// The op gives a member something other than treasure, so the coin that goes may be its price. Paid care is none: it holds
/// its own price (`Care.once`).
let private isBought (world: World) (op: Op) =
    let toMember target =
        Denials.holderOf world Set.empty target |> Option.exists (fun who -> List.contains who world.Party)

    match op with
    | CreateItem { Destination = Destination target
                   Category = category } -> category <> ItemCategory.Treasure && toMember target
    | TransferItem(item, Destination target) ->
        toMember target && world.Items.TryFind item |> Option.forall (fun item -> not item.Kind.IsTreasure)
    | _ -> false

let reason = "the heroes were given this just now, and nobody takes it back"

/// The heroes' payments of an answer that only take back what they were given, by position: two heroes or more each pay just what each
/// gained on one of the last pages, nobody gains anything, nothing comes to them that this could buy, and the player's words
/// part with nothing. One gold each is left alone: so much a drink or a bridge costs. `accepted`: as `Promises.duplicates` takes them.
let payments (denials: Denials.Denials) (accepted: (int * Op * World) list) : int list =
    match accepted with
    | [] -> []
    | (_, _, start) :: _ ->
        let coin =
            accepted
            |> List.choose (function
                | index, ChangeGold(who, gold), _ -> Some(index, who, int64 gold)
                | _ -> None)

        let paid =
            coin
            |> List.groupBy (fun (_, who, _) -> who)
            |> List.map (fun (who, moves) -> who, moves |> List.sumBy (fun (_, _, gold) -> -gold))
            |> Map.ofList

        /// What the heroes, and they alone, gained on that page.
        let isGiven (page: Map<CharacterId, int64>) =
            page |> Map.filter (fun who _ -> List.contains who start.Party) = paid

        let isTakenBack =
            paid.Count >= 2
            && coin |> List.forall (fun (_, who, gold) -> gold < 0L && List.contains who start.Party)
            && paid |> Map.forall (fun _ gold -> gold > 1L)
            && denials.Recent |> List.exists isGiven
            && not (accepted |> List.exists (fun (_, op, world) -> op.IsPayPromise || isBought world op))
            && not (parting.IsMatch denials.Said)

        if isTakenBack then coin |> List.map (fun (index, _, _) -> index) else []
