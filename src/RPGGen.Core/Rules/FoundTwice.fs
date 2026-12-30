/// A thing the party is given, takes or buys that the answer makes anew as well (#411, docs/design/found-twice.md): one thing,
/// written twice. Read from the whole answer, as `Promises.duplicates` is.
module RPGGen.Core.FoundTwice

open System.Text.RegularExpressions

/// Why the made one is dropped. Nobody is told of it: the page tells of the one thing.
let reason = "made again, though this answer already hands it over"

let private words (name: string) =
    (Slug.ofName name).Split '-'
    |> Array.toList
    |> List.filter (fun word -> not (List.contains word [ "the"; "a"; "of"; "" ]))

/// The names are the same, or one only says more of the same thing: "Rope" and "Coil of Rope", not "Silver Ring" and
/// "Silver Plate".
let alike (left: string) (right: string) =
    let within fewer more = fewer |> List.forall (fun word -> List.contains word more)

    match words left, words right with
    | [], _
    | _, [] -> false
    | left, right -> List.last left = List.last right && (within left right || within right left)

/// The player asks for more than one of the thing: "the ropes", "both knives", "another torch", "a dagger each".
let private wantsMore (said: string) (name: string) =
    match words name |> List.tryLast with
    | None -> false
    | Some thing ->
        let many =
            [ Regex.Replace(thing, "fe?$", "ves")
              Regex.Replace(thing, "y$", "ies")
              thing + "s"
              thing + "es" ]
            |> List.filter ((<>) thing)
            |> String.concat "|"

        Regex.IsMatch(
            said,
            $@"\b({many}|(another|second|extra|more)\s+(\w+\s+){{0,2}}{thing}|each)\b",
            RegexOptions.IgnoreCase
        )

let live (item: Item) = not (item.Tags.Contains "destroyed")

/// The item lies where the party is, or is with somebody there.
let inReach (world: World) (item: Item) =
    match Denials.holderOf world Set.empty (Id.item item.Id) with
    | Some who -> world.Characters.TryFind who |> Option.exists (fun person -> person.Location = world.PartyLocation)
    | None -> Denials.restsAt world Set.empty (Id.item item.Id) = Some world.PartyLocation

/// The positions of the accepted ops that make a thing the answer also hands to the party: code drops them, and asks for
/// no repair. The thing was there before the page, no member held it, and a member holds it at the end. The made one
/// has a like name and is as many pieces, wherever it was put but with another member. Each thing handed over covers one made. A made one stands when `said`,
/// the player's words, asks for more than one, or when another thing of a like name lies in reach or is on somebody here, untouched: it may be that one.
/// `dropped`: the copies dropped already, for the answer is judged again after each drop; `accepted`: as `Promises.duplicates` takes them; `after`: the world after them all.
let again (said: string) (dropped: Op list) (accepted: (int * Op * World) list) (after: World) : int list =
    match accepted with
    | [] -> []
    | (_, _, start) :: _ ->
        let memberWith (world: World) (target: string) =
            Denials.holderOf world Set.empty target |> Option.filter (fun who -> List.contains who start.Party)

        let withParty (world: World) (item: Item) = (memberWith world (Id.item item.Id)).IsSome

        let touched =
            accepted
            |> List.choose (fun (_, op, _) ->
                match op with
                | TransferItem(item, _)
                | DestroyItem(item, _) -> Some item
                | _ -> None)
            |> Set.ofList

        let outside = start.Items.Values |> Seq.filter (withParty start >> not) |> Seq.toList

        let handedOver =
            outside
            |> List.filter (fun item ->
                touched.Contains item.Id
                && after.Items.TryFind item.Id |> Option.exists (fun item -> live item && withParty after item))

        let another (name: string) =
            outside
            |> List.exists (fun item ->
                live item && not (touched.Contains item.Id) && alike item.Name name && inReach start item)

        /// Made for another member than the one who got the thing, it is one for them too.
        let forAnother (spec: NewItem) (item: Item) =
            let (Destination target) = spec.Destination

            match memberWith after target with
            | Some who -> memberWith after (Id.item item.Id) <> Some who
            | None -> false

        /// The things handed over that no made one stands for yet, and whether `spec` is made again.
        let cover (left: Item list) (spec: NewItem) =
            match
                left
                |> List.tryFind (fun item ->
                    alike item.Name spec.Name && item.Quantity = spec.Quantity && not (forAnother spec item))
            with
            | Some item -> List.except [ item ] left, true
            | None -> left, false

        let left =
            dropped
            |> List.choose (fun op ->
                match op with
                | CreateItem spec -> Some spec
                | _ -> None)
            |> List.fold (fun left spec -> fst (cover left spec)) handedOver

        accepted
        |> List.choose (fun (index, op, _) ->
            match op with
            | CreateItem spec when not (wantsMore said spec.Name || another spec.Name) -> Some(index, spec)
            | _ -> None)
        |> List.mapFold
            (fun left (index, spec) ->
                let left, again = cover left spec
                (if again then Some index else None), left)
            left
        |> fst
        |> List.choose id

