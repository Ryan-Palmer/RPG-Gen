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

        let live (item: Item) = not (item.Tags.Contains "destroyed")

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

        let inReach (item: Item) =
            match Denials.holderOf start Set.empty (Id.item item.Id) with
            | Some who ->
                start.Characters.TryFind who |> Option.exists (fun person -> person.Location = start.PartyLocation)
            | None -> Denials.restsAt start Set.empty (Id.item item.Id) = Some start.PartyLocation

        let another (name: string) =
            outside
            |> List.exists (fun item ->
                live item && not (touched.Contains item.Id) && alike item.Name name && inReach item)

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
