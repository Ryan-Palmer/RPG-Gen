/// Which of two like things an answer means (#582, docs/design/which-thing.md). Mira takes the lantern from the mill's post, and the answer moves
/// the one in Bram's hand; Bram gives Joss his stolen lantern back, and the answer hands over Bram's own beside it.
module RPGGen.Core.WhichThing

open System.Text.RegularExpressions

type Meant =
    {
        Ops: Op list
        /// What to tell of a thing that stays where it was; "" when there is nothing to tell.
        Told: string
    }

let private words (name: string) =
    (Slug.ofName name).Split '-'
    |> Array.toList
    |> List.filter (fun word -> not (List.contains word [ "the"; "a"; "of"; "" ]))

/// "Lantern" and "Hooded Lantern", not "Silver Ring" and "Silver Plate".
let private alike (left: Item) (right: Item) =
    match words (Cues.ownName left), words (Cues.ownName right) with
    | [], _
    | _, [] -> false
    | left, right ->
        List.last left = List.last right
        && (Set.isSubset (Set.ofList left) (Set.ofList right)
            || Set.isSubset (Set.ofList right) (Set.ofList left))

let private isIn (pattern: string) (text: string) = Regex.IsMatch(text, pattern, RegexOptions.IgnoreCase)

/// The last word of its name, as a pattern.
let private noun (item: Item) = words item.Name |> List.last |> Regex.Escape

/// The words take one such thing from where it is: "unhooks the lantern from the post". Not from a pack, for that may be a hero's.
let private isTakenFromPlace (said: string) (item: Item) =
    let ownPlaces =
        "(?:packs?|backpacks?|bags?|satchels?|saddlebags?|belts?|pouch(?:es)?|gear|things|hands?|horse|mule|donkey|dog|cart|body|corpse)"

    isIn
        $@"\bthe\s+(?:\w+\s+)?{noun item}\s+(?:(?:down|up)\s+)?(?:from|off)\s+(?:of\s+)?(?:the|its|that|a)\s+(?!(?:\w+\s+)?{ownPlaces}\b)\w+"
        said

let private isMoreThanOne (said: string) (item: Item) =
    isIn $@"\b(?:{noun item}s|both|another|second|two|too|also|as\s+well|each|own)\b" said

/// The answer with the thing that the words mean. `said`: the player's words.
let settle (world: World) (said: string) (ops: Op list) : Meant =
    let party who = List.contains who world.Party
    let live (item: Item) = not (item.Tags.Contains "destroyed")
    let holder (item: Item) = Denials.holderOf world Set.empty (Id.item item.Id)
    let isOurs item = holder item |> Option.exists party

    let isHere item =
        match holder item with
        | Some who ->
            world.Characters.TryFind who |> Option.exists (fun person -> person.Location = world.PartyLocation)
        | None -> Denials.restsAt world Set.empty (Id.item item.Id) = Some world.PartyLocation

    let isTouched (item: Item) =
        ops
        |> List.exists (function
            | TransferItem(id, _)
            | DestroyItem(id, _) -> id = item.Id
            | _ -> false)

    /// A hero's own thing goes to another hero, and the words take one like it from a place here: that one, when just one lies or is held there.
    /// Not when the words name the hero who has it.
    let instead op =
        match op with
        | TransferItem(id, (Destination target as toward)) ->
            match world.Items.TryFind id, Denials.holderOf world Set.empty target with
            | Some own, Some taker when
                party taker && isOurs own && holder own <> Some taker && isTakenFromPlace said own
                ->
                let isHolderNamed =
                    holder own
                    |> Option.bind world.Characters.TryFind
                    |> Option.exists (fun hero -> Cues.namesSomeone hero.Name (Id.character hero.Id) said)

                let others =
                    world.Items.Values
                    |> Seq.filter (fun item ->
                        live item
                        && not (item.Tags.Contains "hidden")
                        && isHere item
                        && not (isOurs item)
                        && alike item own)
                    |> Seq.toList

                match others with
                | [ other ] when not isHolderNamed && not (isTouched other) -> TransferItem(other.Id, toward)
                | _ -> op
            | _ -> op
        | _ -> op

    /// A hero's own thing goes to somebody beside the like one that a quest has the heroes bring them, and the words give one.
    let isGivenBeside op =
        match op with
        | TransferItem(id, (Destination target as toward)) ->
            match world.Items.TryFind id, Denials.holderOf world Set.empty target with
            | Some own, Some taker when
                not (party taker)
                && isOurs own
                && not (QuestPaid.isAwaited world taker own)
                && not (isMoreThanOne said own)
                ->
                ops
                |> List.exists (function
                    | TransferItem(other, place) when other <> id && place = toward ->
                        world.Items.TryFind other
                        |> Option.exists (fun other ->
                            isOurs other && alike other own && QuestPaid.isAwaited world taker other)
                    | _ -> false)
            | _ -> false
        | _ -> false

    let kept, others = ops |> List.partition isGivenBeside

    { Ops = others |> List.map instead
      Told =
        kept
        |> List.choose (function
            | TransferItem(id, _) ->
                world.Items.TryFind id
                |> Option.bind (fun item ->
                    holder item
                    |> Option.bind world.Characters.TryFind
                    |> Option.map (fun hero -> $"The {item.Name} stays with {hero.Name}."))
            | _ -> None)
        |> List.distinct
        |> String.concat " " }
