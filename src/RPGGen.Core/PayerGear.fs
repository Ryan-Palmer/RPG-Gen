/// The payer's gear goes along with the payment (#280, docs/design/payer-gear.md): beside an honest payment the Resolver
/// sometimes hands over a thing of the payer's that nobody offered. A side question (QuestionPrompts.gearQuestion: HAND,
/// KEEP or UNCLEAR, from the player's words, two option orders) asks about each such thing, and a clear KEEP drops the
/// handover.
module RPGGen.Core.PayerGear

/// A thing its owner, who pays in the same answer, hands to someone outside the party.
type Handover =
    { Item: Item
      Giver: Character
      Taker: Character }

/// The handover to ask about in this op of an answer: a member's own thing going to someone outside the party, when the
/// answer charges that member and the player's words do not name the thing. A named thing is given or sold (#274).
let asked (world: World) (input: string) (ops: Op list) (op: Op) : Handover option =
    let holderOf target = Denials.holderOf world Set.empty target |> Option.bind world.Characters.TryFind

    let inParty (character: Character) = List.contains character.Id world.Party

    let charged (character: Character) = ops |> List.exists (fun op -> Op.payer op = Some character.Id)

    match op with
    | TransferItem(id, Destination target) ->
        match world.Items.TryFind id, holderOf (Id.item id), holderOf target with
        | Some item, Some giver, Some taker when
            inParty giver && not (inParty taker) && charged giver && not (Cues.namesThing input item)
            ->
            Some
                { Item = item
                  Giver = giver
                  Taker = taker }
        | _ -> None
    | _ -> None

/// UNCLEAR leaves the handover in the answer, as HAND does. HAND and KEEP are each one token of Gemma's; GIVES and KEEPS
/// begin with a lone letter, which the odds do not read (Llm.parseOdds).
let answers = [ "HAND"; "KEEP"; "UNCLEAR" ]

/// The sale rule's: a lost gift costs more than a missed stray.
let private threshold = Sales.threshold

/// HAND in every order, by at least the threshold: the words themselves hand it over (#587).
let isHanded (odds: Map<string, float> option list) = Odds.allAtLeast threshold answers "HAND" odds

/// KEEP in every order, by at least the threshold. Missing odds are no answer.
let isKept (odds: Map<string, float> option list) = Odds.allAtLeast threshold answers "KEEP" odds
