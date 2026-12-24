/// The gains a page asked for and the party did not get (#309, docs/design/refused-gains.md): the beat and the summary are
/// written with the ops, before the rules refuse any, so they may still tell of coin handed over that nobody has.
module RPGGen.Core.LostGains

/// One gain the rules refused, first answer or kept, that the page did not give the party in any other way.
[<RequireQualifiedAccess>]
type Lost =
    | Coin of who: CharacterId * cp: int
    | Item of who: CharacterId * name: string
    /// Someone's word to reward the party later: coin in copper, or the name of a thing.
    | Promise of from: CharacterId * cp: int * item: string option

/// The answer's ops the rules accepted, by position (two equal ops are two).
let private standing (requested: Op list) (rejected: Rejection list) =
    rejected
    |> List.fold
        (fun (left: Op list) rejection ->
            match left |> List.tryFindIndexBack ((=) rejection.Op) with
            | Some index -> List.removeAt index left
            | None -> left)
        requested

/// What is left of a page's refused gains. `before`: the world before the page; `after`: at its end; `requested` and
/// `rejected`: the kept answer; `first`: what was refused of the first answer, when there was a repair.
///
/// Not lost: coin or an item where the page paid the party in coin or by a promise kept (a duplicate of the same reward,
/// or a repair that put it right); a thing of that name the party holds at the end; a promise from someone who owes the
/// party one, or of a thing the party holds. Nor a promise refused for its own shape and not because the page said no to it
/// (`Denials.isDenial`, or the page limit): the offer was the story's, only its record failed.
let ofPage (before: World) (after: World) (requested: Op list) (rejected: Rejection list) (first: Rejection list) =
    let party who = List.contains who after.Party
    let holder target = Denials.holderOf after Set.empty target
    let nameOf (item: ItemId) = after.Items.TryFind item |> Option.map _.Name |> Option.defaultValue (Id.item item)

    let holds (name: string) =
        after.Items.Values
        |> Seq.exists (fun item ->
            Slug.ofName item.Name = Slug.ofName name && holder (Id.item item.Id) |> Option.exists party)

    let owes who = Promises.opened after |> List.exists (fun promise -> promise.From = who)

    let paid =
        standing requested rejected
        |> List.exists (function
            | ChangeGold(who, cp) -> cp > 0 && party who
            | PayPromise _ -> true
            | _ -> false)

    let toMember (Destination target) = holder target |> Option.filter party

    let lost (rejection: Rejection) =
        match rejection.Op with
        | ChangeGold(who, cp) when cp > 0 && party who && not paid -> [ Lost.Coin(who, cp) ]
        | CreateItem spec when not (holds spec.Name) && not (paid && spec.Category = ItemCategory.Treasure) ->
            toMember spec.Destination |> Option.map (fun who -> Lost.Item(who, spec.Name)) |> Option.toList
        | TransferItem(item, toward) when not (holds (nameOf item)) ->
            let treasure = after.Items.TryFind item |> Option.exists _.Kind.IsTreasure

            if paid && treasure then
                []
            else
                toMember toward |> Option.map (fun who -> Lost.Item(who, nameOf item)) |> Option.toList
        | PayPromise(_, receiver, cp, items) when not paid && party receiver ->
            [ if cp > 0 then
                  Lost.Coin(receiver, cp)
              for item in items do
                  if not (holds (nameOf item)) then
                      Lost.Item(receiver, nameOf item) ]
        | PromiseReward(from, cp, item, _) when
            rejection.Errors |> List.exists Denials.isDenial
            && not (party from)
            && not (owes from)
            && not (item |> Option.exists (nameOf >> holds))
            ->
            [ Lost.Promise(from, cp, item |> Option.map nameOf) ]
        | _ -> []

    // Things the party already held before the page are no gain of it, whoever ends up with them.
    let theirs =
        function
        | Lost.Item(_, name) ->
            before.Items.Values
            |> Seq.exists (fun item ->
                Slug.ofName item.Name = Slug.ofName name
                && Denials.holderOf before Set.empty (Id.item item.Id) |> Option.exists party)
        | _ -> false

    rejected @ first |> List.collect lost |> List.filter (theirs >> not) |> List.distinct

/// The event is a change code made, and not a line the answer wrote about the page (a fact, lore, a tag, a note, a
/// description): on a page with a lost gain such a line may tell of it too ("the party now carries a fortune").
let isChange (event: Event) =
    match event with
    | FactSet _
    | LoreAdded _
    | TagSet _
    | QuestNoted _
    | DescriptionUpdated _ -> false
    | _ -> true

/// Each lost gain as one plain sentence, for the storyteller and, when the rewrite fails, for the page itself.
let told (world: World) (lost: Lost list) : string list =
    let nameOf id = world.Characters.TryFind id |> Option.map _.Name |> Option.defaultValue (Id.character id)

    // "the Lamp", but "Tam's Purse".
    let thing (name: string) = if name.Contains "'s " || name.Contains "’s " then name else $"the {name}"

    lost
    |> List.map (function
        | Lost.Coin(who, cp) -> $"{nameOf who} did not get {Legality.money cp}."
        | Lost.Item(who, name) -> $"{nameOf who} did not get {thing name}."
        | Lost.Promise(from, cp, item) ->
            let what = item |> Option.map thing |> Option.defaultValue (Legality.money cp)
            $"{nameOf from} did not promise the party {what}.")
    |> List.distinct

/// `text` with the sentences after it; `text` itself when there are none.
let toldAfter (sentences: string list) (text: string) =
    String.concat " " ((if text = "" then [] else [ text ]) @ sentences)
