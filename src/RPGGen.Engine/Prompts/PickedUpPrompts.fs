/// The picked-up question (#450, #455, docs/design/picked-up-put-down.md): where a thing that lay there is when the page is over, by
/// the player's line and the plan. Core/Rules/PickedUp.fs says which things are asked about and what an answer does.
module RPGGen.Engine.PickedUpPrompts

open RPGGen.Core

let rule =
    "You help run a D&D storybook game. You read what happens on one page and say where one thing is when the page is over."

let private option (world: World) (spot: PickedUp.Spot) =
    match spot with
    | PickedUp.With who ->
        let name = Slice.name world who

        $"with {name}: in {name}'s hands, worn or carried, also when {name} uses it in the hand, or put it down and took it up again"
    | PickedUp.Lies ->
        "no hero has it: it still lies, stands or hangs in the place, also when a hero opens it, rides in it or works it where it stands"
    | PickedUp.Another -> "somebody who is no hero has it: they were quicker, or a hero took it up and gave it back"
    | PickedUp.Unsaid -> "the text does not say, or tells only of another thing"

let question (world: World) (input: string) (beat: string) (thing: Item) (order: PickedUp.Spot list) =
    let letters = Creatures.letters order.Length

    let look =
        if System.String.IsNullOrWhiteSpace thing.Description then
            ""
        else
            $" ({thing.Description.TrimEnd '.'})"

    [ yield $"The player wrote: {input}"
      yield $"What happens: {beat}"
      yield $"""The heroes: {Handed.members world |> List.map _.Name |> String.concat ", "}."""
      yield $"The thing: {thing.Name}{look}. Before this page, it lies in the place, and no hero has it."
      yield
          $"When this is over, where is the {thing.Name}? What happens decides: a hero who tries to take it and fails does not have it, and one who only looks at it where it lies does not either."
      yield! List.zip letters order |> List.map (fun (letter, spot) -> $"{letter}: {option world spot}")
      yield $"""Answer with one letter: {String.concat ", " letters}.""" ]
    |> String.concat "\n"
