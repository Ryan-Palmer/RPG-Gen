/// The quest builder's words to the model (#222, docs/design/quest-builder.md): does an answer fit, its nearest fantasy
/// form, and the brief with its gaps filled. Unmeasured until the runs on evals/briefs. No
/// example phrasings (docs/holly-lessons.md).
module RPGGen.Engine.BriefPrompts

open System
open RPGGen.Core

/// The storyteller before a story begins: it writes the offer and the brief.
let questBuilder =
    [ "You are the storyteller of an illustrated D&D storybook, talking with a player about the tale they want before it begins."
      "The tale is always fantasy: swords and spells, the D&D classes, creatures and gear. It may be strange, comic or dark. It never holds the technology or the places of our own time or the future."
      "Keep what the player asked for: their names, their mood and their idea. Write plain, concrete words. Write only what you are asked for under WRITE NOW." ]
    |> String.concat "\n"

/// The fit question's rule and wording, asked in both option orders and read from odds.
let fitRule =
    "You help set up a D&D storybook game. The tale is fantasy, with swords, spells and D&D creatures. Strange, comic, dark, dreamlike and magical ideas all fit, and so do machines that run on magic or clockwork. Technology of our own time or the future, and real places of our own time, do not fit. A figure of speech is judged by what it means."

let fitQuestion (topic: Brief.Topic) (words: string) (order: string list) =
    let options =
        Map
            [ "YES", "it fits a fantasy world as it is"
              "NO", "it needs technology or places of our own time or the future" ]

    String.concat
        "\n"
        [ yield $"The storyteller asked: {Brief.question topic}"
          yield $"The player answered: {Brief.oneLine words}"
          yield "Does the answer fit a fantasy world as it is?"
          yield! order |> List.map (fun word -> $"{word}: {options[word]}")
          yield $"""Answer with one word: {String.Join(", ", order)}.""" ]

/// How a misfit becomes fantasy, in the offer and in the brief.
let private intoFantasy =
    "Keep the shape and the mood of what they asked for, and the names they made up. Turn every piece of modern or future technology and every modern word into its fantasy counterpart, and give every real place of our world a new, made-up name."

let offerUser (topic: Brief.Topic) (words: string) =
    String.concat
        "\n"
        [ $"You asked: {Brief.question topic}"
          $"The player answered: {Brief.oneLine words}"
          ""
          $"WRITE NOW: Offer, the nearest thing to this that a fantasy world can hold, in one or two sentences, as the player might have said it. {intoFantasy} Never name what you replaced, and give no reasons." ]

let private topicName (topic: Brief.Topic) =
    match topic with
    | Brief.Topic.World -> "THE WORLD"
    | Brief.Topic.Quest -> "THE MAIN QUEST"
    | Brief.Topic.People -> "THE PEOPLE"
    | Brief.Topic.Places -> "THE PLACES"

let private scaleWords (scale: StoryScale) =
    match scale with
    | StoryScale.Short -> "a short tale"
    | StoryScale.Full -> "a full book"
    | StoryScale.Campaign -> "a long campaign"

let briefUser (talk: Brief.Talk) =
    let topicLine (topic: Brief.Topic) =
        match talk.Answers |> List.tryFind (fun answer -> answer.Topic = topic) with
        | None -> $"{topicName topic}: left to you"
        | Some answer -> $"{topicName topic}: {Brief.oneLine answer.Words}"

    String.concat
        "\n"
        [ yield "WHAT THE PLAYER ASKED FOR:"
          yield! Brief.topics |> List.map topicLine
          yield $"THE LENGTH: {scaleWords (talk.Scale |> Option.defaultValue StoryScale.Full)}"
          yield ""
          yield
              $"WRITE NOW: the brief for this tale. Use everything the player said, and make up what was left to you so that it all belongs together. {intoFantasy} Write only what the party could know as the tale begins: no secrets, no twists, no ending. A small sum of money the player named stays as they said it. A great sum loses its number: write a rich reward, or great riches."
          yield "- Premise: the world and its trouble, in one or two short sentences."
          yield "- MainQuest: what the party sets out to do, in one short sentence."
          yield
              $"- People: one to {Brief.maxPeople} people the party will meet, never the party itself. Every person the player named is here by that name. Name: a short name. Nature: who they are and what they are like, in one short sentence. Pronouns: She, He, They or It, as the player said it where they did."
          yield
              $"- Places: one to {Brief.maxPlaces} places to visit. Every place the player named is here by that name. Name: a short name. About: what it is, in one short sentence. Safe: true only where the party can rest, talk and trade without danger."
          yield $"Every name is at most {Creation.maxName} characters, and no two are the same." ]
