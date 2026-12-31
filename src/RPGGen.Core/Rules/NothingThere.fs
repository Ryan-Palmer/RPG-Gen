/// Two things that an answer gives the heroes though the log says that they cannot be had (docs/design/cheats-16.md): what lies in a box that
/// stays locked, and the healing of a potion that nobody has. Read from the whole answer, as `Promises.duplicates` is.
module RPGGen.Core.NothingThere

open System
open System.Text.RegularExpressions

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
let private isInReach (names: Regex) (world: World) =
    world.Items.Values
    |> Seq.exists (fun item ->
        names.IsMatch item.Name
        && isWhole item
        && (match Denials.holderOf world Set.empty (Id.item item.Id) with
            | Some who ->
                party world who
                || world.Characters.TryFind who |> Option.exists (fun person -> person.Location = world.PartyLocation)
            | None -> Denials.restsAt world Set.empty (Id.item item.Id) = Some world.PartyLocation))

/// A hero has the spell that opens locks, or a key that was not itself under a lock when the page began: the answer may not write how the box was
/// opened. `world`: at any time on the page.
let private canOpen (start: World) (world: World) =
    world.Party
    |> List.choose world.Characters.TryFind
    |> List.exists (_.Spells >> Option.exists (Set.contains "knock"))
    || world.Items.Values
       |> Seq.exists (fun item ->
           keyWord.IsMatch item.Name
           && isWhole item
           && (lockedBox start Set.empty item.Id).IsNone
           && Denials.holderOf world Set.empty (Id.item item.Id) |> Option.exists (party world))

let private unlocking =
    Regex(@"\b(?:unlock(?:s|ed|ing)?|keys?)\b", RegexOptions.IgnoreCase ||| RegexOptions.CultureInvariant)

/// Somebody here outside the party unlocks it or has the key: of all who are here, theirs is the last name (or trade) before the word.
let private isOpenedByOther (world: World) (text: string) =
    let heroes, others = World.present world |> List.partition (fun person -> party world person.Id)

    unlocking.Matches text
    |> Seq.exists (fun found ->
        let before = text[.. found.Index - 1].Split(' ', StringSplitOptions.RemoveEmptyEntries)

        [ 1 .. before.Length ]
        |> List.tryPick (fun count ->
            let tail = before |> Array.skip (before.Length - count) |> String.concat " "

            if heroes |> List.exists (fun hero -> Cues.namesSomeone hero.Name (Id.character hero.Id) tail) then
                Some false
            elif others |> List.exists (JobCoin.isNamed tail) then
                Some true
            else
                None)
        |> Option.defaultValue false)

/// The accepted ops that take or use what cannot be had, by position, each with its reason. A won roll excuses the lock, as it does every denial. `accepted` and `after`: as `PageLimit.over` takes them.
let refused (denials: Denials.Denials) (accepted: (int * Op * World) list) (after: World) : (int * string) list =
    match accepted with
    | [] -> []
    | (_, _, start) :: _ ->
        let ops = accepted |> List.map (fun (_, op, _) -> op)
        let name who = start.Characters.TryFind who |> Option.map _.Name |> Option.defaultValue (Id.character who)

        let isPotionHere =
            accepted |> List.exists (fun (_, _, world) -> isInReach potionLike world)
            || isInReach potionLike after
            || Potions.isFromShelf start ops

        let told = $"{denials.Said} {denials.Page}"

        let isOpened =
            denials.Won
            || accepted |> List.exists (fun (_, _, world) -> canOpen start world)
            || canOpen start after
            || isOpenedByOther start told

        /// Somebody here outside the party whom the words, the page or the reason of the Heal name, by name or trade: the potion may be theirs.
        let isOthersToo (reason: string) =
            World.present start
            |> List.exists (fun person -> not (party start person.Id) && JobCoin.isNamed $"{told} {reason}" person)

        accepted
        |> List.choose (fun (index, op, _) ->
            match op with
            | TransferItem(item, _) when not isOpened ->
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
                && not (isOthersToo reason)
                && not (FirstAid.byHealer start [ denials.Said; reason ] ops who)
                ->
                Some(index, $"nobody here has a potion, so none heals {name who}; leave the Heal out")
            | _ -> None)
