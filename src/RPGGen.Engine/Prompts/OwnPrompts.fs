/// Whose a thing is that the answer makes, when a hero here holds one of the same name (#582, docs/design/whose-is-it.md).
/// Core/Rules/FoundTwice.fs says which are asked about (`ownAnew`) and what an answer does.
module RPGGen.Engine.OwnPrompts

open RPGGen.Core

let rule =
    "You help run a D&D storybook game. You read what happens on one page and say whether a thing in it is a hero's own one or another."

[<Struct>]
type Whose =
    | Own
    | Other

let word whose =
    match whose with
    | Own -> "OWN"
    | Other -> "OTHER"

let orders = [ [ Own; Other ]; [ Other; Own ] ]

/// `holder`: the hero who has `item` before the page. `toward`: who has the made one; None for one that is only there.
let question
    (input: string)
    (beat: string)
    (holder: string)
    (item: Item)
    (made: NewItem)
    (toward: string option)
    order
    =
    let look (text: string) = if System.String.IsNullOrWhiteSpace text then "" else $" ({text.Trim()})"

    let where =
        match toward with
        | Some who -> $"with {who}"
        | None -> "in the scene, in nobody's hands"

    let option whose =
        match whose with
        | Own ->
            $"{holder}'s own {item.Name}. It has left {holder} on this page: given, lent, put down, dropped, slipped away, thrown or taken"
        | Other ->
            $"another {item.Name}. {holder} still has the first one, or keeps it out of sight, or nothing says that it left {holder}"

    [ yield $"The player wrote: {input}"
      yield $"What happens: {beat}"
      yield $"Before this page {holder} has one {item.Name}{look item.Description}."
      yield $"When the page ends there is a {made.Name}{look made.Description} {where}."
      yield "Which one is it? Two things of one name may look alike, so go by what happens, not by the looks."
      yield! order |> List.map (fun whose -> $"{word whose}: {option whose}")
      yield $"""Answer with one word: {order |> List.map word |> String.concat " or "}.""" ]
    |> String.concat "\n"
