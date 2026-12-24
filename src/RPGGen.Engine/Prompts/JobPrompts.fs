/// Side jobs in words (#272, docs/design/jobs.md): code rolls the facts, the model names them.
module RPGGen.Engine.JobPrompts

open RPGGen.Core

let writer =
    [ "You are the dungeon master of an illustrated D&D storybook. Code has rolled the facts of a small job, and you put them into words in secret. Write only what you are asked for under WRITE NOW."
      ""
      "A job is a reason to go somewhere and meet somebody. You write who and what is there, never what will happen: the players decide what they do."
      ""
      "- Keep every rolled fact. Where two facts do not fit well together, find the plain, everyday reason why both are so."
      "- Be concrete: a thing one could draw, a name on a door, a sum somebody owes. Plain words, short sentences. No mood words."
      "- People have ordinary reasons for what they want, and nobody there is a villain."
      "- Nothing hurries. A job can wait, so it has no deadline."
      "- Keep to the world's tone and limits, and give new people and places names that suit it."
      "- The job is no part of the main story, and does not need its people and things." ]
    |> String.concat "\n"

let private taskLine (task: JobTask) =
    match task with
    | JobTask.Deliver ->
        "Take the thing from the one who asks to the person at the place. It is done when that person has it. Object: this thing, as their want tells it."
    | JobTask.Fetch ->
        "Get the thing from the place and bring it back. It is done when the one who asks has it. Object: this thing, as their want tells it."
    | JobTask.Bring ->
        "Bring somebody to where the want says. One end of the way is the place, and the other is where the party is now. It is done when they are there. Object: the one to be brought, who is at the place now and is somebody else than the person there."
    | JobTask.Hunt ->
        "Deal with a wild animal or a beast that does harm and lies up at the place. It is done when it is dead, or gone for good. Object: this creature, by the name people give it. Beast: the stat block nearest to it."
    | JobTask.FindOut ->
        "Find something out at the place: what it is about goes on there, or somebody there knows. It is done when the one who asks has been told the answer."
    | JobTask.WinOver -> "Get the person at the place to agree to something. It is done when they agree."
    | JobTask.MakePeace ->
        "Make peace between two people at the place. It is done when both agree. Object: the second of the two, who is somebody else than the person at the place."
    | JobTask.Guard ->
        "See that what they want kept is safe. It is at the place, and so is whoever it must be kept from. It is done when that one leaves it be. Object: this thing, as their want tells it."
    | JobTask.PutRight ->
        "Mend or finish something at the place. It is done when it works, or is as it should be. Object: this thing, as their want tells it."

let private howLine (how: JobHow) =
    match how with
    | JobHow.AnyWay -> []
    | JobHow.Unseen ->
        [ "- How: nobody at the place may learn that the party did it, or who sent them. Say so in the goal, and why." ]
    | JobHow.Unharmed -> [ "- How: nobody and nothing may be hurt over it. Say so in the goal, and why." ]

let private twistLine (twist: JobTwist) =
    match twist with
    | JobTwist.GoodReason -> "the person at the place has a good reason not to give up what the party comes for."
    | JobTwist.Rival ->
        "somebody else is after the same thing, for a reason of their own. Say who, and what they do about it."
    | JobTwist.LeftOut -> "the one who asks has left something out that matters, and is ashamed or afraid to say it."
    | JobTwist.Mistaken -> "it is not what the one who asks thinks it is. Say what it really is."
    | JobTwist.Unwilling -> "the one to be brought does not want to come. Say why."
    | JobTwist.KnowsGiver ->
        "the person at the place knows the one who asks from before, and not fondly. Say what lies between them."
    | JobTwist.KeptOut -> "strangers are not let in at the place. Say why, and who keeps them out."

/// With one full stop at its end, inside the quotation mark if it ends with somebody's words.
let private ended (text: string) = if text.EndsWith '.' || text.EndsWith '"' then text else text + "."

let private rolled (world: World) (roll: JobRoll) =
    let thing = roll.Thing |> Option.defaultValue "the thing"

    // On a Bring the want's other person is the one to be brought.
    let other = if roll.Task = JobTask.Bring then "the one to be brought" else "the person at the place"

    let filled (text: string) = text.Replace("{other}", other).Replace("{thing}", thing).Replace("{place}", "the place")

    let giver = world.Characters[roll.Giver]

    [ $"- The one who asks: {giver.Name}, {giver.Concept}. They want {ended (filled roll.Want.Text)}"
      $"- The task: {taskLine roll.Task}"
      "- The place it leads to is new, outside where the party is now. Take the one of these kinds that suits this country and this job best:"
      for place in roll.Places do
          let people = String.concat ", " place.Trades
          $"  - {place.Name} (people there: {people}). {place.See} {place.Ask}"
      $"""- Names for the person at the place: {String.concat ", " roll.Names}."""
      if not roll.OtherNames.IsEmpty then
          $"""- Names for the object, who is a person too: {String.concat ", " roll.OtherNames}."""
      $"- The person at the place wants something for themselves: {ended (filled roll.Theirs)}"
      yield! howLine roll.How
      match roll.Want.Answer with
      | Some answer -> $"- Hidden, the true answer: {filled answer}"
      | None when roll.Task = JobTask.FindOut -> "- Hidden, the true answer: make up a plain one, and say it exactly."
      | None -> ()
      match roll.Twist with
      | Some twist -> $"- Hidden, what the party does not know: {twistLine twist}"
      | None when roll.Task = JobTask.FindOut -> ()
      | None -> "- Hidden: nothing. This job is what it seems." ]

/// The request for `roll`, at the party's place. It asks for the fields of `Schema.jobWords` and no others.
let user (world: World) (pages: Page list) (roll: JobRoll) =
    [ yield (Slice.stateSlice world pages).TrimEnd()
      match world.Arc with
      | Some arc ->
          yield ""
          yield $"THE MAIN STORY, which the job does not touch: {arc.Throughline}"

          for entry in arc.Cast do
              yield $"- {entry.Name}: {entry.Role}"
      | None -> ()
      yield ""
      yield "THE ROLLED JOB:"
      yield! rolled world roll

      yield ""
      yield $"WRITE NOW: this job. Each field is one short sentence, or a name."
      yield "- Kind: the kind of place you took, copied exactly."
      yield "- PlaceName: its own name. PlaceLook: what one sees on coming there."
      yield
          "- PersonName, PersonLook: the person at the place, by one of the names offered; their work and how they look."
      yield "- PersonWants: what they want for themselves, worded for this place."

      match Jobs.about roll.Task with
      | Jobs.OnlyThem -> ()
      | Jobs.APerson ->
          yield "- Object: the person that the task calls the object, by one of the names offered, and how they look."
      | _ -> yield "- Object: the object that the task names, and how it looks."

      if Jobs.about roll.Task = Jobs.ACreature then
          yield "- Beast: the stat block nearest to it."

      yield "- Why: why it matters to the one who asks. An ordinary reason that a stranger would understand."

      if Jobs.hides roll then
          yield
              "- Hidden: exactly what the party does not know, as plain fact: who did what, and why. It is for the game master alone."

      yield
          "- Goal: what the one who asks would tell a stranger: what to do, where, and when it is done. Name the place, and the person or object if the one who asks knows of them. Never tell or hint at anything hidden."
      yield "- Title: the job's name, two to five words. It never gives away what is hidden." ]
    |> String.concat "\n"
