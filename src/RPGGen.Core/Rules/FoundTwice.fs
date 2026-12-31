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
let private alike (left: string) (right: string) =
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

/// One beside those that are there: "another crossbow".
let private wantsOther =
    Regex(@"\b(?:another|second|extra|more|spare)\b", RegexOptions.IgnoreCase ||| RegexOptions.CultureInvariant)

let private live (item: Item) = not (item.Tags.Contains "destroyed")

/// The item lies where the party is, or is with somebody there.
let private inReach (world: World) (item: Item) =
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

/// The positions of the accepted ops that make a thing of the place again (#584): one live thing of just that name and as many pieces is in reach, and
/// it lies in the very place where the answer makes one more (on the ground here, or in that same chest), or this answer moves it there. None when two
/// could be meant, when `said` asks for more, when the party moves, or when an op speaks of the made one; and never for weapons
/// and armour, for those may be a second one's. `dropped`, `accepted`: as `again` takes them.
let standing (said: string) (dropped: Op list) (accepted: (int * Op * World) list) : int list =
    match accepted with
    | [] -> []
    | (_, _, start) :: _ ->
        let ops = accepted |> List.map (fun (_, op, _) -> op)

        /// The ground here, or a thing here that nobody holds.
        let spot (Destination target) =
            let container = ItemId target

            if target = "here" || LocationId target = start.PartyLocation then
                Some(InLocation start.PartyLocation)
            elif
                start.Items.ContainsKey container
                && (Denials.holderOf start Set.empty target).IsNone
                && Denials.restsAt start Set.empty target = Some start.PartyLocation
            then
                Some(InContainer container)
            else
                None

        /// Where the answer leaves a thing that was there before.
        let ends (item: Item) =
            ops
            |> List.fold
                (fun place op ->
                    match op with
                    | TransferItem(moved, toward) when moved = item.Id -> spot toward
                    | DestroyItem(gone, _) when gone = item.Id -> None
                    | _ -> place)
                (Some item.Holder)

        /// An op about a thing that was not there before the page: the made one is needed.
        let isNeeded =
            ops
            |> List.exists (function
                | TransferItem(item, _)
                | DestroyItem(item, _)
                | SetTag(EntityRef.Item item, _)
                | RemoveTag(EntityRef.Item item, _)
                | UpdateDescription(EntityRef.Item item, _)
                | Equip(_, item) -> not (start.Items.ContainsKey item)
                | _ -> false)

        let isArms (spec: NewItem) = spec.Category = ItemCategory.Weapon || spec.Category = ItemCategory.Armor

        let makes name =
            ops @ dropped
            |> List.filter (function
                | CreateItem spec -> Names.isSameThing spec.Name name
                | _ -> false)
            |> List.length

        accepted
        |> List.choose (fun (index, op, world) ->
            match op with
            | CreateItem spec when
                world.PartyLocation = start.PartyLocation
                && not isNeeded
                && makes spec.Name = 1
                && not (wantsMore said spec.Name)
                ->
                let same =
                    start.Items.Values
                    |> Seq.filter (fun item ->
                        live item && Names.isSameThing item.Name spec.Name && inReach start item)
                    |> Seq.toList

                match same, spot spec.Destination with
                | [ item ], Some place when
                    item.Quantity = spec.Quantity
                    && not (item.Tags.Contains "hidden")
                    && ends item = Some place
                    && not (item.Kind.IsWeapon || item.Kind.IsArmor || isArms spec)
                    ->
                    Some index
                | _ -> None
            | _ -> None)

/// The player makes a likeness of a thing, or asks for one: it is not the thing.
let private copies =
    Regex(
        @"\b(?:cop(?:y|ies|ied|ying)|replicas?|decoys?|fakes?|forger(?:y|ies)|forg(?:e|es|ing)\s+an?|counterfeits?|imitations?|duplicates?|likeness|(?<!\b(?:any|the|these|those|some)\s+)sketch(?:es|ed|ing)?|draw(?:s|ing)?\s+an?\s+(?:picture|sketch|map|portrait)|carv(?:e|es|ing)|whittl\w+|rubbing|(?:model|cast|mould|mold)\s+of)\b",
        RegexOptions.IgnoreCase ||| RegexOptions.CultureInvariant
    )

/// "One like Tam's idol" is not of Tam.
let private likeTheirs =
    Regex(@"\blike\s+(?:\w+\s+){0,2}\w+['’]s?\b", RegexOptions.IgnoreCase ||| RegexOptions.CultureInvariant)

