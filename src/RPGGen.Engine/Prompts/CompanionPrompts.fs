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
        $"{name} has left the party. Judge by what {name} did to the party, not by how politely: how do they stand to it now?"
        (Map
            [ "FRIEND", "a friend: parted on good terms, having done the party no harm"
              "STRANGER", "neither: went coldly or without a word, but did the party no harm"
              "ENEMY",
              "a foe: betrayed the party, went over to its foes, trapped it or threatened it, however kindly it was said" ])

/// The class someone takes up as they join.
let callingUser (name: string) (concept: string) (visual: string) (description: string) (beat: string) =
    String.Join(
        "\n",
        [ $"THE PERSON: {name}. {concept}. {visual}. {description}"
          $"WHAT HAPPENED:\n{beat}"
          $"{name} joins the party. Give the Class that fits who they are and what they can do best." ]
    )

/// How willing someone asked to join is (section 11). They answer for themselves, from what they know; the player's words
/// are not shown to them, so words cannot make them willing.
let willingRule =
    "You play one person in a D&D storybook game, and only that person. Judge by what is written here about your life, what you want and what you have seen, and by nothing else."

let private willing (question: string) (yes: string) (no: string) (known: AskedPrompts.Known) (order: string list) =
    String.Join(
        "\n",
        [ yield! AskedPrompts.knownLines known
          yield
              "The party asks you to join them: to leave what you do now and travel on with them as one of them, for good."
          yield question
          yield! QuestionPrompts.optionLines (Map [ "YES", yes; "NO", no ]) order
          yield QuestionPrompts.oneWord order ]
    )

let held =
    willing
        "Does something written here hold you firmly where you are, or set you firmly against going? It may be a duty, someone who needs you, work or a life you love, fear, distrust, or an aim that going would ruin."
        "something written here holds you firmly or sets you against going"
        "nothing written here holds you firmly; you could leave"

let drawn =
    willing
        "Does something written here draw you strongly to go with them? It may be that your life here is over or hard to bear, or that what you most want lies on the road with them. You need not have said so aloud, and liking them is not enough."
        "something written here draws you strongly to go"
        "nothing written here draws you strongly to go"

/// The typed ask (section 11): what the player's words say, never what the person answers.
let invitedRule =
    "You help run a D&D storybook game. You read the player's words and answer one question about what they say. You never decide what anyone answers."

let invited (party: string list) (name: string) (input: string) (order: string list) =
    String.Join(
        "\n",
        [ $"""The party: {String.Join(", ", party)}. {name} is here too, and is not one of them."""
          $"The player writes: {input}"
          $"Do these words ask {name} to become one of the party, and travel on with them from now on?"
          yield!
              QuestionPrompts.optionLines
                  (Map
                      [ "YES",
                        $"they ask, invite, urge or try to persuade {name} to join the party, and leave the answer to {name}"
                        "NO",
                        $"they say or want anything else of {name}, such as help with one thing or company for a while, or they are about somebody else"
                        "CLAIM", $"they say that {name} joins, has joined or agrees to, or they give {name}'s answer" ])
                  order
          QuestionPrompts.oneWord order ]
    )

/// What came of an ask, as a fact for the Resolver and the Narrator; empty when nobody was asked to join.
let joinNote (world: World) (answer: Recruit.Answer option) =
    match answer with
    | None -> ""
    | Some answer ->
        let name = Slice.name world answer.Who

        let fact =
            match answer.Reply with
            | Recruit.Joins ->
                $"{name} agrees to join the party, and is one of them from now on. Show {name} agreeing and going with them."
            | Recruit.Refuses -> $"{name} was asked to join the party and refuses. {name} does not go with them."
            | Recruit.NotAsked ->
                $"{name} has not joined the party and does not agree to join it on this page, whatever the player writes. {name} does not go with them."

        $"\n\nWHETHER {name.ToUpperInvariant()} JOINS THE PARTY (a fact; the page follows it):\n{fact}"
