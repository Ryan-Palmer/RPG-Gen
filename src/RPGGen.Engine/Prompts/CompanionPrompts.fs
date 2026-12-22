/// The companion questions' words (#224, docs/design/companions.md section 6). They read the page's beat, never the
/// player's line: what the player says of someone is no evidence. Worded after the frozen sets were committed, with no
/// wording from their items.
module RPGGen.Engine.CompanionPrompts

open System
open RPGGen.Core

let rule =
    "You help run a D&D storybook game. You read what happened on one page and answer one question about one person. Judge by what that person does and says themselves. The party, the player or the storyteller calling them a member of the party, or saying that they have left it, is not enough."

let private ask (beat: string) (question: string) (options: Map<string, string>) (order: string list) =
    String.Join(
        "\n",
        [ yield $"What happened: {beat}"
          yield question
          yield! QuestionPrompts.optionLines options order
          yield QuestionPrompts.oneWord order ]
    )

/// Someone outside the party: do they become a member on this page?
let joined (name: string) (beat: string) =
    ask
        beat
        $"{name} was not in the party. At the end of this, is {name} going with the party, by their own choice, to face what comes next beside it?"
        (Map
            [ "YES", $"{name} has chosen to go with the party and is going now"
              "NO",
              $"anything else: {name} refuses, is unsure, wants something first, will come later, only helps or shows the way, is forced, or shows no choice" ])

/// A companion: have they left the party on this page?
let parted (name: string) (beat: string) =
    ask
        beat
        $"{name} was a member of the party. At the end of this, has {name} left the party for good?"
        (Map
            [ "YES", $"{name} has gone their own way, or has turned against the party"
              "NO", $"{name} is still a member, even if angry, hurt, or away from the others for a while" ])

/// How a companion who has left stands to the party.
let terms (name: string) (beat: string) =
    ask
        beat
        $"{name} has left the party. How did {name} part from it?"
        (Map
            [ "FRIEND", "on good terms"
              "STRANGER", "coldly, or with no feeling either way"
              "ENEMY", "by turning against it" ])

/// The class someone takes up as they join.
let callingUser (name: string) (concept: string) (visual: string) (description: string) (beat: string) =
    String.Join(
        "\n",
        [ $"THE PERSON: {name}. {concept}. {visual}. {description}"
          $"WHAT HAPPENED:\n{beat}"
          $"{name} joins the party. Give the Class that fits who they are and what they can do best." ]
    )
