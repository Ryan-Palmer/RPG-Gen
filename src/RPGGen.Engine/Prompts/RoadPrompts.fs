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

/// `nights`: code's words about the nights, with which the page begins; "" for none.
let private journeyNote (nights: string) =
    let goOn =
        if nights = "" then
            ""
        else
            $" The page already begins with these words, so do not write them again: \"{nights}\" Go on straight after them with the day that follows. Tell of that day alone: no night, no camp, no other day, and no count of days."

    $"\n\nJOURNEY: This page is a journey, and code has decided all of it.{goOn} Do not begin with how long or how hard the walk is."

/// `arrival`: the place they come to.
let arrivalNote (nights: string) (arrival: string) =
    $"{journeyNote nights} Tell the way in a few sentences. Nothing happens on the way: they meet nobody, and no person or place but those above is named. Then they arrive: say plainly that they have come to {arrival} and are there. The page ends in the place itself, close enough to touch it, never with the place still ahead of them."

/// A stop that code tells after the Narrator's words. The Narrator is not told what it is, only that its own part is the
/// walk. `spot`: the roadside's name, which is ours and not for the page.
let walkNote (nights: string) (spot: string) =
    $"{journeyNote nights} Write only the walk, and this once in 40 to 70 words: the land, the light, the going underfoot, how the travellers bear it. End with them still walking. They meet nobody, find nothing, hear no voice and no news, and do not stop or arrive. The page goes on after your words with something that you do not know: do not hint that anything is coming, and do not say that the road is empty or that nobody is on it. Do not use the words \"{spot}\"."

/// A stop that the Narrator tells: foes seen ahead, or the weather. `spot`: as for `walkNote`.
let stopNote (nights: string) (isThreat: bool) (spot: string) =
    let end' =
        if isThreat then
            "They have been seen in time and are still some way off: nobody attacks, nobody is hurt, and there is still room to turn aside, hide, talk or go round."
        else
            "Show what is there as the beat has it, so that a reader who has only this page knows what is strange about it or worth stopping for."

    $"{journeyNote nights} Tell the way in one sentence or two, no more. All the rest of the page is what stops them, and the page ends with the party standing before it. {end'} Keep every fact of the beat as it is: who does or did what, to whom, and where. Add no cause, harm or crime to it. No hand in the party goes to a weapon or a shield. Do not tell what the party does, says or decides about it: that is the player's next page. Do not use the words \"{spot}\", and promise no reward."