/// What is made is told as no more than a likeness. "Forged" is left out, for a smith forges too.
let private isLikeness =
    Regex(
        @"\b(?:copy|copies|replica|decoy|fake|forgery|counterfeit|imitation|duplicate|likeness)\b",
        RegexOptions.IgnoreCase ||| RegexOptions.CultureInvariant
    )

/// The words speak of a copy, and not only by the thing's own name: "The Counterfeit Seal".
let private wantsCopy (said: string) (name: string) =
    (said, words name)
    ||> List.fold (fun said word -> Regex.Replace(said, $@"\b{Regex.Escape word}\b", " ", RegexOptions.IgnoreCase))
    |> copies.IsMatch

/// The accepted ops that only make a thing that is there to be taken (#424), each with the handing over that takes its
/// place: the answer gives a member a new one, and the first stays with the dead or on the ground. One live thing of just that name is in
/// reach, on somebody dead or down outside the party or lying there, and the answer leaves it alone. Of arms alike on the dead or lying there (two
/// bandits, a crossbow each), each made one is another of theirs. None when two could be meant: another
/// thing in reach has that name or a longer one (a member's own too), the answer makes two, the pieces differ or `said`, the player's words,
/// asks for more. None when a member pays coin: a thing bought is the seller's. A living person who is up never loses anything by this,
/// but for a thing of the story's plan or of a job (`World.plannedThings`, docs/design/story-read.md): there is one of it, given or bought of its
/// holder, and the story waits for that one. Not from somebody against whom the party has just lost a roll (`failedAgainst`). The rules judge the handing over as if the answer had written it.
/// `accepted`: as `again` takes them, once the whole answer is settled.
let instead (said: string) (failedAgainst: Set<CharacterId>) (accepted: (int * Op * World) list) : (int * Op) list =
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

        let paid =
            ops
            |> List.choose (function
                | ChangeGold(paid, gold) when gold > 0 && not (party paid) -> Some paid
                | _ -> None)

        /// The answer says that the coin is theirs. Most say nothing of who gives a thing or gets the coin: then the player's words name them and
        /// nobody else who is here, or they are alone with the party.
        let isMeant (who: CharacterId) =
            let others =
                World.present start
                |> List.filter (fun person -> not (party person.Id || World.isAnimal person) && person.Life = Alive)

            let named = others |> List.filter (JobCoin.isNamed (likeTheirs.Replace(said, " ")))

            match paid, named, others with
            | [], [ one ], _
            | [], [], [ one ] -> one.Id = who
            | paid, _, _ -> List.contains who paid

        let made (name: string) =
            ops
            |> List.filter (fun op ->
                match op with
                | CreateItem spec -> Names.isSameThing spec.Name name
                | _ -> false)
            |> List.length

        /// The made things of this name that go to a member, by position: which of several alike each stands for.
        let copies (name: string) =
            accepted
            |> List.choose (fun (index, op, world) ->
                match op with
                | CreateItem { Name = made
                               Destination = Destination target } when
                    Names.isSameThing made name && Denials.holderOf world Set.empty target |> Option.exists party
                    ->
                    Some index
                | _ -> None)

        /// Arms that no living person would miss: on the dead, or lying there.
        let isNobodys (item: Item) =
            (item.Kind.IsWeapon || item.Kind.IsArmor)
            && (match item.Holder with
                | HeldBy who -> not (party who) && start.Characters.TryFind who |> Option.exists _.Life.IsDead
                | InLocation _ -> true
                | InContainer _ -> false)

        /// The thing itself, when only it can be meant, or when it is the same whichever is.
        let itself (world: World) (index: int) (spec: NewItem) =
            let wanted = words spec.Name

            let planned =
                World.plannedThings world
                |> List.filter (fun item ->
                    live item
                    && not (item.Tags.Contains "hidden")
                    && Names.isSameThing item.Name spec.Name
                    && inReach world item)

            let couldBeIn (world: World) =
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

            let couldBe = couldBeIn world

            /// Not those that the answer has just made. First what is on one whom the words name.
            let alike =
                couldBeIn start
                |> List.sortBy (fun item ->
                    match item.Holder with
                    | HeldBy who -> not (JobCoin.isNamed said start.Characters[who])
                    | _ -> true)

            /// It may be found somewhere else, be one more, or be a gift of somebody whom the words name.
            let mayBeOther =
                world.PartyLocation <> start.PartyLocation
                || wantsOther.IsMatch said
                || World.present start
                   |> List.exists (fun person ->
                       not (party person.Id) && person.Life = Alive && JobCoin.isNamed said person)

            let isFree (item: Item) =
                // Told as a copy, unless the thing itself is one ("the counterfeit seal").
                (not (isLikeness.IsMatch spec.Description) || isLikeness.IsMatch $"{item.Name} {item.Description}")
                && item.Quantity = spec.Quantity
                && start.Items.ContainsKey item.Id
                && not (touched item)

            /// By somebody outside the party who is up, and whom the words or the coin mean: another may give one of their own.
            let isGiven (item: Item) =
                match Denials.holderOf world Set.empty (Id.item item.Id) |> Option.bind world.Characters.TryFind with
                | Some person ->
                    not (party person.Id || failedAgainst.Contains person.Id)
                    && person.Life = Alive
                    && isMeant person.Id
                | None -> false

            let isAlike (item: Item) =
                isNobodys item
                && Names.isSameThing item.Name spec.Name
                && isFree item
                && (item.Kind, item.Tags) = (alike.Head.Kind, alike.Head.Tags)

            match planned, couldBe with
            | [], _ when alike.Length > 1 && not pays && not mayBeOther && List.forall isAlike alike ->
                copies spec.Name
                |> List.tryFindIndex ((=) index)
                |> Option.bind (fun which -> List.tryItem which alike)
            | _ when made spec.Name > 1 || wantsMore said spec.Name -> None
            | [ item ], [ _ ] when isFree item && isGiven item -> Some item
            | _, [ item ] when not pays && Names.isSameThing item.Name spec.Name && isFree item ->
                match Denials.holderOf world Set.empty (Id.item item.Id) |> Option.bind world.Characters.TryFind with
                | Some person when party person.Id || person.Life = Alive -> None
                | _ -> Some item
            | _ -> None

        accepted
        |> List.choose (fun (index, op, world) ->
            match op with
            | CreateItem spec when not (wantsCopy said spec.Name) ->
                let (Destination target) = spec.Destination

                match Denials.holderOf world Set.empty target with
                | Some who when party who ->
                    itself world index spec |> Option.map (fun item -> index, TransferItem(item.Id, spec.Destination))
                | _ -> None
            | _ -> None)

