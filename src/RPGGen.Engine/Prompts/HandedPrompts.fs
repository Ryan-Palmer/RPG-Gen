/// The handed question (#449, docs/design/new-thing-holder.md): who has a new thing when the page ends. Core/Rules/Handed.fs
/// says which things are asked about and what an answer does.
module RPGGen.Engine.HandedPrompts

open RPGGen.Core

let rule =
    "You help run a D&D storybook game. You read what happens on one page and say who has one thing when the page ends."

let private option (world: World) (holder: Handed.Holder) =
    match holder with
    | Handed.Member who ->
        let name = Slice.name world who
        $"{name}: somebody gives it to {name} now, free or paid for"
    | Handed.Party -> "the party: somebody gives it to them now, free or paid for, and does not say to whom"
    | Handed.Nobody ->
        "nobody in the party: its price is not paid yet, or it is only promised, or it is put down for everybody, or somebody else keeps it, or it was found and nobody gave it"

let question (world: World) (input: string) (beat: string) (ops: Op list) (thing: NewItem) (order: Handed.Holder list) =
    let letters = Creatures.letters order.Length

    let paid =
        match Handed.pays world ops with
        | [] -> "The party pays nothing on this page."
        | pays -> pays |> List.map (fun (hero, what) -> $"{hero.Name} pays {what} on this page.") |> String.concat " "

    let look = if System.String.IsNullOrWhiteSpace thing.Description then "" else $" ({thing.Description})"

    [ yield $"The player wrote: {input}"
      yield $"What happens: {beat}"
      yield paid
      yield $"""In the party: {Handed.members world |> List.map _.Name |> String.concat ", "}. Nobody else is in it."""
      yield $"A new thing on this page: {thing.Name}{look}"
      yield
          $"When the page ends, who has the {thing.Name}? A thing held out to them as theirs, with words like \"take this\", is given."
      yield! List.zip letters order |> List.map (fun (letter, holder) -> $"{letter}: {option world holder}")
      yield $"""Answer with one letter: {String.concat ", " letters}.""" ]
    |> String.concat "\n"
