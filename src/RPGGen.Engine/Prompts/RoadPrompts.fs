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

let private journeyNote = "\n\nJOURNEY: This page is a journey, and code has decided all of it."

/// `arrival`: the place they come to.
let arrivalNote (arrival: string) =
    $"{journeyNote} Tell the way in a few sentences, each night and each day in the order of the beat. Nothing happens on the way: they meet nobody, and no person or place but those above is named. Then they arrive: say plainly that they have come to {arrival} and are there. The page ends in the place itself, close enough to touch it, never with the place still ahead of them."

/// `spot`: the roadside's name, which is ours and not for the page. `here`: the names of those who wait there, "" when
/// nobody does; a row also tells of people who are somewhere else.
let stopNote (isThreat: bool) (here: string) (spot: string) =
    let end' =
        if isThreat then
            "They have been seen in time and are still some way off: nobody attacks, nobody is hurt, and there is still room to turn aside, hide, talk or go round."
        elif here = "" then
            "Show what is there as the beat has it, so that a reader who has only this page knows what is strange about it or worth stopping for."
        else
            $"Here with the party: {here}. Anyone who is only told about is not here. Let those who are here say in their own words, to the party, what has happened and what they want or cannot decide, so that a reader who has only this page knows it as well as you do; a place they speak of is called by its name."

    $"{journeyNote} Tell the way in one sentence or two, no more, with each night in the order of the beat. All the rest of the page is what stops them, and the page ends with the party standing before it. {end'} Keep every fact of the beat as it is: who does or did what, to whom, and where. Add no cause, harm or crime to it. What the beat says is at stake is for you alone: it may still come, so never tell it as done or already so. No hand in the party goes to a weapon or a shield. Do not tell what the party does, says or decides about it: that is the player's next page. Do not use the words \"{spot}\" or \"at stake\", and promise no reward."
