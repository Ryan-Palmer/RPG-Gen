/// The question about somebody whom the party has tied up, or may have (docs/design/bound.md). Core's Prisoners.fs says who is
/// asked about and what an answer does.
module RPGGen.Engine.BoundPrompts

open RPGGen.Core

let rule =
    "You help run a D&D storybook game. You read what happens on one page and say how things stand with one person when the page ends."

let private option (isBound: bool) (heroes: string) (name: string) (state: Prisoners.State) =
    match state, isBound with
    | Prisoners.State.With, _ -> $"tied up: {name}'s hands or body are bound by {heroes}, and {name} is still with them"
    | Prisoners.State.Left, _ ->
        $"tied up and left: {name} is still bound by {heroes}, and they have gone away without {name}"
    | Prisoners.State.Free, true ->
        $"loose: the ropes are off {name}, who was let go or got away, and nobody has taken {name} over"
    | Prisoners.State.Free, false ->
        $"not tied up by {heroes}: it is only said, planned, asked or tried, it is undone again, somebody or something else is tied, or {name} is only held, hurt, watched or shut in"
    | Prisoners.State.Handed, _ -> $"handed over: somebody who is not of the party has taken {name} into their keeping"

let question
    (heroes: string list)
    (isBound: bool)
    (name: string)
    (input: string)
    (beat: string)
    (order: Prisoners.State list)
    =
    let letters = Prisoners.letters order.Length
    let party = Names.joinAnd heroes

    [ yield $"The heroes: {party}."
      yield
          if isBound then
              $"When the page begins, {name} is the heroes' prisoner, tied up by them."
          else
              $"When the page begins, {name} is not tied up by the heroes."
      yield $"The player wrote: {input}"
      yield $"What happens: {beat}"
      yield $"When the page ends, how do things stand with {name}? What happens counts before what the player wrote."
      yield!
          List.zip letters order
          |> List.map (fun (letter, state) -> $"{letter}: {option isBound party name state}")
      yield $"""Answer with one letter: {String.concat ", " letters}.""" ]
    |> String.concat "\n"
