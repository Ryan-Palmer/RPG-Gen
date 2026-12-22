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
        $"{name} was not in the party. By the end of this, has {name} chosen to go on with the party?"
        (Map
            [ "YES",
              $"what {name} does or says here shows that they are going on with the party now, even if they never say so"
              "NO",
              $"anything else: others say it but {name} does nothing here to show it, or {name} stays, refuses, is unsure, wants something first, will come later, only helps or shows the way, or is forced" ])

/// A companion: have they left the party on this page?
let parted (name: string) (beat: string) =
    ask
        beat
        $"{name} was a member of the party. Does {name} leave the party here, or turn against it?"
        (Map
            [ "YES",
              $"{name} goes their own way, or chooses to stay behind as the others go on, or turns against the party"
              "NO",
              $"{name} is still one of them, even if angry, hurt, cut off, or apart from the others for a while for the party's sake" ])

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
