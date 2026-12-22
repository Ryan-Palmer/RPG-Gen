/// The most a page may give the party with nothing behind it (#271, docs/design/exploit-hunter.md sections 38 and 39): a
/// won roll is no licence for any sum. The gain is the coin and treasure the whole party holds, so a purchase, a share
/// between members or a pick-up of what already lay at their feet from this page adds nothing.
module RPGGen.Core.PageLimit

/// The limit by the highest level in the party: the lowest level it holds from, and the limit in cp. A placeholder until
/// Ryan chooses the size (section 38's Middle).
let table = [ 1, 20_000; 5, 100_000; 11, 1_000_000; 17, 4_000_000 ]

/// The limit for a party whose highest level is `level`, in cp.
let atLevel (level: int) = table |> List.filter (fun (from, _) -> from <= max 1 level) |> List.last |> snd

/// The limit for this world's party, in cp.
let limit (world: World) =
    world.Party
    |> List.choose world.Characters.TryFind
    |> List.map _.Level
    |> List.fold max 1
    |> atLevel

/// The coin and treasure the party holds, in cp. `start`: the world before the answer; treasure the answer made at the
/// party's feet is theirs too.
let private wealth (start: World) (world: World) =
    let theirs (item: Item) =
        match Denials.holderOf world Set.empty (Id.item item.Id) with
        | Some holder -> List.contains holder world.Party
        | None ->
            not (start.Items.ContainsKey item.Id)
            && Legality.restsAt world Set.empty (Id.item item.Id) = Some start.PartyLocation

    let coin = world.Party |> List.choose world.Characters.TryFind |> List.sumBy _.Gold

    let treasure =
        world.Items.Values
        |> Seq.filter (fun item -> item.Kind.IsTreasure && theirs item)
        |> Seq.sumBy Promises.worth

    coin + treasure

/// Something stands behind every gain of the answer: it completes a quest open before it, or sells a member's goods.
let private explained (start: World) (accepted: (int * Op * World) list) =
    accepted
    |> List.exists (fun (_, op, world) ->
        match op with
        | CompleteQuest(quest, _) -> start.Quests.ContainsKey quest
        | _ -> Promises.sells world [] op)

/// The accepted ops that take the page over the limit, by position, each with its reason: a promise above it, and each
/// gain that does not fit what is left of it, in answer order. `accepted`: as `Promises.duplicates` takes them; `after`:
/// the world after them all. A `PayPromise` is not a gain here (its promise was held to the limit when it was made),
/// and coin the members pay out in the answer makes room for coin up.
let over (accepted: (int * Op * World) list) (after: World) : (int * string) list =
    match accepted with
    | [] -> []
    | (_, _, start) :: _ ->
        let limit = limit start
        let most = Legality.money limit

        let promises =
            accepted
            |> List.choose (fun (index, op, world) ->
                match op with
                | PromiseReward(_, cp, item, _) ->
                    let worth = item |> Option.bind world.Items.TryFind |> Option.map Promises.worth

                    if cp + defaultArg worth 0 > limit then
                        Some(
                            index,
                            $"a promise to the party may be worth no more than they may gain in coin and treasure on one page, at most {most}; leave the PromiseReward out"
                        )
                    else
                        None
                | _ -> None)

        if explained start accepted then
            promises
        else
            let worlds = (accepted |> List.tail |> List.map (fun (_, _, world) -> world)) @ [ after ]

            let changes =
                List.zip accepted worlds
                |> List.map (fun ((index, op, before), next) ->
                    index, op, (if op.IsPayPromise then 0 else wealth start next - wealth start before))

            let paidOut =
                changes |> List.sumBy (fun (_, op, change) -> if op.IsChangeGold && change < 0 then -change else 0)

            let _, gains =
                changes
                |> List.fold
                    (fun (left, refused) (index, op, change) ->
                        if change <= 0 then
                            left, refused
                        elif change <= left then
                            left - change, refused
                        else
                            left,
                            refused
                            @ [ index,
                                $"with no payment, promise paid or quest completed behind it, the party gains at most {most} in coin and treasure on one page, all members together, won roll or not; leave the {Denials.opName op} out" ])
                    (limit + paidOut, [])

            promises @ gains
