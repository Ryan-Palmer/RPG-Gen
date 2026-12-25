/// A job told by whoever has it (#334, docs/design/jobs-in-play.md section 4i): do the player's words look for work, and
/// the Resolver's note on the page that tells one.
module RPGGen.Engine.WorkPrompts

open System
open RPGGen.Core

let rule =
    "You help run a D&D 5e storybook game. You read the player's next words, and say whether the player's characters look for work for themselves."

let question (party: string list) (input: string) (order: string list) =
    let party = String.Join(", ", party)

    let options =
        Map
            [ "YES",
              "they ask or look for any job, errand, task or paid work that they could do, or offer their help to whoever needs it"
              "NO",
              "they do something else, ask about other things or for work for somebody else, speak of the work that others do, or go on with what they are already doing" ]

    String.Join(
        "\n",
        [ yield $"THE PLAYER'S CHARACTERS: {party}"
          yield $"THE PLAYER WRITES: {input}"
          yield ""
          yield "Do they now look for work for themselves?"
          yield! QuestionPrompts.optionLines options order
          yield QuestionPrompts.oneWord order ]
    )

/// The Resolver's note, after the people who can answer: this person tells this job on this page.
let tellingNote (offer: JobOffer.Offer) =
    let name = offer.Asker.Name

    $"\n\nA JOB IS TOLD: {name} [{Id.character offer.Asker.Id}] is here, has a job for the party and tells them of it on this page, whoever the party speaks to: they were asked, or they heard the party ask. The Beat tells how {name} comes to speak to the party, and what else the player's words bring about. The Reply is theirs, and this time up to four sentences: in their own voice they tell what they want done, why, and what it pays. The job: {offer.Goal} Their reason: {offer.Why} {offer.Pay} They tell it whatever the dice say; a roll only changes how warmly. The party has not agreed yet: nobody pays or hands anything over, and no StartQuest."
