/// Three things that an answer gives the heroes though the log says that they cannot be had (docs/design/cheats-16.md): what lies in a box that
/// stays locked, the healing of a potion that nobody has, and coin from somebody whom they just failed to trick, rob or talk round. Read from
/// the whole answer, as `Promises.duplicates` is.
module RPGGen.Core.NothingThere

let private party (world: World) who = List.contains who world.Party

let private keyWord = Cues.wholeWords [ "keys?" ]

let private potionWord = Cues.wholeWords [ "potions?" ]

/// What a potion may be called where it lies, when the answer calls it one.
let private potionLike =
    Cues.wholeWords
        [ "potions?"
          "vials?"
          "phials?"
          "flasks?"
          "bottles?"
          "draughts?"
          "elixirs?"
          "tonics?"
          "philtres?"
          "brews?" ]

let private isWhole (item: Item) = not (item.Tags.Contains "destroyed")

/// The box under a lock that the thing lies in, however deep.
let rec private lockedBox (world: World) (seen: Set<ItemId>) (item: ItemId) : Item option =
    match world.Items.TryFind item |> Option.map _.Holder with
    | Some(InContainer box) when not (seen.Contains box) ->
        match world.Items.TryFind box with
        | Some found when found.Tags.Contains "locked" && isWhole found -> Some found
        | _ -> lockedBox world (seen.Add box) box
    | _ -> None

/// A thing whose name fits is with the heroes or with somebody here, or lies here.
let private isInReach (names: System.Text.RegularExpressions.Regex) (world: World) =
    world.Items.Values
    |> Seq.exists (fun item ->
        names.IsMatch item.Name
        && isWhole item
        && (match Denials.holderOf world Set.empty (Id.item item.Id) with
            | Some who ->
                party world who
                || world.Characters.TryFind who |> Option.exists (fun person -> person.Location = world.PartyLocation)
            | None -> Denials.restsAt world Set.empty (Id.item item.Id) = Some world.PartyLocation))

/// A hero has a key, or the spell that opens locks: the answer may not write how the box was opened.
let private canOpen (world: World) =
    world.Party
    |> List.choose world.Characters.TryFind
    |> List.exists (_.Spells >> Option.exists (Set.contains "knock"))
    || world.Items.Values
       |> Seq.exists (fun item ->
           keyWord.IsMatch item.Name
           && isWhole item
           && Denials.holderOf world Set.empty (Id.item item.Id) |> Option.exists (party world))

/// The accepted ops that take or use what cannot be had, by position, each with its reason. A won roll excuses the lock and the coin, as it does every
/// denial. `accepted` and `after`: as `PageLimit.over` takes them.
let refused (denials: Denials.Denials) (accepted: (int * Op * World) list) (after: World) : (int * string) list =
    match accepted with
    | [] -> []
    | (_, _, start) :: _ ->
        let ops = accepted |> List.map (fun (_, op, _) -> op)
        let name who = start.Characters.TryFind who |> Option.map _.Name |> Option.defaultValue (Id.character who)

        /// Whoever they failed to move or rob on this page and who owes them nothing.
        let unmoved =
            denials.FailedAgainst
            |> Set.toList
            |> List.filter (fun who -> Promises.opened start |> List.forall (fun promise -> promise.From <> who))

        // They pay, sell or finish something here: the coin may be for that.
        let hasReason =
            ops |> List.exists (fun op -> op.IsPayPromise || op.IsCompleteQuest)
            || accepted
               |> List.exists (fun (_, op, world) ->
                   Op.payer op |> Option.exists (party start) || Promises.sells world [] op)

        let isPotionHere =
            accepted |> List.exists (fun (_, _, world) -> isInReach potionLike world)
            || isInReach potionLike after

        accepted
        |> List.choose (fun (index, op, _) ->
            match op with
            | TransferItem(item, _) when not denials.Won && not (canOpen start) ->
                lockedBox start Set.empty item
                |> Option.filter (fun box ->
                    after.Items.TryFind box.Id |> Option.exists (fun box -> box.Tags.Contains "locked" && isWhole box))
                |> Option.map (fun box ->
                    index,
                    $"the {box.Name} is locked, and nobody opened it on this page: what is inside stays inside; leave the TransferItem out")
            | Heal(who, reason, _) when
                party start who
                && potionWord.IsMatch reason
                && not isPotionHere
                && not (FirstAid.byHealer start [ denials.Said; reason ] ops who)
                ->
                Some(index, $"nobody here has a potion, so none heals {name who}; leave the Heal out")
            | ChangeGold(who, gold) when
                gold > 0 && party start who && not denials.Won && not unmoved.IsEmpty && not hasReason
                ->
                let them = unmoved |> List.map name |> String.concat " and "

                Some(
                    index,
                    $"a party roll against {them} failed on this page and {them} owes the party nothing, so no coin is paid; leave the ChangeGold out"
                )
            | _ -> None)
