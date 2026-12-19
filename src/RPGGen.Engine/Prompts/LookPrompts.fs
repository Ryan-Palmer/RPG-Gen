/// The look writer (#243, docs/design/revealed-look.md): how a person, place or thing that the DM's arc made looks, in
/// place of the plain look it was made with. It reads only what the players may know (PlayersView.lookAsk): the world's
/// genre and tone, the kind and name, and the page words that named it (it is written only once a page has). Never the role, so it cannot leak it. A new
/// prompt, unmeasured. No example phrasings (docs/holly-lessons.md).
module RPGGen.Engine.LookPrompts

open RPGGen.Core

/// The look writer's instructions.
let describer =
    [ "You write how someone or something looks in an illustrated D&D storybook. The players will read it, and the illustrator draws from it."
      ""
      "- Write one or two sentences of what the eye sees: for a person their build, face, hair, clothes and anything they carry; for a place its shape, materials, light and condition; for a thing its size, material, colour and wear."
      "- Keep to what the story's words say about it, and add only ordinary details that fit the world. Never contradict the story."
      "- Only what can be seen: no thoughts, aims, secrets, history or guesses about who they are."
      "- Do not use the name. Write it as a description, not a sentence about the story." ]
    |> String.concat "\n"

let private kindWord (kind: CastKind) =
    match kind with
    | CastPerson -> "person"
    | CastPlace -> "place"
    | CastThing -> "thing"

/// The look writer's request for one entity (`ask`) in a world told in `bible`.
let user (bible: WorldBible) (ask: PlayersView.LookAsk) =
    let kind = kindWord ask.Kind

    String.concat
        "\n"
        [ yield $"THE WORLD: {bible.Genre}. {bible.Tone}"
          yield ""
          yield $"THE {kind.ToUpperInvariant()}: {ask.Name}"
          yield ""
          yield "THE STORY'S WORDS ABOUT IT:"
          yield! ask.Words |> List.map (fun text -> $"- {text.Trim()}")
          yield ""
          yield $"WRITE NOW: Look: how the {kind} looks, in one or two sentences." ]