/// The positions of the accepted ops that make a thing of the place again (#584): one live thing of just that name and as many pieces is in reach,
/// and the answer makes one more where the party stands. The first lies there, is a shopkeeper's, or is moved by this same answer to somebody or somewhere that is
/// no member's (that is `again`'s). None when two could be meant, when `said` asks for more, when the party moves, or when a later op speaks of the made one.
/// `dropped`, `accepted`: as `again` takes them.
let standing (said: string) (dropped: Op list) (accepted: (int * Op * World) list) : int list =
    match accepted with
    | [] -> []
    | (_, _, start) :: _ ->
        let ops = accepted |> List.map (fun (_, op, _) -> op)
        let sameName (left: string) (right: string) = Slug.ofName left = Slug.ofName right

        let isMoved (item: Item) =
            ops
            |> List.exists (fun op ->
                match op with
                | TransferItem(moved, _) -> moved = item.Id
                | _ -> false)

        /// An op about a thing that was not there before the page: the made one is needed.
        let isNeeded =
            ops
            |> List.exists (fun op ->
                match op with
                | TransferItem(item, _)
                | DestroyItem(item, _)
                | SetTag(EntityRef.Item item, _)
                | RemoveTag(EntityRef.Item item, _)
                | UpdateDescription(EntityRef.Item item, _)
                | Equip(_, item) -> not (start.Items.ContainsKey item)
                | _ -> false)

        let makes name =
            ops @ dropped
            |> List.filter (function
                | CreateItem spec -> sameName spec.Name name
                | _ -> false)
            |> List.length

        let isPlace (world: World) (Destination target) =
            world.PartyLocation = start.PartyLocation
            && (target = "here"
                || LocationId target = start.PartyLocation
                || start.Items.ContainsKey(ItemId target)
                   && (Denials.holderOf world Set.empty target).IsNone
                   && Denials.restsAt world Set.empty target = Some start.PartyLocation)

        let isThere (item: Item) =
            match Denials.holderOf start Set.empty (Id.item item.Id) with
            | None -> true
            | Some who when List.contains who start.Party -> isMoved item
            | Some who -> isMoved item || start.Shops.ContainsKey who

        accepted
        |> List.choose (fun (index, op, world) ->
            match op with
            | CreateItem spec when
                isPlace world spec.Destination
                && not isNeeded
                && makes spec.Name = 1
                && not (wantsMore said spec.Name)
                ->
                let same =
                    start.Items.Values
                    |> Seq.filter (fun item ->
                        live item
                        && not (item.Tags.Contains "hidden")
                        && sameName item.Name spec.Name
                        && inReach start item)
                    |> Seq.toList

                match same with
                | [ item ] when item.Quantity = spec.Quantity && isThere item -> Some index
                | _ -> None
            | _ -> None)

/// The player's words have a hero part with their own thing: "puts his map case down", "ties her rope to a post". With "the" only when
/// `exact`, that is when the made thing has just its name. "Puts his torch out" is no parting.
let private partsWith (said: string) (exact: bool) (name: string) =
    match words name |> List.tryLast with
    | None -> false
    | Some thing ->
        let verb =
            @"put(s|ting)?|set(s|ting)?|lay(s|ing)?|laid|leav(e|es|ing)|left|drop(s|ped|ping)?|throw(s|ing)?|threw|toss(es|ed|ing)?|fling(s|ing)?|flung|hurl(s|ed|ing)?|hang(s|ing)?|hung|t(ie|ies|ied|ying)|fasten(s|ed|ing)?|secur(e|es|ed|ing)|prop(s|ped|ping)?|lean(s|ed|ing)?|rest(s|ed|ing)?|wedg(e|es|ed|ing)|hid(e|es|ing)?|bur(y|ies|ied|ying)|abandon(s|ed|ing)?|discard(s|ed|ing)?|plant(s|ed|ing)?|loop(s|ed|ing)?|knot(s|ted|ting)?|anchor(s|ed|ing)?|plac(e|es|ed|ing)|spread(s|ing)?|stretch(es|ed|ing)?|lower(s|ed|ing)?|stow(s|ed|ing)?|ditch(es|ed|ing)?"

        let owner = @"his|her|their|my|our|its|your|\w+['’]s" + (if exact then "|the" else "")

        // Not "one end of her rope".
        let own =
            $@"(?<!\b(end|ends|part|piece|length|half) of\s+)\b({owner})\s+([\w'’-]+\s+){{0,2}}{Regex.Escape thing}\b"
        // Nor on the hero: "ties her rope round her waist".
        let kept =
            @"(?!\s+(out|alight|away|back)\b|\s+(a?round|about|to|on|onto|over|across|in|into|inside|through|at|under)\s+(his|her|their|my|our|your)\s+(own\s+)?(waist|middle|belt|shoulders?|back|neck|arms?|wrists?|hips?|chest|packs?|backpacks?|bags?|satchels?|pockets?|pouch|cloak|sleeve|boots?|hands?|legs?)\b)"

        // "Puts his torch down", or "coils her rope and lays it on the shingle".
        Regex.IsMatch(
            said,
            $@"\b({verb})\b[^,.;:!?]{{0,20}}?{own}{kept}|{own}[^.;:!?]{{0,60}}?\b({verb})\s+(it|them)\b{kept}",
            RegexOptions.IgnoreCase
        )

