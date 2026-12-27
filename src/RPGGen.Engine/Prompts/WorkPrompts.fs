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

let private asker (person: Character) = $"{person.Name} [{Id.character person.Id}]"

/// The Resolver is told of a job that is over and settled while its asker is here (`JobClosed`): asked again, they answer in
/// words.
let closedNote (person: Character) (job: JobClosed.Closed) =
    let what = $"\n\nA JOB IS OVER: {asker person} asked the party for this: {job.Job.Goal}"

    match job.Pay with
    | JobClosed.Nothing ->
        $"{what} The party did not do it, and that is settled. {person.Name} pays nothing for it and promises nothing, not even for their trouble; if the party asks, {person.Name} says so in their own way. No coin for it goes either way on this page."
    | JobClosed.Free ->
        $"{what} It is done. No pay was agreed for it, so none was given and none is owed. {person.Name} is grateful. If the party speaks of the job, {person.Name} thanks them; if they ask for pay, {person.Name} says in their own way that there was none in it."
    | _ ->
        $"{what} It is done, and {person.Name} has paid the whole of it on an earlier page. If the party speaks of the job or asks for its pay, {person.Name} answers in words: they have paid already. No coin for it goes either way on this page: the Beat hands none over, and nobody gives it back."

// ---------- The party says no ----------

let refusalRule =
    "You help run a D&D 5e storybook game. You read the player's next words, and say whether the player's characters now turn down a job that they had taken."

/// `scene`: what the last page told.
let refusalQuestion (asker: string) (goal: string) (scene: string) (input: string) (order: string list) =
    let options =
        Map
            [ "YES", $"they tell {asker} for good that they will not do it, or that they have decided against it"
              "NO",
              $"anything else: they say that it is done, tell what they found, say that they could not do it yet or are not sure, ask for time, help or more pay, talk of something else, or say it to somebody other than {asker}" ]

    String.Join(
        "\n",
        [ yield $"{asker} asked the party for this job, and they took it: {goal}"
          yield $"THE PAGE BEFORE: {scene}"
          yield $"THE PLAYER NOW WRITES: {input}"
          yield ""
          yield $"Do these words tell {asker} that the party will not do the job?"
          yield! QuestionPrompts.optionLines options order
          yield QuestionPrompts.oneWord order ]
    )

/// The Resolver is told that the party turns the job down: code ends it, and nobody pays.
let refusingNote (person: Character) (goal: string) =
    $"\n\nTHE PARTY SAYS NO: {asker person} asked the party for this: {goal} The player's words tell {person.Name} that they will not do it, and that settles it. If {person.Name} is with the party on this page, the Beat and the Reply tell how {person.Name} takes it: sad, angry or with understanding, but the job is over. {person.Name} pays nothing, gives nothing and promises nothing for it, not even for their trouble. The game ends the quest as failed: write no op for that."

// ---------- Does the party go there, or only speak of it? ----------

let goingRule =
    "You help run a D&D 5e storybook game. You read the player's next words, and say whether the player's characters now go to a place or only speak of it."

let goingQuestion (here: string) (place: string) (input: string) (order: string list) =
    let options =
        Map
            [ "YES", "they go there now: they set out, travel, walk on, are led or ask to be taken there"
              "NO",
              "they stay where they are and only speak: they tell of having been there or of what was done there, ask about it, or speak of going later" ]

    String.Join(
        "\n",
        [ yield $"The party is at {here}. It has never been to {place}."
          yield $"THE PLAYER WRITES: {input}"
          yield ""
          yield $"Does the party now go to {place}?"
          yield! QuestionPrompts.optionLines options order
          yield QuestionPrompts.oneWord order ]
    )

/// The Resolver is told of a job that this page ends (`JobEnd.finish`), so that nobody doubts what they asked for.
let handingNote (handover: JobEnd.Handover) =
    let name = handover.Asker.Name

    $"\n\nA JOB IS DONE: {name} [{Id.character handover.Asker.Id}] asked the party for this: {handover.Thing.Name}. The party has it, and the player's words give or show it. If {name} is with the party on this page, they know it for just what they asked for and take it, whatever the dice say: the Beat tells so, and {name} is glad of it or at least content. The game ends the quest, hands the thing over and pays: write no op for any of that, and name no sum. If the party does not reach {name} on this page, nothing of this happens yet."
