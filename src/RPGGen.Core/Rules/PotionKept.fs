/// A hero's healing potion is used only when the player wants it (#585, docs/design/potion-kept.md): it works once, and the
/// Resolver likes to pour it into whoever lies there. The log says that an answer heals a hero with a potion of the heroes'
/// own; a closed question on the player's words then says whether they want that. Any doubt lets it be used.
module RPGGen.Core.PotionKept

/// Healing potions of the heroes' own that the answer hands to a hero or uses up.
let private isHandled (world: World) (op: Op) =
    let isOwn item =
        world.Items.TryFind item
        |> Option.exists (fun item ->
            (Potions.healing item).IsSome && world.Party |> List.exists (fun hero -> item.Holder = HeldBy hero))

    match op with
    | DestroyItem(item, _) -> isOwn item
    | TransferItem(item, Destination target) ->
        isOwn item
        && Denials.holderOf world Set.empty target |> Option.exists (fun who -> List.contains who world.Party)
    | _ -> false

/// Nobody outside the party has a part in it, in the player's words or the answer's: a healer may well bring their own.
let private isPoured (world: World) (input: string) (ops: Op list) (op: Op) =
    match op with
    | Heal(who, reason, _) ->
        List.contains who world.Party
        && (Potions.pouredFrom world world who reason).IsSome
        && not (FirstAid.byHealer world [ input; reason ] ops who)
    | _ -> false

/// The heroes whom the answer heals with a potion of their own.
let asked (world: World) (input: string) (ops: Op list) : Character list =
    ops
    |> List.choose (fun op ->
        match op with
        | Heal(who, _, _) when isPoured world input ops op -> world.Characters.TryFind who
        | _ -> None)
    |> List.distinctBy _.Id

let answers = [ "YES"; "NO" ]

/// A false NO keeps help from a dying hero, so the bar is high.
let isUnwanted (odds: Map<string, float> option list) = Odds.allAtLeast 0.8 answers "NO" odds

/// Why the potion stays where it is, for the repair.
let reason (hurt: string) =
    $"the player's words do not have a healing potion used on {hurt}, and it is theirs to keep for later: it stays closed where it was, and it does not heal {hurt}. Leave this out, and write the Beat, the Reply and the Summary anew, so that no potion is used on {hurt}"

/// What the page is told when the answer does nothing but use it all the same.
let told = "The heroes do what the player wrote, and no more: no potion is used, and nobody is healed."

/// The ops of an answer that use the potion the player did not ask for (`Denials.Unwanted`), by position, each with its
/// reason: the heal, and beside it the order that hands the potion over or uses it up. `before`: the world before the answer; `accepted`: as `Promises.duplicates` takes them.
let refused (denials: Denials.Denials) (before: World) (accepted: (int * Op * World) list) : (int * string) list =
    let isPoured = isPoured before denials.Said (accepted |> List.map (fun (_, op, _) -> op))

    match denials.Unwanted with
    | Some why when accepted |> List.exists (fun (_, op, _) -> isPoured op) ->
        accepted
        |> List.choose (fun (index, op, _) -> if isPoured op || isHandled before op then Some(index, why) else None)
    | _ -> []