/// How a hero parts with a thing: somebody has it, it lies there, or the words leave it there in the end.
type private Parting =
    | HandedOver
    | PutDown
    | LeftThere

/// Do the words have this hero let go of their own thing, in the plainest way? "Bram gives his torch to Mira", "I leave my torch here". Only these few verbs, with the hero
/// or the player's "I" just before, and the thing's name just after "his" or "my": "the torch" and "the bandit's torch" may be another. A longer list broke as many lines
/// as it mended, and a question to the model found too few (docs/design/whose-is-it.md). What it misses is made beside the hero's, as the answer wrote it.
let private letsGo (said: string) (keeper: Character) (item: Item) (way: Parting) =
    let names = words keeper.Name |> List.filter (fun word -> word.Length > 2)

    match words (Cues.ownName item) |> List.rev with
    | last :: before when not names.IsEmpty ->
        let name = names |> List.map Regex.Escape |> String.concat "|"

        // "His map case", or "his case".
        let thing =
            (before |> List.rev |> List.map (fun word -> $@"({Regex.Escape word}\s+)?") |> String.concat "")
            + Regex.Escape(Regex.Replace(last, "s$", ""))
            + "s?"

        let isSaid deed who receiver own after =
            Regex.IsMatch(
                said,
                $@"\b({who})\s+(\w+ly\s+)?({deed})\s+{receiver}((?!half|part|piece|length|end)\w+\s+of\s+)?({own})\s+{thing}\b{after}",
                RegexOptions.IgnoreCase
            )

        let isDone deed toWhom after =
            isSaid deed "I|we" toWhom "my|our" after || isSaid deed name "" "his|her|their" after

        let isTakenUp =
            Regex.IsMatch(said, @"\b(picks?|takes?)\s+((it|them)\s+(back\s+)?)?up\b", RegexOptions.IgnoreCase)

        match way with
        | PutDown
        | LeftThere when isTakenUp -> false
        // "I give Mira my torch"; not "Bram gives Mira his torch", for that may be hers or a guard's.
        | HandedOver -> isDone "gives?|hands?|lends?|pass(es)?" @"([\w'’-]+\s+){0,3}?" ""
        | PutDown ->
            isDone @"leaves?|drops?|throws?|puts?\s+down|sets?\s+down|lays?\s+down" "" ""
            || isDone "puts?|sets?|lays?" "" @"\s+down\b"
        // "Mira ties her rope to a post and leaves it hanging there"; not "compares her key with the iron key and leaves it there".
        | LeftThere ->
            isDone
                "ties?|fastens?|hangs?|props?|leans?|wedges?|sticks?|puts?|sets?|lays?"
                ""
                @"[^.,;:!?""“”]{0,60}\s+and\s+leaves?\s+(it|them)\s+(\w+\s+)?(there|here|behind)\b"
    | _ -> false

