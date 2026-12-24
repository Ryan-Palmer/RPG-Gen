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

// ---------- The page of a journey: added to the Narrator's request ----------

let private journeyNote =
    "\n\nJOURNEY: This page is a journey, and code has decided all of it. Tell the way in passing: the land, the light, the hours going by. Tell it with the things of this world: change what does not belong in it."

let arrivalNote =
    $"{journeyNote} Nothing happens on the way: they meet nobody, and no person or place but those above is named. End as they arrive and see the place."

/// `spot`: the roadside's name, which is ours and not for the page. `here`: the names of those who wait there, "" when
/// nobody does; a row also tells of people who are somewhere else.
let stopNote (isThreat: bool) (here: string) (spot: string) =
    let end' =
        if isThreat then
            "They have been seen in time: nobody attacks, nobody is hurt, and there is still room to turn aside, hide, talk or go round."
        elif here = "" then
            "Show it plainly."
        else
            $"Show it plainly, and what the people there say or want. Here with the party: {here}. Anyone who is only told about is not here: let those who are here speak of them."

    $"{journeyNote} End the page with the party standing before what stops them. {end'} Do not tell what the party does, says or decides about it: that is the player's next page. Do not use the words \"{spot}\" or \"at stake\", and promise no reward."
