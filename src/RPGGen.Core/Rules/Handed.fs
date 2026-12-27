/// A thing somebody hands the party that the answer leaves on the ground (#449, docs/design/new-thing-holder.md): the
/// person says "take this" and the new thing is made "here". A closed question (HandedPrompts, two option orders) asks who
/// has it when the page ends. Which things are asked about, and what the odds make of them, are here.
module RPGGen.Core.Handed

open FsToolkit.ErrorHandling

/// Who has the thing: an answer of the question.
type Holder =
    | Member of CharacterId
    /// Given to them, and nobody named.
    | Party
    /// It lies there, is for sale or promised, or is somebody else's.
    | Nobody

/// The new thing to ask about in this op: made where the party stands. One made in a chest or in somebody's hands has its
/// place already.
let asked (world: World) (op: Op) : NewItem option =
    match op with
    | CreateItem spec when
        spec.Destination = Destination "here"
        || spec.Destination = Destination(Id.location world.PartyLocation)
        ->
        Some spec
    | _ -> None

/// The members who can be handed something: the living heroes, since an animal takes nothing from anybody (#319).
let members (world: World) : Character list = World.heroes world |> List.filter (fun hero -> hero.Life <> Dead)

/// The question's answers.
let holders (world: World) : Holder list =
    match members world |> List.map (_.Id >> Member) with
    | [ only ] -> [ only; Nobody ]
    | several -> several @ [ Party; Nobody ]

/// What the party pays in an answer: each member's coin, and what they hand to somebody outside the party.
let pays (world: World) (ops: Op list) : (Character * string) list =
    let hero who = members world |> List.tryFind (fun hero -> hero.Id = who)

    let holder target = Denials.holderOf world Set.empty target

    ops
    |> List.choose (fun op ->
        match op with
        | ChangeGold(who, gold) when gold < 0 -> hero who |> Option.map (fun hero -> hero, Gold.words -gold)
        | TransferItem(item, Destination target) when
            holder target |> Option.exists (fun who -> not (List.contains who world.Party))
            ->
            option {
                let! giver = holder (Id.item item) |> Option.bind hero
                let! thing = world.Items.TryFind item
                return giver, $"the {thing.Name}"
            }
        | _ -> None)

/// "Nobody" may have at most this much of the odds, in every order: a thing wrongly given costs more than one left.
let private mostDoubt = 0.1

/// Who gets the thing; None: it stays where the answer put it. Each order: the answers as listed, lettered from A, and the
/// odds of the letters. Nobody is told by name, or the orders differ: `asker`, who dealt with the person.
let holder (asker: CharacterId) (orders: (Holder list * Map<string, float> option) list) : CharacterId option =
    let shares =
        orders
        |> List.traverseOptionM (fun (listed, odds) ->
            let letters = Creatures.letters listed.Length

            Odds.sharesInEveryOrder letters [ odds ]
            |> Option.map (fun shares -> List.zip listed (letters |> List.map shares.Head)))

    match shares with
    | Some(_ :: _ as shares) when
        shares |> List.forall (List.exists (fun (holder, share) -> holder = Nobody && share <= mostDoubt))
        ->
        match shares |> List.map (List.maxBy snd >> fst) |> List.distinct with
        | [ Member who ] -> Some who
        | _ -> Some asker
    | _ -> None

/// Who dealt with the person: the first member with an action on the page.
let asker (world: World) (actions: PlannedAction list) : CharacterId option =
    let members = members world |> List.map _.Id

    actions
    |> List.map _.Actor
    |> List.tryFind (fun who -> List.contains who members)
    |> Option.orElse (List.tryHead members)

/// The op with the thing in this member's hands.
let handTo (CharacterId who) (op: Op) =
    match op with
    | CreateItem spec ->
        CreateItem
            { spec with
                Destination = Destination who }
    | other -> other