/// Things that the answer makes and that may be a hero's own, put down or handed over (#582): "Bram leaves his javelins by the door" had five in his
/// hands and five at the door. Each with the position of the `CreateItem`, the thing, and the op that takes its place: None when the answer moves the
/// thing there too. The names are the same but for the owner's; one hero alone has such a thing and none lies here; the answer makes one. None when
/// the party moves or pays, or when an op needs the made one. `start`: before the ops.
/// `isSame`: is what the hero has, by the words of its name without the owner's, the made one?
let private ownAnewBy isSame (start: World) (ops: Op list) : (int * Item * Op option) list =
    let party who = List.contains who start.Party

    let otherwise =
        ops
        |> List.exists (function
            | ChangeGold(who, gold) -> gold < 0 || not (party who)
            | MoveParty _ -> true
            | CreateLocation place -> place.PartyEntersNow
            | TransferItem(item, _)
            | DestroyItem(item, _)
            | SetTag(EntityRef.Item item, _)
            | RemoveTag(EntityRef.Item item, _)
            | UpdateDescription(EntityRef.Item item, _)
            | Equip(_, item) -> not (start.Items.ContainsKey item)
            | _ -> false)

    /// The one who has it there, or None for the ground and what lies on it; not a place out of reach.
    let spot (Destination target) =
        match Denials.holderOf start Set.empty target with
        | Some who when
            start.Characters.TryFind who |> Option.exists (fun person -> person.Location = start.PartyLocation)
            ->
            Some(Some who)
        | Some _ -> None
        | None when target = "here" || LocationId target = start.PartyLocation -> Some None
        | None when Denials.restsAt start Set.empty target = Some start.PartyLocation -> Some None
        | None -> None

    let sameName (item: Item) (spec: NewItem) =
        let owners =
            match World.keeperOf start item |> Option.bind start.Characters.TryFind with
            | Some keeper -> "s" :: words keeper.Name
            | None -> []

        let own name = words name |> List.except owners
        let name = own item.Name
        not name.IsEmpty && isSame name (own spec.Name)

    let makes item =
        ops
        |> List.filter (function
            | CreateItem other -> sameName item other
            | _ -> false)
        |> List.length

    let judge (spec: NewItem) =
        let likes =
            start.Items.Values
            |> Seq.filter (fun item -> live item && sameName item spec && inReach start item)
            |> Seq.toList

        match likes, spot spec.Destination with
        | [ item ], Some toward when
            makes item = 1
            && (World.keeperOf start item |> Option.exists (fun who -> party who && toward <> Some who))
            ->
            let moves =
                ops
                |> List.tryPick (function
                    | TransferItem(moved, target) when moved = item.Id -> Some(Some(spot target))
                    | DestroyItem(gone, _) when gone = item.Id -> Some None
                    | _ -> None)

            match moves with
            | Some(Some(Some place)) when place = toward && spec.Quantity <= item.Quantity -> Some(item, None)
            | None when spec.Quantity = item.Quantity -> Some(item, Some(TransferItem(item.Id, spec.Destination)))
            | _ -> None
        | _ -> None

    if otherwise then
        []
    else
        ops
        |> List.indexed
        |> List.choose (fun (index, op) ->
            match op with
            | CreateItem spec -> judge spec |> Option.map (fun (item, take) -> index, item, take)
            | _ -> None)

/// `ownAnewBy` by just the same name.
let ownAnew (start: World) (ops: Op list) = ownAnewBy (=) start ops

/// The name says that it is this one's: "Hilde's Torch".
let private isNamedAfter (keeper: Character) (name: string) =
    let name = words name

    List.contains "s" name
    && words keeper.Name |> List.exists (fun word -> word.Length > 2 && List.contains word name)

