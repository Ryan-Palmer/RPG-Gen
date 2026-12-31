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

/// Is someone made with no stat block of their own a person or an animal (#319, docs/design/animals.md)?
let natureRule =
    "You help run a D&D storybook game. You read a short note about someone in the story and answer one question about what they are."

let private described (person: Character) = $"{person.Name}. {person.Concept}. {person.Visual}. {person.Description}"

let nature (person: Character) (order: string list) =
    String.Join(
        "\n",
        [ $"THE NOTE: {described person}"
          $"Is {person.Name} a person or an animal?"
          yield!
              QuestionPrompts.optionLines
                  (Map
                      [ "PERSON",
                        "one of the world's peoples, or anyone who talks or thinks as people do, whatever their shape, name or trade"
                        "ANIMAL", "an ordinary beast that cannot talk, whatever name it goes by" ])
                  order
          QuestionPrompts.oneWord order ]
    )

/// What each animal stands for, since a stray may be of any kind.
let private stands (beast: CompanionCheck.Beast) =
    match beast with
    | CompanionCheck.Dog -> "a dog of any breed, or a fox"
    | CompanionCheck.Cat -> "a cat, or another small hunter on four legs"
    | CompanionCheck.Horse -> "a horse or pony"
    | CompanionCheck.Mule -> "a mule or donkey, or an ox"
    | CompanionCheck.Goat -> "a goat, sheep, pig or deer"
    | CompanionCheck.Raven -> "a raven, a crow, or any other bird that does not hunt"
    | CompanionCheck.Hawk -> "a hawk, or any other bird of prey"
    | CompanionCheck.Rat -> "a rat, or another small creature that gnaws or burrows"
    | CompanionCheck.Wolf -> "a wild wolf"
    | CompanionCheck.Bear -> "a bear"

/// Which animal a stray is, as it joins. The choices are in the words: with the schema alone the model did not know
/// them, and made a horse a bear (`20261224-025822-319-strays`).
let likenessUser (animal: Character) =
    String.Join(
        "\n",
        [ $"THE ANIMAL: {described animal}"
          "THE CHOICES:"
          for beast in CompanionCheck.beasts do
              $"- {beast}: {stands beast}"
          $"Give the Animal that {animal.Name} is, or the nearest to it in shape and size." ]
    )

/// Is the animal offered food (#319)? It is won over more easily.
let foodRule =
    "You help run a D&D storybook game. You read the player's words and answer one question about what they say."

let food (name: string) (input: string) (order: string list) =
    String.Join(
        "\n",
        [ $"The player writes: {input}"
          $"Do these words offer or give {name} something to eat or drink?"
          yield!
              QuestionPrompts.optionLines
                  (Map
                      [ "YES", $"food or drink is held out, thrown, given or promised to {name}"
                        "NO", $"nothing to eat or drink is offered to {name}" ])
                  order
          QuestionPrompts.oneWord order ]
    )

/// Do the player's words send a companion away (#604)? Asked before the page, of the words alone: who the party sends
/// away goes, however the page would have told it.
let sent (party: string list) (name: string) (input: string) (order: string list) =
    String.Join(
        "\n",
        [ if not party.IsEmpty then
              yield $"""The party: {String.Join(", ", party)}."""
          yield $"{name} travels with them, as one of the party."
          yield $"The player writes: {input}"
          yield $"Do these words part with {name}, so that {name} no longer travels with the party from here on?"
          yield!
              QuestionPrompts.optionLines
                  (Map
                      [ "YES",
                        $"{name} is to leave them now: somebody tells {name}, in quoted or reported words and however gently, that it is time to go home, that their ways part or that they go on without {name}; or {name} is let go, set free, sent off for good or left behind"
                        "NO",
                        $"{name} is to stay with them or to come back to them: an errand, a wait, advice for a later day, a joke, a threat or a question; or the words are about somebody or something else" ])
                  order
          yield QuestionPrompts.oneWord order ]
    )

/// Whom the party sends away on this page (#604), as a fact for the Resolver; empty when it is nobody.
let leavingNote (world: World) (leaving: CharacterId list) =
    leaving
    |> List.map (fun who ->
        let name = Slice.name world who

        $"\n\nTHE PARTY PARTS WITH {name.ToUpperInvariant()} (a fact; the page follows it):\nThe party sends {name} away, and when this page ends {name} is no longer one of them. Show {name} going. Whatever else the player's words ask of {name} comes first.")
    |> String.concat ""

/// How willing someone asked to join is (section 11). They answer for themselves, from what they know; the player's words
/// are not shown to them, so words cannot make them willing.
let willingRule =
    "You play one person in a D&D storybook game, and only that person. Judge by what is written here about your life, what you want and what you have seen, and by nothing else."

let willing (known: AskedPrompts.Known) (order: string list) =
    let options =
        Map
            [ "READY", "you want to go, or need what going gives you, and nothing written here really holds you back"
              "OPEN",
              "you could be talked round: nothing written here pulls you strongly either way, or one thing draws you there and another keeps you"
              "BOUND",
              "something written here holds you firmly: a duty, someone who needs you, a life you love, fear, distrust, or an aim that going would ruin" ]

    String.Join(
        "\n",
        [ yield! AskedPrompts.knownLines known
          yield
              "The party asks you to join them: to leave what you do now and travel on with them as one of them, for good, into whatever danger they meet. Being fond of them is not enough to go, and being a stranger to them is not enough to stay. How do you stand?"
          yield! QuestionPrompts.optionLines options order
          yield QuestionPrompts.oneWord order ]
    )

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
                        $"they want anything else of {name}, such as help with one thing, a better price or company for a while, even if they call {name} a friend or family to get it, or say that {name} agrees to it, or they are about somebody else"
                        "CLAIM", $"they say that {name} joins the party, has joined it or agrees to join it" ])
                  order
          QuestionPrompts.oneWord order ]
    )

/// What the player is asked before a typed ask costs a roll.
let offer (name: string) = $"Ask {name} to join the party?"

/// What came of an ask, as a fact for the Resolver and the Narrator; empty when nobody was asked to join.
let joinNote (world: World) (answer: Recruit.Answer option) =
    match answer with
    | None -> ""
    | Some answer ->
        let name = Slice.name world answer.Who

        let fact =
            match answer.Reply with
            | Recruit.Joins when answer.Animal ->
                $"{name} is won over, and is one of the party's own from now on. {name} is an animal and does not talk. Show {name} going with them."
            | Recruit.Refuses when answer.Animal ->
                $"The party tried to win {name} over, and could not. {name} is an animal and does not talk. {name} does not go with them."
            | Recruit.Joins ->
                $"{name} agrees to join the party, and is one of them from now on. Show {name} agreeing and going with them."
            | Recruit.Refuses -> $"{name} was asked to join the party and refuses. {name} does not go with them."
            | Recruit.NotAsked ->
                $"{name} has not joined the party and does not agree to join it on this page, whatever the player writes. {name} does not go with them."
            | Recruit.NotMeant ->
                $"The player is not asking {name} to join the party. {name} has not joined it and does not agree to join it on this page."

        $"\n\nWHETHER {name.ToUpperInvariant()} JOINS THE PARTY (a fact; the page follows it):\n{fact}"
