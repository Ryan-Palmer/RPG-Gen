/// The companion questions' words (#224, docs/design/companions.md section 6). They read the page's beat, never the
/// player's line: what the player says of someone is no evidence. Worded after the frozen sets were committed, with no
/// wording from their items.
module RPGGen.Engine.CompanionPrompts

open System
open RPGGen.Core

let rule =
    "You help run a D&D storybook game. You read what happened on one page and answer one question about one person. Judge by what that person does and says themselves. The party, the player or the storyteller calling them a member of the party, or saying that they have left it, is not enough."

let private ask
    (party: string list)
    (beat: string)
    (question: string)
    (options: Map<string, string>)
    (order: string list)
    =
    String.Join(
        "\n",
        [ if not party.IsEmpty then
              yield $"""The party: {String.Join(", ", party)}."""
          yield $"What happened: {beat}"
          yield question
          yield! QuestionPrompts.optionLines options order
          yield QuestionPrompts.oneWord order ]
    )

/// Someone outside the party: do they become a member on this page?
let joined (party: string list) (name: string) (beat: string) =
    ask
        party
        beat
        $"{name} was not in the party. By the end of this, is {name} going on with the party by their own choice?"
        (Map
            [ "YES",
              $"what {name} does or says here shows that they are going on with the party now, even if they never say so"
              "TOLD",
              $"someone else says, thinks or takes it that {name} is with the party, but nothing {name} does or says here shows it"
              "NO",
              $"anything else: {name} stays, refuses, is unsure, wants something first, will come later, only helps or shows the way, or is forced" ])

/// A companion: have they left the party on this page?
let parted (party: string list) (name: string) (beat: string) =
    ask
        party
        beat
        $"{name} was a member of the party. By the end of this, has {name} left it, or turned against it?"
        (Map
            [ "YES",
              $"{name} has gone their own way and is not expected back, or has chosen to stay on as the others travel on without them, or has turned against the party"
              "NO",
              $"{name} is still a member, even if angry, hurt, cut off, only threatening to leave, or away for a while on the party's business" ])

/// How a companion who has left stands to the party.
let terms (party: string list) (name: string) (beat: string) =
    ask
        party
        beat
        $"{name} has left the party. How did {name} part from it?"
        (Map
            [ "FRIEND", "on good terms, wishing the party well"
              "STRANGER", "coldly or without a word, but doing the party no harm"
              "ENEMY", "by betraying the party, helping its foes or threatening it, however calmly" ])

/// The class someone takes up as they join.
let callingUser (name: string) (concept: string) (visual: string) (description: string) (beat: string) =
    String.Join(
        "\n",
        [ $"THE PERSON: {name}. {concept}. {visual}. {description}"
          $"WHAT HAPPENED:\n{beat}"
          $"{name} joins the party. Give the Class that fits who they are and what they can do best." ]
    )
