/// The question whether the player's words share out the coin of a purse (docs/design/split-purse.md).
module RPGGen.Engine.SplitPrompts

open System
open RPGGen.Core

let rule =
    "You help run a D&D storybook game. The heroes have a purse or a heap of coin. You read what the player wrote and say whether its coin is taken out now, and who gets it."

let question (world: World) (input: string) (purse: Item) (order: string list) =
    let sharers = SplitPurse.sharers world |> List.map _.Name
    let heroes = String.concat ", " sharers

    let where =
        match World.keeperOf world purse with
        | Some who when List.contains who world.Party -> $"{World.characterName world who} has it"
        | _ -> "It lies here"

    let options =
        Map
            [ "EVERY",
              $"the coin is shared out now in {sharers.Length} equal parts, one each for {heroes}, and nobody else gets any"
              "ONE", "one hero takes all the coin out now, for themselves"
              "OTHER",
              $"anybody other than {heroes} gets some of the coin or all of it, also when the heroes share the rest or everybody gets the same"
              "NO",
              "anything else: they only count it, look at it, keep it shut or carry it, talk of sharing it or will do it later, or share it between only some of them" ]

    String.Join(
        "\n",
        [ yield $"The player wrote: {input}"
          yield $"The heroes: {heroes}."
          yield $"The purse: {purse.Name}. {purse.Description} {where}."
          yield "What happens now with the coin in it?"
          yield! QuestionPrompts.optionLines options order
          yield QuestionPrompts.oneWord order ]
    )
