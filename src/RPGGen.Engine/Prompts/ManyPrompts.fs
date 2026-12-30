/// How many of a hero's pile go (#582, docs/design/one-of-many.md). Core/Rules/OneOfMany.fs says which piles are asked about and what
/// an answer does.
module RPGGen.Engine.ManyPrompts

open RPGGen.Core

let rule =
    "You help run a D&D storybook game. You read what happens on one page and say how many of a pile of things go."

let private option (pile: Item) (count: OneOfMany.Count) =
    match count with
    | OneOfMany.Count.Some 1 -> $"1 of the {pile.Quantity}: a single one"
    | OneOfMany.Count.Some number -> $"{number} of the {pile.Quantity}"
    | OneOfMany.Count.All ->
        $"all {pile.Quantity}: every one of them, or the words speak of them together and of no number"
    | OneOfMany.Count.NotSaid -> "some and not all, but the words do not say how many"

/// `op`: what the answer does with the pile.
let question (world: World) (input: string) (beat: string) (op: Op) (pile: Item) (order: OneOfMany.Count list) =
    let letters = Creatures.letters order.Length

    let holder =
        match pile.Holder with
        | HeldBy who -> Slice.name world who
        | _ -> "The party"

    let goes =
        match op with
        | TransferItem(_, Destination toward) when world.Characters.ContainsKey(CharacterId toward) ->
            $"go to {Slice.name world (CharacterId toward)}"
        | TransferItem(_, Destination toward) when world.Items.ContainsKey(ItemId toward) ->
            $"go into the {world.Items[ItemId toward].Name}"
        | TransferItem _ -> $"does {holder} leave there"
        | _ -> "are used up or lost"

    [ yield $"The player wrote: {input}"
      yield $"What happens: {beat}"
      yield $"Before this page {holder} has {pile.Name} x{pile.Quantity}."
      yield $"On this page, how many of the {pile.Quantity} {goes}?"
      yield! List.zip letters order |> List.map (fun (letter, count) -> $"{letter}: {option pile count}")
      yield $"""Answer with one letter: {String.concat ", " letters}.""" ]
    |> String.concat "\n"
