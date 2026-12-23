/// The look writer (#243, docs/design/revealed-look.md): how a person, place or thing that the DM's arc made looks, in
/// place of the plain look it was made with. It reads only what the players may know (PlayersView.lookAsk): the world's
/// genre and tone, the kind and name, and the page words that named it (it is written only once a page has). Never the
/// role, so it cannot leak it. A person has their own instructions and fields (#258): two prompt lines could not keep the
/// page's moment out of a free sentence. No example phrasings (docs/holly-lessons.md).
module RPGGen.Engine.LookPrompts

open RPGGen.Core

/// The look writer's instructions for a place or a thing. The words about a person are left from when it wrote them too:
/// the looks of places and things were measured with this text (docs/design/revealed-look.md §6).
let describer =
    [ "You write how someone or something looks in an illustrated D&D storybook. The players will read it, and the illustrator draws from it."
      ""
      "- Write one or two sentences of what the eye sees: for a person their build, face, hair, clothes and anything they carry; for a place its shape, materials, light and condition; for a thing its size, material, colour and wear."
      "- Keep to what the story's words say about it, and add only ordinary details that fit the world. Never contradict the story."
      "- Only what can be seen: no thoughts, aims, secrets, history or guesses about who they are."
      "- Do not use the name. Write it as a description, not a sentence about the story." ]
    |> String.concat "\n"

/// The look writer's instructions for a person: the fields of `PersonLook.Draft`, none of which can hold an action.
let personDescriber =
    [ "You write how a person looks on any ordinary day, for an illustrated D&D storybook. The players will read it, and the illustrator draws the person from it on every later page."
      ""
      "- Keep to what the story's words say about this person. Where they say nothing, choose something ordinary that fits the world. Never contradict the story."
      "- The story's words may describe other people too: never give this person another's looks."
      "- The story's words show one moment. Write only what is still true on another day: never what the person is doing, feeling or holding, and never the weather or the place."
      "- Only what can be seen: no thoughts, aims, secrets, history or guesses about who they are."
      "- Do not use the name." ]
    |> String.concat "\n"

let private kindWord (kind: CastKind) =
    match kind with
    | CastPerson -> "person"
    // Never asked: a creature's look is its name (ArcStep.creation).
    | CastCreature -> "creature"
    | CastPlace -> "place"
    | CastThing -> "thing"

/// The names of a closed choice's cases, as the schema lists them, so the request always shows the whole list.
let private choices<'Choice> =
    Microsoft.FSharp.Reflection.FSharpType.GetUnionCases typeof<'Choice>
    |> Array.map _.Name
    |> String.concat ", "

/// What to write: a place's or a thing's one look, or a person's fields.
let private writeNow (kind: CastKind) =
    match kind with
    | CastPerson ->
        [ "WRITE NOW: how this person looks on any day."
          $"- Who: one of {choices<PersonLook.Who>}. Child only if the story's words say so; Band if the name is several people together; Creature if it is no person at all."
          $"- People: one of {choices<PersonLook.People>}. Human unless the story's words say another; Other if they name a people not in this list."
          "- Kind: for a Creature or an Other people, what it is, in one to three words; else none."
          $"- Age: one of {choices<PersonLook.Age>}."
          $"- Build: one of {choices<PersonLook.Build>}."
          "- Hair: its colour and cut, and any beard, in at most eight words, or that they are bald. Choose something ordinary if the story's words give nothing; none only for a Band or a Creature."
          "- Clothes: what they usually wear, in at most eight words. Choose something ordinary if the story's words give nothing; none only for a Band or a Creature."
          $"- Mark: one of {choices<PersonLook.Mark>}. NoMark unless the story's words give this person one of the others." ]
    | CastCreature
    | CastPlace
    | CastThing -> [ $"WRITE NOW: Look: how the {kindWord kind} looks, in one or two sentences." ]

/// The look writer's request for one entity (`ask`) in a world told in `bible`.
let user (bible: WorldBible) (ask: PlayersView.LookAsk) =
    let kind = kindWord ask.Kind

    String.concat
        "\n"
        [ yield $"THE WORLD: {bible.Genre}. {bible.Tone}"
          yield ""
          let pronouns =
              ask.Pronouns |> Option.map (fun known -> $" ({Pronouns.written known})") |> Option.defaultValue ""

          yield $"THE {kind.ToUpperInvariant()}: {ask.Name}{pronouns}"
          yield ""
          yield "THE STORY'S WORDS ABOUT IT:"
          yield! ask.Words |> List.map (fun text -> $"- {text.Trim()}")
          yield ""
          yield! writeNow ask.Kind ]
