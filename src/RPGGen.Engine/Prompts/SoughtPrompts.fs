/// A place that the player names and nobody has told of (Core/Sought.fs, #502): the question, and what the writers are told.
module RPGGen.Engine.SoughtPrompts

open RPGGen.Core

let rule =
    "You help run a D&D storybook game. The player sends the heroes to a place, and you say whether the story has that place, could have it near by, or cannot have it."

let orders = [ Sought.words; List.rev Sought.words ]

/// `world`: as the players know it.
/// `before`: a sentence of an earlier page that tells of such a place.
let question (world: World) (page: string) (before: string option) (input: string) (name: string) (order: string list) =
    let here = world.Locations[world.PartyLocation]

    let options =
        Map
            [ "SAME",
              "the story has it: it is one of the known places under another name, a part of where they stand, or somebody or something there; or the words name no place at all"
              "NEW",
              "it is another place, which nobody has told of yet, and such a place could well be within a walk of here, in this land and this age"
              "NO",
              "it is another place, and such a place cannot be within a walk of here: it belongs to another land or climate, another age or another world, or it is no place that anybody can walk to" ]

    [ $"THE STORY: {world.Bible.Genre}. {world.Bible.Magic}"
      $"THE HEROES STAND AT: {here.Name}. {here.Description}"
      "KNOWN PLACES:"
      for place in world.Locations.Values do
          $"- {place.Name}: {place.Description}"
      yield! before |> Option.map (fun words -> $"TOLD BEFORE: {words}") |> Option.toList
      "THE LAST PAGE:"
      page
      ""
      $"THE PLAYER WRITES: {input}"
      ""
      $"What is \"{name}\"?"
      yield! QuestionPrompts.optionLines options order
      QuestionPrompts.oneWord order ]
    |> String.concat "\n"

/// Which of the known places is it (#589)?
let which (world: World) (page: string) (input: string) (name: string) (places: (string * Location) list) order =
    let here = world.Locations[world.PartyLocation]

    let options =
        places
        |> List.map (fun (letter, place) -> letter, $"{place.Name}. {place.Description}")
        |> List.append
            [ Sought.none,
              $"it is a part of {here.Name}, or somebody or something there; or it is none of these places; or the words do not say which" ]
        |> Map

    [ $"THE STORY: {world.Bible.Genre}."
      $"THE HEROES STAND AT: {here.Name}. {here.Description}"
      "THE LAST PAGE:"
      page
      ""
      $"THE PLAYER WRITES: {input}"
      ""
      $"Which place is \"{name}\"?"
      yield! QuestionPrompts.optionLines options order
      QuestionPrompts.oneWord order ]
    |> String.concat "\n"

/// For the Interpreter.
let planNote (sought: Sought.Sought option) =
    match sought with
    | None
    | Some(Sought.KnownAs _) -> ""
    | Some(Sought.MayBeNear name) ->
        $"\n\nTHE PLACE THEY NAME: \"{name}\" is none of the places above, and nobody has told of it yet. Plan the going to \"{name}\", in those words, and never to another place in its stead. An ordinary walk needs no roll."
    | Some(Sought.NotHere name) ->
        $"\n\nTHE PLACE THEY NAME: there is no \"{name}\" here. Plan that they look about for it where they stand, with no roll, and never that they go to another place in its stead. Whatever else the words have them do is planned too, as always: it is done where they stand."

/// For the Resolver.
let goingNote (world: World) (sought: Sought.Sought option) =
    let here = World.placeName world world.PartyLocation

    match sought with
    | None
    | Some(Sought.KnownAs _) -> ""
    | Some(Sought.MayBeNear name) ->
        $"\n\nWHERE THEY GO (settled): the party sets out for \"{name}\", which is on no map yet. Make it with CreateLocation, under that name or a proper name for such a place, with PartyEntersNow true, and tell in the beat that they come there. Never another place in its stead. Only somebody here who stops them keeps them at {here}: then the beat says who."
    | Some(Sought.NotHere name) ->
        $"\n\nWHERE THEY GO (settled): the player names \"{name}\", and there is no such place here. The party stays at {here}: no MoveParty and no CreateLocation. The beat begins with that, in plain words: there is no such place as {name} here, and nobody here knows of one. Then whatever else the player's words have them do, as it comes out here; or, when there is nothing more, what they see or hear instead. Never another place in its stead."
