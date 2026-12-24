/// The questions about roads (#348, docs/design/travel.md section 13): how long a new way is, whether its land is rough,
/// and where the player's words send the party. Closed choices, answered by one word and read from its odds.
module RPGGen.Engine.RoadPrompts

open System
open RPGGen.Core
open RPGGen.Engine.QuestionPrompts

let private described (name: string) (description: string) =
    if String.IsNullOrWhiteSpace description then name else $"{name}. {description}"

let private wayLines (from: string * string) (toward: string * string) (label: string) (beat: string) =
    [ $"One place: {from ||> described}"
      $"Another place: {toward ||> described}"
      $"The way between them: {label}"
      $"What happened: {beat}" ]

let lengthRule =
    "You help run a D&D storybook game. You read about two places and the way between them, and say how long the way is on foot."

let lengthQuestion from toward label beat (order: string list) =
    let options =
        Map
            [ "STEPS", "a few minutes: in the same building, cave, ship, street or yard, or right beside it"
              "WALK", "up to an hour"
              "ROAD", "hours: more than an hour, but there before night"
              "DAYS", "more than a day, with a night on the way" ]

    String.concat
        "\n"
        [ yield! wayLines from toward label beat
          yield $"How long does it take to walk from {fst from} to {fst toward}?"
          yield! optionLines options order
          yield oneWord order ]

let roughRule =
    "You help run a D&D storybook game. You read about two places and the way between them, and say whether the way is hard going."

let roughQuestion from toward label beat (order: string list) =
    let options =
        Map
            [ "YES", "hard going: forest, swamp, snow, sand, rubble or mountain"
              "NO", "easy going: a road, a beaten track, fields or open grass" ]

    String.concat
        "\n"
        [ yield! wayLines from toward label beat
          yield $"Is the way from {fst from} to {fst toward} hard going on foot?"
          yield! optionLines options order
          yield oneWord order ]

let goingRule =
    "You help run a D&D storybook game. You read the player's words and say whether the whole party sets out now, and for which place."

/// `places`: each place's answer word, name and description ("" if the party knows only its name).
let goingQuestion (here: string) (places: (string * string * string) list) (input: string) (order: string list) =
    let options =
        Map
            [ yield Road.nowhere, "none of these"
              for word, name, description in places -> word, described name description ]

    String.concat
        "\n"
        [ yield $"The party is at: {here}"
          yield $"The player writes: {input}"
          yield "Which place does the whole party set out for now?"
          yield! optionLines options order
          yield
              $"Choose {Road.nowhere} when they only talk, ask or make plans about a place, when they do something else first, when only some of them go or they send somebody, when they stay or move about where they are, or when the place they go to is not here."
          yield oneWord order ]

let firstRule =
    "You help run a D&D storybook game. The party sets out for another place. You read the player's words and say whether they do something else here before they leave."

/// Asked only when the words surely name a place to go to.
let firstQuestion (here: string) (input: string) (order: string list) =
    let options =
        Map
            [ "YES",
              "before they leave, somebody speaks with a person here, or takes, pays, searches, fights or uses something here"
              "NO", "they only set out: getting ready, how they travel and what they say as they go are part of it" ]

    String.concat
        "\n"
        [ yield $"The party is at: {here}"
          yield $"The player writes: {input}"
          yield "Do they do something else here before they leave?"
          yield! optionLines options order
          yield oneWord order ]
