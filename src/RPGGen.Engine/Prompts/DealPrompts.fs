/// The plain-deal question (#605, docs/design/plain-deal.md): does the act only take what already stands, or try for something else?
module RPGGen.Engine.DealPrompts

open System
open RPGGen.Core

let rule =
    "You help run a D&D 5e storybook game. By the rules, the Dungeon Master calls for a dice roll only when a character could fail. You read what already stands between the characters, and say whether an act only takes that, or tries for something else."

/// What stands, and what the two answers mean for it.
let private told (standing: PlainDeal.Standing) =
    match standing with
    | PlainDeal.ForSale(seller, wares) ->
        let priced = wares |> List.map (fun (name, price) -> $"{name} for {Gold.words price}")

        $"""{seller} keeps a shop and sells: {String.Join("; ", priced)}.""",
        "the hero buys this now: pays the price or more, or takes it as bought, though the words name no sum",
        $"the hero only asks whether it is for sale or what it costs, bargains, offers less, wants it free or on credit, sells or returns something, or wants anything else of {seller}"
    | PlainDeal.Due(from, promises) ->
        let owed =
            promises
            |> List.map (fun (gold, deed) ->
                let what = if gold > 0 then Gold.words gold else "a thing"
                $"{what} for {deed}")

        $"""{from} promised the heroes {String.Join("; ", owed)}. The heroes have done it, and are not paid yet.""",
        "the hero gives or shows what was asked for, or asks for the pay that was promised, and no more",
        $"the hero wants more than was promised, or something else, or wants {from} to come along, tell something or do something"
    | PlainDeal.Yielded foes ->
        $"""The heroes have beaten {String.Join(" and ", foes)}, who are dead or gave up, and do not resist.""",
        "the hero searches these beaten ones or takes what they carry",
        "the hero searches a place, a thing or somebody else, looks out for something, questions or tricks them, or does anything else"

let question (input: string) (actor: string) (intent: string) (standing: PlainDeal.Standing) (order: string list) =
    let stands, same, push = told standing
    let options = Map [ "SAME", same; "PUSH", push ]

    String.Join(
        "\n",
        [ yield $"WHAT STANDS: {stands}"
          yield $"THE PLAYER WRITES: {input}"
          yield $"THE ACT OF {actor}: {intent}"
          yield ""
          yield $"Does this act of {actor} only take what stands?"
          yield! QuestionPrompts.optionLines options order
          yield QuestionPrompts.oneWord order ]
    )

let orders = [ PlainDeal.words; List.rev PlainDeal.words ]
