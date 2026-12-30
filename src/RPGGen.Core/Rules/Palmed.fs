/// A theft the dice won, for which the answer hands the hero a thing of their own (#584): Mira palms a dagger off the smith's
/// tray, and the Resolver, who has the id of her own dagger before it, writes that one from Mira to Mira. She gets nothing. Code hands over what was meant.
module RPGGen.Core.Palmed

open System.Text.RegularExpressions

/// The members who won a roll by which a thing is taken unseen, and whether it was by skill of hand: a won Stealth may be only hiding.
let private winners (played: (PlannedAction * RollResult list) list) =
    played
    |> List.collect (fun (action, rolls) ->
        rolls
        |> List.choose (function
            | Checked(who, check, _, _, true) -> Some(who, check)
            | Contested(who, _, _, _, true) ->
                match action.Kind with
                | Contest(check, _, _) -> Some(who, check)
                | _ -> None
            | _ -> None))
    |> List.choose (fun (who, check) ->
        match check with
        | SkillCheck SleightOfHand -> Some(who, true)
        | SkillCheck Stealth
        | AbilityCheck Dexterity -> Some(who, false)
        | _ -> None)

let private noun (name: string) =
    let last = (Slug.ofName name).Split '-' |> Array.last
    if last.EndsWith "s" && not (last.EndsWith "ss") then last[.. last.Length - 2] else last

/// The words speak of the thing as somebody's here, and not as the hero's own: "a dagger", "the lantern", never "her dagger".
let private speaksOf (said: string) (name: string) =
    let thing = Regex.Escape(noun name) + "s?"

    Regex.IsMatch(said, $@"\b{thing}\b", RegexOptions.IgnoreCase)
    && not (
        Regex.IsMatch(said, $@"\b(her|my|their|your|our)\s+(own\s+)?([\w'’-]+\s+)?{thing}\b", RegexOptions.IgnoreCase)
    )

/// One of a stack is made anew, for an answer can only hand over the whole: known for weapons, whose key says what one is.
let private oneOf (item: Item) (who: CharacterId) =
    let toward = Destination(Id.character who)

    match item.Kind with
    | _ when item.Quantity = 1 -> Some(TransferItem(item.Id, toward))
    | Weapon key ->
        Srd.tryWeapon key
        |> Option.map (fun weapon ->
            CreateItem
                { Name = weapon.Name
                  Description = item.Description
                  Category = ItemCategory.Weapon
                  SrdKey = Some key
                  Worth = None
                  Destination = toward
                  Quantity = 1 })
    | _ -> None

/// The answer's ops with the thing that was meant in the place of the hero's own. Only when the hero won, the answer gives them nothing
/// else, and the player's words name just one thing in reach that is no member's: after a won Stealth, one that somebody living has.
let settle (world: World) (played: (PlannedAction * RollResult list) list) (said: string) (ops: Op list) : Op list =
    let isOwn who op =
        match op with
        | TransferItem(item, Destination target) ->
            CharacterId target = who
            && world.Items.TryFind item |> Option.exists (fun item -> item.Holder = HeldBy who)
        | _ -> false

    let gives who op =
        match op with
        | TransferItem(_, Destination target)
        | CreateItem { Destination = Destination target } -> CharacterId target = who && not (isOwn who op)
        | _ -> false

    let meant who byHand =
        let isOutside (item: Item) =
            match Denials.holderOf world Set.empty (Id.item item.Id) with
            | Some holder ->
                not (List.contains holder world.Party)
                && (byHand || world.Characters[holder].Life <> Dead)
            | None -> byHand

        world.Items.Values
        |> Seq.filter (fun item ->
            FoundTwice.live item
            && not (item.Tags.Contains "hidden")
            && isOutside item
            && speaksOf said item.Name
            && FoundTwice.inReach world item)
        |> Seq.toList

    winners played
    |> List.distinctBy fst
    |> List.filter (fun (who, _) -> List.contains who world.Party)
    |> List.fold
        (fun ops (who, byHand) ->
            match List.tryFindIndex (isOwn who) ops with
            | Some first when not (List.exists (gives who) ops) ->
                match meant who byHand with
                | [ item ] ->
                    match oneOf item who with
                    | Some op ->
                        ops
                        |> List.indexed
                        |> List.choose (fun (index, old) ->
                            if index = first then Some op
                            elif isOwn who old then None
                            else Some old)
                    | None -> ops
                | _ -> ops
            | _ -> ops)
        ops
