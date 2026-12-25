/// The placed question (#455, #450, docs/design/picked-up-put-down.md): where one thing is when the page is over, by the
/// player's line and the plan. Core/Rules/Placed.fs says which things are asked about and what an answer does.
module RPGGen.Engine.PlacedPrompts

open RPGGen.Core

let rule =
    "You help run a D&D storybook game. You read what happens on one page and say where one thing is when the page is over."

let private option (world: World) (thing: Item) (spot: Placed.Spot) =
    match spot with
    | Placed.With who ->
        let name = Slice.name world who

        $"with {name}: in {name}'s hands, worn or carried, also when {name} only holds one end of it, uses it, or put it down and took it up again"
    | Placed.Lies when thing.Holder.IsHeldBy ->
        "no hero has it: a hero dropped it, threw it away, or set it down and left it there"
    | Placed.Lies -> "no hero has it: it still lies, stands or hangs in the place"
    | Placed.Unsaid -> "somebody else has it, it is used up, or the text does not say"

let private start (world: World) (thing: Item) =
    match thing.Holder with
    | HeldBy who -> $"{Slice.name world who} has it"
    | _ -> "it lies in the place, and no hero has it"

let question (world: World) (input: string) (beat: string) (thing: Item) (order: Placed.Spot list) =
    let letters = Creatures.letters order.Length

    [ yield $"The player wrote: {input}"
      yield $"What happens: {beat}"
      yield $"""The heroes: {Handed.members world |> List.map _.Name |> String.concat ", "}."""
      yield $"The thing: {thing.Name}. Before this page, {start world thing}."
      yield
          $"When this is over, where is the {thing.Name}? What happens decides: a hero who tries to take it and fails does not have it, and one who only looks at it where it lies does not either."
      yield! List.zip letters order |> List.map (fun (letter, spot) -> $"{letter}: {option world thing spot}")
      yield $"""Answer with one letter: {String.concat ", " letters}.""" ]
    |> String.concat "\n"
