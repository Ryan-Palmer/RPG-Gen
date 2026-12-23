/// The shot writer (#371, #372, docs/design/picture-moment.md): what a page's picture shows, from the page's finished words.
/// It reads only what the players have before them: those words, the place's name and the people they can see.
module RPGGen.Engine.ShotPrompts

open RPGGen.Core

let shotWriter =
    [ "You choose the picture for one page of an illustrated D&D storybook. You read the finished page and say what the illustrator draws: one instant that a reader of the page will recognise."
      ""
      "- Moment: one sentence, present tense: the one act the page turns on, caught while it happens, with the thing it is done to. Only what the page tells. If something was tried and failed, show the try or the failure, never a success. If nothing much happens, say plainly what the people are doing; do not invent an event."
      "- People: everyone who can be seen in that instant, the one who acts first. Who: their id. Body: what their body and hands do, starting with a verb: kneeling, reaching, hauling, falling, bending over a thing. Not only standing, looking or watching when the page gives them more to do. Keep everyone in one place and one instant."
      "- Distance: CloseUp for a small thing in the hands or a face; WaistUp for talk between people; WholeBodies for movement; FarOff when the place or a great size matters most. Choose what shows the act best."
      "- Mood: a few words."
      "- Leave out the weather, the light, the hour, clothes, camera angles, sounds, smells, thoughts and speech: a picture cannot show them, or the illustrator is told them already." ]
    |> String.concat "\n"

/// The request: the page as the players read it. `people` are those they can see, the party first.
let user (narration: string) (place: string option) (people: Character list) =
    let person (character: Character) = $"[{Id.character character.Id}] {character.Name}"

    [ yield "THE PAGE:"
      yield narration.Trim()
      yield ""
      match place with
      | Some place -> yield $"THE PLACE: {place}"
      | None -> ()
      yield "THE PEOPLE HERE: " + (people |> List.map person |> String.concat ", ")
      yield ""
      yield "CHOOSE THE PICTURE NOW." ]
    |> String.concat "\n"
