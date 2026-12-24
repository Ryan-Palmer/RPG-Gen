/// The questions about roads (#348, docs/design/travel.md section 13): how long a new way is and whether its land is
/// rough. Closed choices, answered by one word and read from its odds.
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
