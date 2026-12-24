/// The shot writer (#371, #372, docs/design/picture-moment.md): what a page's picture shows, from the page's finished words.
/// It reads only what the players have before them: those words, the place's name and the people they can see.
module RPGGen.Engine.ShotPrompts

open RPGGen.Core

let shotWriter =
    [ "You choose the picture for one page of an illustrated D&D storybook. You read the finished page and say what the illustrator draws: one instant that a reader of the page will recognise."
      ""
      "- Act: the one thing the page turns on, as one person does it or as it happens to them. Who: their id. Does: what follows their name in a sentence, starting with a verb in the present tense: what they do, with what, to whom or to what, caught while it happens. If something was tried and failed, show the try or the failure, never a success. If a thing or a sound comes up, show what the person nearest to it does. If nothing much happens, say plainly what the person is doing."
      "- Others: everyone else whom the page shows in that same instant and place. Does: what the page says they do then, written the same way. Leave Does empty when the page does not say."
      "- Only what the page tells. Never add a pose, a hand, a thing or a person that the page does not mention. Someone unconscious or dead only lies there."
      "- Choose what people do over how they stand, look or feel."
      "- Distance: CloseUp for a small thing in the hands or a face; WaistUp for talk between people; WholeBodies for movement; FarOff when the place or a great size matters most. Choose what shows the act best."
      "- Mood: a few words."
      "- Leave out the weather, the light, the hour, clothes, camera angles, sounds, smells, thoughts and speech: a picture cannot show them, or the illustrator is told them already." ]
    |> String.concat "\n"

/// The request: the page as the players read it. `people`: those it can show, the party first, each with a few plain words
/// that say who they are, for a page that calls them "the dwarf".
let user (narration: string) (place: string option) (people: (Character * string list) list) =
    let person (character: Character, words: string list) =
        let named = $"[{Id.character character.Id}] {character.Name}"
        if words.IsEmpty then named else named + ": " + String.concat ", " words

    [ yield "THE PAGE:"
      yield narration.Trim()
      yield ""
      match place with
      | Some place -> yield $"THE PLACE: {place}"
      | None -> ()
      yield "THE PEOPLE:"
      yield! people |> List.map person
      yield ""
      yield "CHOOSE THE PICTURE NOW." ]
    |> String.concat "\n"
