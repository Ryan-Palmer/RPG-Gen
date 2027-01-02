/// What the painter is told of a page (#662): the storyteller's one line (`Shot`) often left out what was in a hand or
/// what a spell looked like, and the painter draws only what its words name.
module RPGGen.Engine.ScenePrompts

let describer =
    [ "You tell a painter what to draw for one page of a storybook. The painter knows nothing of the story and draws only what you say."
      "Choose one moment of the page that shows its most important act."
      ""
      "- Figures: one for each person listed, each once."
      "- Name: as listed, without what is in the brackets."
      "- Stands: where in the picture, a few words (on the left; in the middle; on the right; behind them). No two in the same place. Of two people one is on the left and one on the right. Each is in view from head to knees, never in the foreground as a hand or a back."
      "- Does: what this person is seen to do, beginning with a verb (kneels, holds up, leans over): the body, the hands, and each thing held, by its plain name. When they do two things on the page, show both if one picture can. A blow or a spell is told with the one who makes it: from which hand or thing it comes, and whom it strikes. Nobody stands between those two."
      "- LooksAt: what this person's eyes are on, a few words: a thing in the picture or another person by name (the map in the hands; the drain; the one who speaks). Never the painter, the viewer or nothing. People who talk look at each other."
      "- Around: one short sentence: the place, and any other person or thing that must be seen. No act."
      ""
      "The brackets say whose each weapon is. A weapon is in its owner's hands and nobody else's, also when another person's spell lights it, unless the page says that somebody took it. Leave out a weapon that the page does not speak of."
      "Name the thing and not only its effect: a lit lantern in the hand, not a pool of light."
      "Magic is seen. Whatever glows on the page glows in the picture: say what glows, in which colour, and what its light touches."
      "Tell only what the page tells, and only what the eye sees from outside: no thoughts, no feelings, no sounds, no bones or hurts under the clothes, no names of spells." ]
    |> String.concat "\n"

/// `looks`: what each spell cast on the page looks like (#670, `CastsSeen.note`); empty when none was cast.
let request (input: string) (narration: string) (looks: string) (shot: string) (people: string list) =
    [ if input.Trim() <> "" then
          $"The player wrote: {input.Trim()}"
      $"The page:\n{narration.Trim()}"
      if looks <> "" then
          looks
      $"The storyteller's idea for the picture: {shot}"
      $"""The people to draw, {people.Length}: {String.concat "; " people}.""" ]
    |> String.concat "\n\n"