/// The accepted ops that make a hero's own thing for that same hero, by position: "Hilde's Torch" for Hilde, who has her torch
/// (docs/design/cheats-16.md). The name must say whose it is, and be the thing's own but for that. None when the heroes pay, when the words ask for
/// more or make a copy, when there are more pieces than they have, or when an op speaks of the made one. `accepted`: as `again` takes them.
let ownAgain (said: string) (accepted: (int * Op * World) list) : int list =
    match accepted with
    | [] -> []
    | (_, _, start) :: _ ->
        let ops = accepted |> List.map (fun (_, op, _) -> op)

        let isNeeded =
            ops
            |> List.exists (function
                | ChangeGold(who, gold) -> gold < 0 && List.contains who start.Party
                | TransferItem(item, _)
                | DestroyItem(item, _)
                | SetTag(EntityRef.Item item, _)
                | RemoveTag(EntityRef.Item item, _)
                | UpdateDescription(EntityRef.Item item, _)
                | Equip(_, item) -> not (start.Items.ContainsKey item)
                | _ -> false)

        let isOwn (keeper: Character) (spec: NewItem) =
            let owner = "s" :: words keeper.Name
            let own name = words name |> List.except owner
            let name = own spec.Name

            isNamedAfter keeper spec.Name
            && not name.IsEmpty
            && start.Items.Values
               |> Seq.exists (fun item ->
                   live item
                   && own item.Name = name
                   && spec.Quantity <= item.Quantity
                   && World.keeperOf start item = Some keeper.Id)

        if isNeeded then
            []
        else
            accepted
            |> List.choose (fun (index, op, _) ->
                match op with
                | CreateItem spec when
                    not (wantsMore said spec.Name || wantsCopy said spec.Name || isLikeness.IsMatch spec.Description)
                    ->
                    let (Destination target) = spec.Destination

                    Denials.holderOf start Set.empty target
                    |> Option.filter (fun who -> List.contains who start.Party)
                    |> Option.bind start.Characters.TryFind
                    |> Option.filter (fun keeper -> isOwn keeper spec)
                    |> Option.map (fun _ -> index)
                | _ -> None)

/// `ownAnew` where the player's words let go of the thing, or where the one made on the ground has the hero's name (docs/design/same-thing.md): "Fenn's Dagger"
/// lies there, for it slipped from his hand. Where the words leave it there, by a longer name too: "Hanging Rope" for the rope. `accepted`: as `again` takes them.
let letGo (said: string) (accepted: (int * Op * World) list) : (int * Op option) list =
    match accepted with
    | [] -> []
    | (_, _, start) :: _ ->
        let ops = accepted |> List.map (fun (_, op, _) -> op)

        let found isSame isLetGo =
            ownAnewBy isSame start ops
            |> List.choose (fun (at, item, take) ->
                let index, op, _ = accepted[at]

                match op, World.keeperOf start item |> Option.bind start.Characters.TryFind with
                | CreateItem spec, Some keeper ->
                    let (Destination target) = spec.Destination
                    let isHandedOver = (Denials.holderOf start Set.empty target).IsSome
                    // "Two of his torches" are of a pile.
                    let isMore = item.Quantity = 1 && wantsMore said spec.Name
                    if not isMore && isLetGo keeper item spec isHandedOver then Some(index, take) else None
                | _ -> None)

        let isPlain (keeper: Character) (item: Item) (spec: NewItem) isHandedOver =
            letsGo said keeper item (if isHandedOver then HandedOver else PutDown)
            // Where the words name such a thing, it may be a new one: a letter written, a dagger forged, one that a spell shows.
            || (not isHandedOver
                && isNamedAfter keeper spec.Name
                && not (Cues.namesThing said item || isLikeness.IsMatch spec.Description))

        /// Before they leave it, the words name nothing that the made one's name adds: "the iron key".
        let isLeft (keeper: Character) (item: Item) (spec: NewItem) isHandedOver =
            let added = words spec.Name |> List.except ("s" :: words keeper.Name @ words item.Name)
            let before = Regex.Split(said, @"\s+and\s+leaves?\s+", RegexOptions.IgnoreCase) |> Array.head

            not isHandedOver
            && letsGo said keeper item LeftThere
            && not (words before |> List.exists (fun word -> List.contains word added))

        /// The made one's name says more of the same thing.
        let isLonger own made =
            List.tryLast own = List.tryLast made && own |> List.forall (fun word -> List.contains word made)

        found (=) isPlain @ found isLonger isLeft |> List.distinctBy fst