/// The accepted ops that only make a thing that is there to be taken (#424), each with the handing over that takes its
/// place: the answer gives a member a new one, and the first stays with the dead or on the ground. One live thing of just that name is in
/// reach, on somebody dead or down outside the party or lying there, and the answer leaves it alone. None when two could be meant: another
/// thing in reach has that name or a longer one (a member's own too), the answer makes two, the pieces differ or `said`, the player's words,
/// asks for more. A living person who is up never loses anything by this, but when a member pays coin (#584): then the one thing of a like name that somebody living has here
/// is what was bought, and nothing else is taken. So too a thing made at a place when the player's words have a hero part with their own (`partsWith`, #584): theirs goes there.
/// `accepted`: as `again` takes them, once the whole answer is settled.
let instead (said: string) (accepted: (int * Op * World) list) : (int * Op) list =
    match accepted with
    | [] -> []
    | (_, _, start) :: _ ->
        let ops = accepted |> List.map (fun (_, op, _) -> op)
        let party who = List.contains who start.Party

        let pays =
            ops
            |> List.exists (fun op ->
                match op with
                | ChangeGold(who, gold) -> gold < 0 && party who
                | _ -> false)

        let touched (item: Item) =
            ops
            |> List.exists (fun op ->
                match op with
                | TransferItem(moved, _)
                | DestroyItem(moved, _) -> moved = item.Id
                | _ -> false)

        let sameName (left: string) (right: string) = Slug.ofName left = Slug.ofName right

        let made (name: string) =
            ops
            |> List.filter (fun op ->
                match op with
                | CreateItem spec -> sameName spec.Name name
                | _ -> false)
            |> List.length

        /// The thing itself, when only it can be meant.
        let itself (world: World) (spec: NewItem) =
            let wanted = words spec.Name

            let couldBe =
                world.Items.Values
                |> Seq.filter (fun item ->
                    let has = words item.Name

                    // A hidden thing would stay unseen in the member's pack.
                    live item
                    && not (item.Tags.Contains "hidden")
                    && not wanted.IsEmpty
                    && List.forall (fun word -> List.contains word has) wanted
                    && inReach world item)
                |> Seq.toList

            match couldBe with
            | [ item ] when
                sameName item.Name spec.Name
                && item.Quantity = spec.Quantity
                && start.Items.ContainsKey item.Id
                && not (touched item)
                ->
                match Denials.holderOf world Set.empty (Id.item item.Id) |> Option.bind world.Characters.TryFind with
                | Some person when party person.Id || person.Life = Alive -> None
                | _ -> Some item
            | _ -> None

        /// The one thing here that `isIt` takes for the made one, not moved by the answer.
        let only isIt (spec: NewItem) =
            match
                start.Items.Values
                |> Seq.filter (fun item ->
                    live item && not (item.Tags.Contains "hidden") && inReach start item && isIt item)
                |> Seq.toList
            with
            | [ item ] when item.Quantity = spec.Quantity && not (touched item) -> Some item
            | _ -> None

        let holder (item: Item) = Denials.holderOf start Set.empty (Id.item item.Id)

        /// The name with no owner in it: "Fenn's Lantern" is a lantern.
        let plain (name: string) = Regex.Replace(name, @"\b\w+['’]s\b", " ")

        /// What somebody living here sold.
        let bought (spec: NewItem) =
            spec
            |> only (fun item -> alike (plain item.Name) (plain spec.Name) && not (holder item |> Option.exists party))
            |> Option.filter (fun item ->
                holder item
                |> Option.bind start.Characters.TryFind
                |> Option.exists (fun person -> person.Life = Alive))

        /// The hero's own thing, put where the made one is.
        let putDown (spec: NewItem) =
            spec
            // "Rope on Post" is the rope too.
            |> only (fun item ->
                alike item.Name spec.Name
                || holder item |> Option.exists party
                   && not (words item.Name).IsEmpty
                   && words item.Name |> List.forall (fun word -> List.contains word (words spec.Name)))
            |> Option.filter (fun item ->
                holder item |> Option.exists party && partsWith said (sameName item.Name spec.Name) item.Name)

        accepted
        |> List.choose (fun (index, op, world) ->
            match op with
            | CreateItem spec when made spec.Name = 1 && not (wantsMore said spec.Name) ->
                let (Destination target) = spec.Destination

                match Denials.holderOf world Set.empty target with
                | Some who when party who -> if pays then bought spec else itself world spec
                | Some _ -> None
                | None -> putDown spec
                |> Option.map (fun item -> index, TransferItem(item.Id, spec.Destination))
            | _ -> None)
