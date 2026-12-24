/// The words of ordinary ties (#276, docs/design/ordinary-ties.md).
module RPGGen.Engine.TiePrompts

open RPGGen.Core

/// A tie as a statement about two names.
let words (kind: TieKind) (first: string) (second: string) =
    match kind with
    | TieKind.Family -> $"{first} and {second} are cousins"
    | TieKind.Friends -> $"{first} and {second} are old friends"
    | TieKind.Neighbours -> $"{first} and {second} were neighbours for years"

let rule =
    "You help run a D&D storybook game. You give the people of the story ordinary ties, the kind that everyone has in life: a cousin, an old friend, a neighbour."

/// Each order the answers are listed in.
let orders =
    let words = (Ties.kinds |> List.map fst) @ [ Ties.group; Ties.none ]
    [ words; List.rev words ]

let private about (role: string) (wants: string option) =
    match wants with
    | Some wants -> $"{role.TrimEnd('.')}. Wants: {wants}"
    | None -> role

/// Is this one living person? Asked of whom somebody may know, before how they know each other.
let onePerson (name: string) (role: string) (wants: string option) (order: string list) =
    let options =
        Map
            [ "YES", $"{name} is one living person"
              "NO", $"{name} is a group of people, or is dead, a spirit, a machine or a beast" ]

    String.concat
        "\n"
        [ yield $"{name}: {about role wants}"
          yield $"Is {name} one living person?"
          yield! QuestionPrompts.optionLines options order
          yield QuestionPrompts.oneWord order ]

/// How do these two know each other? Told of the two people only, never of the plot.
let question (world: World) (person: Character) (other: CastEntry) (order: string list) =
    let options =
        Map
            [ for word, kind in Ties.kinds do
                  word, words kind person.Name other.Name
              Ties.group,
              $"{person.Name} or {other.Name} is not one living person: a group of people, the dead, a spirit, a machine or a beast"
              Ties.none, "each is one living person, but who they are speaks against every such tie" ]

    String.concat
        "\n"
        [ yield $"{person.Name}: {about person.Concept (Ties.aimOf world person)}"
          yield $"{other.Name}: {about other.Role other.Wants}"
          yield "Which of these could plainly be true of the two of them, and surprise nobody who knows them?"
          yield! QuestionPrompts.optionLines options order
          yield QuestionPrompts.oneWord order ]

/// The Resolver's note of the ties this page may use (Ties.toTell). Empty with none, so the request is then as before.
let note (world: World) (pages: Page list) (input: string) =
    match Ties.toTell world pages input with
    | [] -> ""
    | ties ->
        "\n\nWHO THEY KNOW (ordinary life, no part of the plot. Leave it out unless the party is talking with that person and the talk comes near to family, friends, home or the past; then they may say it in passing. Nothing more is known of the other person: add nothing about them):\n"
        + String.concat
            "\n"
            [ for tie in ties do
                  let who = $"{tie.Who.Name} [{Id.character tie.Who.Id}]"
                  let other = if tie.Here then tie.Other else $"{tie.Other} (not here)"
                  $"- {words tie.Kind who other}" ]
